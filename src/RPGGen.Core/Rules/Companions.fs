/// Companions (#224, docs/design/companions.md): people who join the party and leave it. A companion is a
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

/// The owner of a front still to come or under way: the arc needs them outside the party.
let ownsFront (world: World) (who: CharacterId) =
    world.Arc
    |> Option.exists (fun arc ->
        arc.Cast
        |> List.exists (fun entry ->
            StoryArc.entityOf entry = Some(Character who)
            && arc.Acts |> List.exists (fun act -> act.Ended.IsNone && act.Front.Owner = Some entry.Key)))

/// Why this person cannot be asked to join now, each reason a line; none when they can.
let askProblems (world: World) (person: Character) : string list =
    [ if person.Kind = PlayerCharacter then
          $"{person.Name} is in the party already"
      if world.Combat.IsSome then
          "nobody joins the party during a fight"
      if person.Location <> world.PartyLocation || not (Sheet.canAct person) then
          $"{person.Name} is not here and able to join"
      if person.Tags.Contains "hidden" then
          $"{person.Name} is hidden"
      if not (Asked.canTalk person) then
          $"{person.Name} cannot be asked"
      if (living world).Length >= maxLiving then
          $"the party is full ({maxLiving})" ]

/// Why this person cannot join now. Never shown to the players: its last reason tells who the villain is.
let joinProblems (world: World) (person: Character) : string list =
    [ yield! askProblems world person
      if ownsFront world person.Id then
          $"{person.Name} would never join the party" ]

