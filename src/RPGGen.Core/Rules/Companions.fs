/// Companions (#224, docs/design/companions.md): people who join the party and leave it. A companion is a
/// full member (`Kind` PlayerCharacter, in `World.Party`), so every rule for a player character holds for them too;
/// `Character.Joined` alone says that they may leave. An animal (#319, docs/design/animals.md) joins as its stat block.
module RPGGen.Core.Companions

open FsToolkit.ErrorHandling
open RPGGen.Core.Lookup

/// The most living members of a party with companions: a fight holds 8 combatants (Combat.fs), which leaves 3 places
/// for foes.
let maxLiving = 5

let isCompanion (character: Character) = character.Joined.IsSome

/// Those told to wait somewhere else too (#582): their place in the party is kept.
let private living (world: World) =
    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Life <> Dead && (List.contains person.Id world.Party || World.isAway world person))
    |> Seq.toList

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
          $"{person.Name} is not here, or cannot act"
      if person.Tags.Contains "hidden" then
          $"{person.Name} is hidden"
      if World.isBound world person then
          $"{person.Name} is tied up"
      if not (Asked.canTalk person || World.isAnimal person) then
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
      if World.isAway world person then
          $"{person.Name} is not with the party"
      if world.Combat.IsSome then
          "nobody leaves the party during a fight"
      if person.Life <> Alive then
          $"{person.Name} is down or dead, and stays with the party"
      if not (World.heroes world |> List.exists (fun hero -> hero.Id <> person.Id && Sheet.canAct hero)) then
          "nobody else in the party can act" ]

/// The companions who may leave now.
let leavable (world: World) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (leaveProblems world >> List.isEmpty)

/// Whether the arc or a side quest has this person in its cast: bound to them, or of their name (not bound, or a copy).
let inCast (world: World) (person: Character) =
    Dangers.isCast world person.Id || (StoryArc.castNamed world person.Name).IsSome

/// The class that somebody joins with and nobody has to pick: their own, or that of their library file (#582).
let classOf (world: World) (person: Character) =
    person.Class
    |> Option.orElseWith (fun () -> StoryArc.given world person.Name |> Option.bind _.Sheet |> Option.map _.Class)

/// The kit without what the person has already (#582), and their own things to wear or wield in its place. A thing with a
/// tag (broken, hidden) takes no place.
let private besideOwn (world: World) (person: Character) (kit: Setup.GearSpec list) =
    let own = World.itemsHeldBy person.Id world |> List.filter _.Tags.IsEmpty

    let same (gear: Setup.GearSpec) (item: Item) =
        item.Quantity >= gear.Count
        && item.Kind = gear.Kind
        && (gear.Kind <> Gear || Slug.ofName item.Name = Slug.ofName gear.Name)

    let theirs, missing =
        kit
        |> List.map (fun gear -> gear, List.tryFind (same gear) own)
        |> List.partition (snd >> Option.isSome)

    List.map fst missing, theirs |> List.filter (fun (gear, _) -> gear.Equip) |> List.choose snd

/// The kit that suits who they were (#582): all of it for somebody who went armed, by their stat block, their work or what they hold, and for
/// somebody from the library. Anybody else, a baker or a reader of hulls, comes in their own clothes with their own things, and has a
/// simple weapon if they hold none.
let private suiting (world: World) (person: Character) (abilities: AbilityScores) (kit: Setup.GearSpec list) =
    let own = World.itemsHeldBy person.Id world |> List.filter _.Tags.IsEmpty

    let isArmed =
        person.StatBlock |> Option.exists ((<>) Srd.commoner.Key)
        || Arms.isArmedWork person
        || (StoryArc.given world person.Name |> Option.bind _.Sheet).IsSome
        || own |> List.exists _.Kind.IsArmor

    if isArmed then
        besideOwn world person kit
    else
        match own |> List.tryFind _.Kind.IsWeapon with
        | Some weapon -> [], [ weapon ]
        | None when abilities.Dex > abilities.Str -> [ Creation.weapon "Dagger" "dagger" true ], []
        | None -> [ Creation.weapon "Quarterstaff" "quarterstaff" true ], []

/// The skill of their work in the place of the class's last one, so that they have as many as the class gives.
let private withWork (person: Character) (skills: Skill list) (sheet: Character) =
    match Arms.skillOf person with
    | Some skill when not (List.contains skill skills) ->
        { sheet with
            SkillProficiencies = Set.ofList (skill :: List.truncate (skills.Length - 1) skills) }
    | _ -> sheet

