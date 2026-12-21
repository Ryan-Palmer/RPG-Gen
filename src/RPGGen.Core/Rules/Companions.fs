/// Companions (#224, docs/design/companions.md): the arc's people who join the party and leave it. A companion is a
/// full member (`Kind` PlayerCharacter, in `World.Party`), so every rule for a player character holds for them too;
/// `Character.Joined` alone says that they may leave.
module RPGGen.Core.Companions

open FsToolkit.ErrorHandling
open RPGGen.Core.Lookup

/// The most living members of a party with companions: a fight holds 8 combatants (Combat.fs), which leaves 3 places
/// for foes.
let maxLiving = 5

let isCompanion (character: Character) = character.Joined.IsSome

let private living (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun member' -> member'.Life <> Dead)

/// The arc's cast entry bound to this person.
let private castEntry (who: CharacterId) (arc: Arc) =
    arc.Cast |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(Character who))

/// Cast by the arc as someone who may join, and not the owner of a front still to come or under way.
let private mayJoin (world: World) (who: CharacterId) =
    world.Arc
    |> Option.exists (fun arc ->
        castEntry who arc
        |> Option.exists (fun entry ->
            entry.MayJoin
            && not (arc.Acts |> List.exists (fun act -> act.Ended.IsNone && act.Front.Owner = Some entry.Key))))

/// Why this person cannot join now, each reason a line; none when they can.
let joinProblems (world: World) (person: Character) : string list =
    [ if person.Kind = PlayerCharacter then
          $"{person.Name} is in the party already"
      elif not (mayJoin world person.Id) then
          $"{person.Name} is not one of the people who may join the party"
      if world.Combat.IsSome then
          "nobody joins the party during a fight"
      if person.Location <> world.PartyLocation || not (Sheet.canAct person) then
          $"{person.Name} is not here and able to join"
      if person.Tags.Contains "hidden" then
          $"{person.Name} is hidden"
      if person.Attitude = Hostile then
          $"{person.Name} is hostile"
      if (living world).Length >= maxLiving then
          $"the party is full ({maxLiving})" ]

/// Why this member cannot leave now, each reason a line; none when they can.
let leaveProblems (world: World) (person: Character) : string list =
    [ if not (isCompanion person) then
          $"{person.Name} is not a companion of the party"
      if world.Combat.IsSome then
          "nobody leaves the party during a fight"
      if person.Life <> Alive then
          $"{person.Name} is down or dead, and stays with the party"
      if living world |> List.forall (fun member' -> member'.Id = person.Id) then
          "nobody else in the party is alive" ]

/// The people who may join now, and the companions who may leave now.
let joinable (world: World) = World.present world |> List.filter (joinProblems world >> List.isEmpty)

let leavable (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (leaveProblems world >> List.isEmpty)

/// A level-1 sheet of the class and its starting kit, with the class's suggested scores and first skills. `pcAs` in a
/// world where this id is a player character: the events are the sheet, then the kit made and equipped.
let private classSheet (world: World) (classData: Srd.ClassData) (person: Character) =
    result {
        let! abilities =
            Creation.suggested classData.Key
            |> Result.requireSome [ $"no suggested scores for a {classData.Name}" ]

        let! kit = Creation.kit classData.Key |> Result.requireSome [ $"no starting kit for a {classData.Name}" ]
        let skills = classData.SkillChoices |> List.truncate classData.SkillCount

        let spec: Setup.PcSpec =
            { Name = person.Name
              // Never the arc's words for them (#238): a member's Concept is shown to the players.
              Concept = $"a {classData.Name.ToLowerInvariant()} who joined the party"
              Visual = person.Visual
              Description = person.Description
              Class = classData.Key
              Abilities = abilities
              Skills = skills
              Expertise = skills |> List.truncate (Creation.expertiseCount classData.Key)
              Gear = kit.Gear
              GoldGp = 0 }

        return! Setup.pcAs person.Id world spec person.Location
    }

/// The sheet raised to `level` if it is below it, by everyone's own level-up (Xp.gain).
let private raisedTo (level: int) (world: World) (sheet: Character) =
    if sheet.Level >= level then
        sheet
    else
        let raised =
            Evolve.fold
                { world with
                    Characters = world.Characters.Add(sheet.Id, sheet) }
                (Xp.gain sheet (max 0 (Srd.xpForLevel[level - 1] - sheet.Xp)))

        raised.Characters[sheet.Id]

/// The person joins the party (§2): their finished sheet at the party's level, their kit if they never had a class, and
/// their open promises lapsed. `classKey` is read only for someone with no class yet.
let join (world: World) (classKey: string) (person: Character) : Checked<Event list> =
    result {
        do!
            match joinProblems world person with
            | [] -> Ok()
            | problems -> Error problems

        let! sheet, kit =
            match person.Class with
            | Some _ -> Ok(person, [])
            | None ->
                result {
                    let! classData = Srd.tryClass classKey |> Result.requireSome [ $"unknown class '{classKey}'" ]

                    let! made = classSheet world classData person

                    return!
                        match made with
                        | CharacterCreated sheet :: kit -> Ok(sheet, kit)
                        | _ -> Error [ $"no sheet for {person.Name}" ]
                }

        let raised = sheet |> raisedTo (Harm.partyLevel world) world
        // Joining heals nobody: the wounds they came with, but never down.
        let wounds = person.Hp.Max - person.Hp.Current

        let joined =
            { raised with
                Kind = PlayerCharacter
                Hp =
                    { Max = raised.Hp.Max
                      Current = max 1 (raised.Hp.Max - wounds)
                      Temp = person.Hp.Temp }
                Conditions = person.Conditions
                Exhaustion = person.Exhaustion
                Attitude = Friendly
                Gold = person.Gold
                Tags = person.Tags
                StatBlock = None
                Attacks = []
                Joined = Some world.Clock }

        let after = Evolve.fold world (CompanionJoined joined :: kit)
        let armorClass = Sheet.armorClass after after.Characters[person.Id]

        return
            [ CompanionJoined { joined with ArmorClass = armorClass }
              yield! kit |> List.filter (fun event -> not event.IsArmorClassSet)
              // The party does not owe itself.
              for promise in world.Promises do
                  if promise.Open && promise.From = person.Id then
                      PromiseLapsed promise.Id ]
    }

/// The attack lines a companion fights by as a non-player (foes strike by `Attacks`): one for each kind of weapon they
/// hold, the equipped first, or an Unarmed Strike.
let private attackLines (world: World) (person: Character) =
    let calm = { person with Active = None }

    World.itemsHeldBy person.Id world
    |> List.filter (fun item -> item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))
    |> List.sortBy (fun item -> not (person.Equipped.Contains item.Id))
    |> List.map (fun item -> Sheet.attackWith world calm (Some item.Id))
    |> function
        | [] -> [ Sheet.attackWith world calm None ]
        | lines -> lines |> List.distinctBy _.Name

/// The companion leaves the party (§4), standing where it stands, with everything they hold.
let leave (world: World) (attitude: Attitude) (person: Character) : Checked<Event list> =
    match leaveProblems world person with
    | [] -> Ok [ CompanionLeft(person.Id, attitude, attackLines world person) ]
    | problems -> Error problems