/// Why this member cannot leave now, each reason a line; none when they can.
let leaveProblems (world: World) (person: Character) : string list =
    [ if not (isCompanion person) then
          $"{person.Name} is not a companion of the party"
      if world.Combat.IsSome then
          "nobody leaves the party during a fight"
      if person.Life <> Alive then
          $"{person.Name} is down or dead, and stays with the party"
      if not (living world |> List.exists (fun member' -> member'.Id <> person.Id && Sheet.canAct member')) then
          "nobody else in the party can act" ]

/// The companions who may leave now.
let leavable (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (leaveProblems world >> List.isEmpty)

/// Whether the arc or a side quest has this person in its cast: bound to them, or not bound yet (a plot step that failed)
/// but of their name.
let private inCast (world: World) (person: Character) =
    Dangers.isCast world person.Id
    || (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
       |> List.exists (fun entry -> entry.Bound.IsNone && StoryArc.sameName entry.Name person.Name)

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
              Pronouns = person.Pronouns
              // Who they are, never their class (#494): that is only for the rules. A member's Concept is shown to the
              // players, so it is never the arc's words for its own people (#238).
              Concept =
                match StoryArc.given world person.Name with
                | Some given -> given.Role
                | None when inCast world person || person.Concept = "" -> "someone who joined the party"
                | None -> person.Concept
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

/// The person joins the party (§2): their finished sheet at the party's level, and their kit if they never had a class.
/// What they promised the party stays owed: they pay it as they would have (PayPromise). `classKey` is read only for someone with no class yet.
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
                Purse = person.Purse
                Tags = person.Tags
                StatBlock = None
                Attacks = []
                Joined = Some world.Clock }

        let after = Evolve.fold world (CompanionJoined joined :: kit)
        let armorClass = Sheet.armorClass after after.Characters[person.Id]

        let brought =
            after.Items
            |> Map.filter (fun _ item -> World.keeperOf after item = Some person.Id)
            |> Map.keys
            |> Set.ofSeq

        return
            [ CompanionJoined
                  { joined with
                      ArmorClass = armorClass
                      Brought = Some brought }
              yield! kit |> List.filter (fun event -> not event.IsArmorClassSet) ]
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

/// What the party put in `bag`, at any depth, that is not in `brought`: a bag of the party's own goes whole.
let rec private putInside (brought: Set<ItemId>) (world: World) (bag: ItemId) : ItemId list =
    world.Items.Values
    |> Seq.filter (fun item -> item.Holder = InContainer bag)
    |> Seq.toList
    |> List.collect (fun item -> if brought.Contains item.Id then putInside brought world item.Id else [ item.Id ])

/// What they brought and another of the party still has, back in their hands (§4). What was used up, sold, lost or left
/// somewhere is not the party's to give back. Whoever wore or wielded it no longer does, and what the party put in a bag of
/// theirs stays with whoever had the bag.
let private takenBack (world: World) (person: Character) : Event list =
    let brought = person.Brought |> Option.defaultValue Set.empty

    /// Who else of the party has it.
    let borrower (current: World) (item: Item) =
        World.keeperOf current item
        |> Option.filter (fun keeper ->
            keeper <> person.Id && List.contains keeper world.Party && not (item.Tags.Contains "destroyed"))

    let takeBack (events: Event list) (id: ItemId) =
        let current = Evolve.fold world events

        match current.Items.TryFind id |> Option.bind (borrower current) with
        | Some keeper ->
            [ yield! events
              for inside in putInside brought current id do
                  ItemTransferred(inside, HeldBy keeper)
              for wearer in current.Characters.Values do
                  if wearer.Equipped.Contains id then
                      Unequipped(wearer.Id, id)
              ItemTransferred(id, HeldBy person.Id) ]
        | None -> events

    let events = brought |> Set.fold takeBack []

    let after = Evolve.fold world events

    let undressed =
        events
        |> List.choose (function
            | Unequipped(who, _) -> Some who
            | _ -> None)
        |> List.distinct

    [ yield! events
      for who in undressed do
          let armorClass = Sheet.armorClass after after.Characters[who]

          if armorClass <> after.Characters[who].ArmorClass then
              ArmorClassSet(who, armorClass) ]

/// What the accepted ops of one answer, each with the world it was decided against, gave the party for good out of what
/// a companion brought (§4, #324), with everything inside it: a thing that pays a promise, or one handed to a member who
/// pays coin in the same answer, but not to somebody else. Anything else handed over is a loan.
let givenForGood (accepted: (Op * World) list) : Event list =
    let coin =
        accepted
        |> List.choose (function
            | ChangeGold(who, gold), _ -> Some(who, gold)
            | _ -> None)

    let paysFor (keeper: CharacterId option) (taker: CharacterId) =
        coin
        |> List.exists (fun (who, paid) ->
            who = taker
            && paid < 0
            && not (coin |> List.exists (fun (other, gold) -> gold = -paid && Some other <> keeper)))

    /// The things the op gives to a member for good, and that member.
    let given (op: Op) (before: World) =
        match op with
        | PayPromise(_, taker, _, items) -> items |> List.map (fun item -> item, taker)
        | TransferItem(item, Destination target) ->
            let promised = before.Promises |> List.exists (fun promise -> promise.Open && promise.Item = Some item)

            Denials.holderOf before Set.empty target
            |> Option.filter (fun taker ->
                List.contains taker before.Party
                && (promised || paysFor (World.keeperOf before before.Items[item]) taker))
            |> Option.map (fun taker -> item, taker)
            |> Option.toList
        | _ -> []

    [ for op, before in accepted do
          for item, taker in given op before do
              let after = Evolve.fold before [ ItemTransferred(item, HeldBy taker) ]
              let has (world: World) (who: CharacterId) (id: ItemId) = World.keeperOf world world.Items[id] = Some who

              for owner in before.Party |> List.choose before.Characters.TryFind do
                  let gone =
                      owner.Brought
                      |> Option.defaultValue Set.empty
                      |> Set.filter (fun id -> has before owner.Id id && not (has after owner.Id id))

                  if not gone.IsEmpty then
                      BroughtGiven(owner.Id, Set.toList gone) ]

/// The companion leaves the party (§4), standing where it stands, with everything they hold and what they brought.
let leave (world: World) (attitude: Attitude) (person: Character) : Checked<Event list> =
    match leaveProblems world person with
    | [] ->
        let back = takenBack world person
        let after = Evolve.fold world back
        Ok(back @ [ CompanionLeft(person.Id, attitude, attackLines after after.Characters[person.Id]) ])
    | problems -> Error problems