/// A level-1 sheet of the class and its starting kit, with the class's suggested scores and first skills, or those of
/// their file for somebody from the library (#582). `pcAs` in a world where this id is a player character: the events are
/// the sheet, then the kit made and equipped.
let private classSheet (world: World) (classData: Srd.ClassData) (person: Character) =
    result {
        let! suggested =
            Creation.suggested classData.Key
            |> Result.requireSome [ $"no suggested scores for a {classData.Name}" ]

        let! kit = Creation.kit classData.Key |> Result.requireSome [ $"no starting kit for a {classData.Name}" ]
        let skills = classData.SkillChoices |> List.truncate classData.SkillCount

        let given =
            StoryArc.given world person.Name
            |> Option.bind _.Sheet
            |> Option.filter (fun sheet -> sheet.Class = classData.Key)

        let sheet: GivenSheet =
            given
            |> Option.defaultValue
                { Class = classData.Key
                  Abilities = suggested
                  Skills = skills
                  Expertise = skills |> List.truncate (Creation.expertiseCount classData.Key) }

        let gear, ready = suiting world person sheet.Abilities kit.Gear

        let spec: Setup.PcSpec =
            { Name = person.Name
              Pronouns = person.Pronouns
              // Who they are, never their class (#494): that is only for the rules. For the arc's own people it is the arc's secret word
              // (#238), as it was before they joined: the players see what a page has told of it (`PlayersView.asKnown`).
              Concept =
                match StoryArc.given world person.Name with
                | Some given -> given.Role
                | None when person.Concept.Trim() = "" -> PlayersView.joined
                | None -> person.Concept
              Visual = person.Visual
              Description = person.Description
              Class = classData.Key
              Abilities = sheet.Abilities
              Skills = sheet.Skills
              Expertise = sheet.Expertise
              Gear = gear
              GoldGp = 0 }

        let! made = Setup.pcAs person.Id world spec person.Location

        let made =
            made
            |> List.map (function
                | CharacterCreated created when given.IsNone -> CharacterCreated(withWork person sheet.Skills created)
                | event -> event)

        return made @ [ for item in ready -> Equipped(person.Id, item.Id) ]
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

/// The animal's block: its own, or for a stray (a commoner until now) the one called for.
let private animalBlock (key: string) (person: Character) =
    if World.isAnimal person then person.StatBlock
    elif person.Class.IsNone && World.animals.Contains key then Some key
    else None
    |> Option.bind Srd.tryStatBlock

/// The animal's sheet: its block's, for good. It wears and wields nothing.
let private animalSheet (block: Srd.StatBlock) (person: Character) =
    let hp = Srd.average block.Hp

    { person with
        Concept = $"a {block.Name.ToLowerInvariant()} that joined the party"
        Abilities = block.Abilities
        SkillProficiencies = Set.ofList block.Skills
        Expertise = Set.ofList block.Expertise
        SaveProficiencies = Set.ofList block.Saves
        Hp = { person.Hp with Max = hp }
        HitDie = block.Hp.Sides
        HitDice =
            // One with its own block has spent what it has spent.
            if World.isAnimal person then
                person.HitDice
            else
                { person.HitDice with
                    Current = block.Hp.Count
                    Max = block.Hp.Count }
        Attacks = block.Attacks
        // It bites, also one that fought before as a commoner with bare hands.
        FightsWith = None
        StatBlock = Some block.Key
        // An animal of a story older than #311 has none.
        Pronouns = person.Pronouns |> Option.orElse (Some Pronouns.It)
        Equipped = Set.empty }

/// What the party put in `bag`, at any depth, that is not in `brought`: a bag of the party's own goes whole.
let rec private putInside (brought: Set<ItemId>) (world: World) (bag: ItemId) : ItemId list =
    world.Items.Values
    |> Seq.filter (fun item -> item.Holder = InContainer bag)
    |> Seq.toList
    |> List.collect (fun item -> if brought.Contains item.Id then putInside brought world item.Id else [ item.Id ])

/// Whether a companion who left has slept since (#582): eight hours and more ago, with a morning (06:00) in between.
let private hasSlept (world: World) (who: CharacterId) =
    // A whole day more, so that the first night's small hours are no negative number, which divides towards zero.
    let day clock = (World.minutes clock + 1440 - 6 * 60) / 1440

    world.Parted.TryFind who
    |> Option.exists (fun left ->
        World.minutes world.Clock - World.minutes left >= 8 * 60 && day world.Clock > day left)

/// The person joins the party (§2): their finished sheet at the party's level, and their kit if they never had a class.
/// What they promised the party stays owed: they pay it as they would have (PayPromise). `key` is read only for someone
/// with no class yet: the class they take up, or a stray's stat block.
let join (world: World) (key: string) (person: Character) : Checked<Event list> =
    result {
        do!
            match joinProblems world person with
            | [] -> Ok()
            | problems -> Error problems

        let atPartyLevel (sheet: Character) =
            { raisedTo (Harm.partyLevel world) world sheet with
                StatBlock = None
                Attacks = [] }

        let! raised, kit =
            match person.Class, animalBlock key person with
            | _, Some block ->
                // The club a stray was made with as a commoner was never there. Anything else it was given, it carries.
                let commoners id =
                    match world.Items[id].Kind with
                    | Weapon key
                    | Armor key -> List.contains key Srd.commoner.Gear
                    | _ -> false

                Ok(
                    animalSheet block person,
                    [ for id in person.Equipped |> Set.filter commoners do
                          for inside in putInside Set.empty world id do
                              ItemTransferred(inside, HeldBy person.Id)

                          TagSet(Item id, "destroyed") ]
                )
            | Some _, None -> Ok(atPartyLevel person, [])
            | None, None ->
                result {
                    let! classData = Srd.tryClass key |> Result.requireSome [ $"unknown class '{key}'" ]

                    let! made = classSheet world classData person

                    return!
                        match made with
                        | CharacterCreated sheet :: kit -> Ok(atPartyLevel sheet, kit)
                        | _ -> Error [ $"no sheet for {person.Name}" ]
                }

        // Joining heals nobody: the wounds they came with, but never down.
        let wounds = person.Hp.Max - person.Hp.Current

        // Nor does it give back what they have spent, but for a night of their own since they left.
        let rested =
            if hasSlept world person.Id then
                { raised with
                    HitDice =
                        { raised.HitDice with
                            Current = raised.HitDice.Max }
                    Resources = raised.Resources |> Map.map (fun _ pool -> { pool with Current = pool.Max }) }
            else
                raised

        let joined =
            { rested with
                Kind = PlayerCharacter
                Hp =
                    { Max = raised.Hp.Max
                      Current = max 1 (raised.Hp.Max - wounds)
                      Temp = person.Hp.Temp }
                Conditions = person.Conditions
                // A hero's spell on them, or a die that a Bard gave (#582).
                Active = person.Active
                Exhaustion = person.Exhaustion
                Attitude = Friendly
                Purse = person.Purse
                Tags = person.Tags
                Joined = Some world.Clock }

        // An animal has no purse: a hero takes the coin a stray was made with.
        let kit =
            match World.heroes world |> List.tryFind Sheet.canAct with
            | Some hero when World.isAnimal joined && joined.Purse > 0 ->
                kit @ [ GoldChanged(person.Id, -joined.Purse); GoldChanged(hero.Id, joined.Purse) ]
            | _ -> kit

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

/// What a companion has missed who waited while the party was away (#582): its level, and the nights that they slept too.
/// `world`: with them in the party again.
let caughtUp (world: World) (who: CharacterId) : Event list =
    let others =
        { world with
            Party = world.Party |> List.filter ((<>) who) }

    let person = world.Characters[who]

    let raised =
        if World.isAnimal person then
            []
        else
            match Srd.xpForLevel[Harm.partyLevel others - 1] - person.Xp with
            | missed when missed > 0 -> Xp.gained world person missed
            | _ -> []

    let rested =
        if hasSlept world who then
            let alone =
                { Evolve.fold world raised with
                    Party = [ who ]
                    LastLongRest = None }

            Rest.restFor 0 (Rng.fixedRolls []) alone LongRest
            |> List.filter (fun event -> not (event.IsTimeAdvanced || event.IsLongRestEnded))
        else
            []

    let events = raised @ rested
    let after = Evolve.fold world events
    let armorClass = Sheet.armorClass after after.Characters[who]

    // What they gave away or were given while they were out of the party counted for nothing yet.
    if armorClass = after.Characters[who].ArmorClass then
        events
    else
        events @ [ ArmorClassSet(who, armorClass) ]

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

/// What the party gave an animal to carry, into the hands of a hero who stays: it goes off with what it came with.
let private unloaded (world: World) (animal: Character) : Event list =
    let brought = animal.Brought |> Option.defaultValue Set.empty

    match World.heroes world |> List.tryFind (fun hero -> hero.Id <> animal.Id && Sheet.canAct hero) with
    | None -> []
    | Some hero ->
        World.itemsHeldBy animal.Id world
        |> List.collect (fun item -> if brought.Contains item.Id then putInside brought world item.Id else [ item.Id ])
        |> List.map (fun id -> ItemTransferred(id, HeldBy hero.Id))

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

        if World.isAnimal person then
            Ok(back @ unloaded after person @ [ CompanionLeft(person.Id, attitude, person.Attacks) ])
        else
            Ok(back @ [ CompanionLeft(person.Id, attitude, attackLines after after.Characters[person.Id]) ])
    | problems -> Error problems
