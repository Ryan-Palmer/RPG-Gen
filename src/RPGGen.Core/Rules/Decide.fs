/// Ops -> events. Every rule lives here: validation (all errors collected, so one repair prompt can fix
/// them all), dice for hazards and healing, HP and life after damage, level-ups, condition expiry, AC.
module RPGGen.Core.Decide

open FsToolkit.ErrorHandling
open RPGGen.Core.Lookup
open RPGGen.Core.Harm
open RPGGen.Core.Clock
open RPGGen.Core.Xp

/// Per-page context: the page's dice, and who was attacked by the mechanics step (their damage is already
/// applied, so a Resolver Damage op on them would apply it twice).
/// The encounter budget for Hostile arrivals (#134, Encounter.fs).
[<RequireQualifiedAccess>]
type Budget =
    /// Not checked: scenario setup, fixtures, table answers.
    | Unchecked
    /// Checked, and one foe over it may still come (the chapter has had none), if the foes already there fit it and
    /// with that foe they fit 1.5 times it (`Encounter.ceiling`; Ryan, 10 Dec).
    /// `applyOps` spends it: a later op on the same page is Strict. The tier is the SRD difficulty the budget uses
    /// (`Encounter.tierFor` the story's difficulty, #154).
    | OneOver of tier: XpAward
    /// Checked at a tier; no foe over it may come.
    | Strict of tier: XpAward
    /// Strict, but the page may begin a new chapter (#171): an op that brings the party to a place not in `visited`
    /// (Chapters rule 1) restores the allowance, so later ops on the page are OneOver.
    | StrictUntilNewPlace of tier: XpAward * visited: Set<LocationId>

type Context =
    {
        Rng: Rng
        AttackedThisPage: Set<CharacterId>
        /// Foes with a cause to stop fighting this round (§3.2, `Combat.stopCauses`); empty off round pages.
        MayStopFighting: Set<CharacterId>
        /// Whether this page is a round page (#99): code played the round, so deaths and gear are settled (#220, #221).
        RoundPage: bool
        Budget: Budget
        /// What the page already said no to (#244): ops that would grant it anyway are rejected
        /// (`Denials.contradiction`). None off a Resolver's exploration page: setup, fixtures, table answers, the arc,
        /// round pages (code plays the round).
        Denials: Denials.Denials option
    }

/// Off a page of the story: setup, fixtures, table answers, the arc.
let unchecked (rng: Rng) : Context =
    { Rng = rng
      AttackedThisPage = Set.empty
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Budget.Unchecked
      Denials = None }

/// The budget for the page after `pages` (the story so far; #134, #171): OneOver unless the current chapter has had
/// its one foe over the budget, and OneOver again if this page begins a new chapter (after a fight or a completed
/// quest), or once it brings the party to a new place.
let budgetFor (tier: XpAward) (pages: Page list) =
    if not (Encounter.allowanceUsed tier pages) then
        Budget.OneOver tier
    else
        match Chapters.next pages with
        | Chapters.Next.Begins -> Budget.OneOver tier
        | Chapters.Next.OnNewPlace visited -> Budget.StrictUntilNewPlace(tier, visited)
        | Chapters.Next.Continues -> Budget.Strict tier


/// Whether a character is a combatant in the fight now running (code moves combatants on round pages, #99).
let private inFight (world: World) id =
    world.Combat
    |> Option.exists (fun fight -> fight.Order |> List.exists (fun combatant -> combatant.Id = id))

let private notBlank field (text: string) = not (System.String.IsNullOrWhiteSpace text), $"{field} must not be empty"

let private alive (character: Character) = character.Life <> Dead, $"{character.Name} is dead"

/// Whether a character is a foe in the fight now running.
let private foeInFight (world: World) id =
    world.Combat
    |> Option.exists (fun fight ->
        fight.Order |> List.exists (fun combatant -> combatant.Id = id && combatant.Side = FoeSide))

let private entityExists (world: World) =
    function
    | Character id -> findCharacter world id |> Validation.map ignore
    | Item id -> findItem world id |> Validation.map ignore
    | Location id -> findLocation world id |> Validation.map ignore
    | Quest id -> findQuest world id |> Validation.map ignore

/// The word "here": the party's location.
let private (|Here|_|) (text: string) = text.Trim().ToLowerInvariant() = "here"

/// The id of a place in the world.
[<return: Struct>]
let private (|PlaceIn|_|) (world: World) (text: string) =
    if world.Locations.ContainsKey(LocationId text) then ValueSome(LocationId text) else ValueNone

/// The id of a person or creature in the world.
[<return: Struct>]
let private (|PersonIn|_|) (world: World) (text: string) =
    if world.Characters.ContainsKey(CharacterId text) then ValueSome(CharacterId text) else ValueNone

let private place (world: World) (Place text) =
    match text with
    | Here -> Ok world.PartyLocation
    | _ -> findLocation world (LocationId text) |> Validation.map _.Id

/// The item and every container around it, innermost first.
let private containerChain (world: World) (id: ItemId) =
    Some id
    |> List.unfold (
        Option.map (fun current ->
            match world.Items.TryFind current with
            | Some { Holder = InContainer parent } -> current, Some parent
            | _ -> current, None)
    )

/// Where a thing put in `box` comes to be. A weapon or armour holds nothing (#545): what the answer puts "in Fenn's dagger" is with
/// Fenn, and beside a dagger that lies somewhere.
[<TailCall>]
let rec private inside (world: World) (box: Item) =
    match box.Kind, box.Holder with
    | (Weapon _ | Armor _), InContainer outer ->
        match world.Items.TryFind outer with
        | Some outer -> inside world outer
        | None -> InContainer outer
    | (Weapon _ | Armor _), holder -> holder
    | _ -> InContainer box.Id

/// Resolve a destination string: "here", or a location, character or container-item id.
let private holder (world: World) (itemId: ItemId option) (Destination text) =
    match text with
    | Here -> Ok(InLocation world.PartyLocation)
    | PlaceIn world placeId -> Ok(InLocation placeId)
    | PersonIn world personId -> Ok(HeldBy personId)
    | _ ->
        result {
            let! box =
                findItem world (ItemId text)
                |> Result.mapError (fun _ -> [ $"no place, person or container with id '{text}'" ])

            do!
                require
                    [ Some box.Id <> itemId, "an item cannot go inside itself"
                      (match itemId with
                       | Some me when me <> box.Id -> not (containerChain world box.Id |> List.contains me)
                       | _ -> true),
                      "that would put a container inside itself" ]

            return inside world box
        }

/// The place a holder is in: the place itself, where the holding person stands, or where the container is.
[<TailCall>]
let rec private placeOf (world: World) (seen: Set<ItemId>) (holder: Holder) =
    match holder with
    | InLocation id -> Some id
    | HeldBy id -> world.Characters.TryFind id |> Option.map _.Location
    | InContainer box ->
        match world.Items.TryFind box with
        | Some container when not (seen.Contains box) -> placeOf world (seen.Add box) container.Holder
        | _ -> None

let private placeName (world: World) (id: LocationId) =
    world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

let private newId (world: World) (name: string) =
    let slug = Slug.ofName name

    if slug = "" then
        Error [ $"'{name}' gives an empty id" ]
    else
        Ok(Slug.unique (World.idTaken world) slug)

/// Breadth-first search over exits: `seen` holds every place queued so far, `frontier` the queue.
[<TailCall>]
let rec private search (world: World) (toward: LocationId) (seen: Set<LocationId>) (frontier: LocationId list) =
    match frontier with
    | [] -> false
    | here :: _ when here = toward -> true
    | here :: rest ->
        let next =
            world.Locations.TryFind here
            |> Option.map (fun location ->
                location.Exits
                |> List.filter (fun exit -> not (exit.Tags.Contains "locked"))
                |> List.map _.To
                |> List.filter (fun neighbour -> not (Set.contains neighbour seen)))
            |> Option.defaultValue []

        search world toward (Set.union seen (Set.ofList next)) (rest @ next)

let private reachable (world: World) (from: LocationId) (toward: LocationId) =
    search world toward (Set.singleton from) [ from ]

/// Recompute a PC's AC after a change of equipment (NPCs keep their stat block's AC, which may include
/// natural armour).
let acAfter (world: World) (character: Character) (events: Event list) =
    if character.Kind = NonPlayer then
        events
    else
        let after = events |> List.fold Evolve.evolve world

        match after.Characters.TryFind character.Id with
        | Some updated when Sheet.armorClass after updated <> character.ArmorClass ->
            events @ [ ArmorClassSet(character.Id, Sheet.armorClass after updated) ]
        | _ -> events

// ---------- the encounter budget (#134) ----------

/// The XP left for a Hostile arrival that is over the encounter budget; None: it fits, or may come as the chapter's one foe
/// over the budget.
let private overBudget (ctx: Context) (world: World) (arrival: Character) : (bool * Encounter.Over) option =
    let checkedAt, oneOver =
        match ctx.Budget with
        | Budget.Unchecked -> None, false
        | Budget.OneOver tier -> Some tier, true
        | Budget.Strict tier -> Some tier, false
        | Budget.StrictUntilNewPlace(tier, _) -> Some tier, false

    checkedAt
    |> Option.bind (fun tier -> Encounter.over tier world arrival)
    // The chapter's one foe over the budget, if the foes already there fit it and with it they fit the ceiling.
    |> Option.filter (fun over -> not (oneOver && over.WithinCeiling))
    |> Option.map (fun over -> oneOver, over)

/// Whether a Hostile arrival (`arrival` as it would stand, Hostile, at its place) fits the encounter budget. A refusal
/// is `Encounter.refusal`: its first line's wording stays fixed (Eval's rejection kinds), the rest names what fits (#169).
let private withinBudget
    (ctx: Context)
    (world: World)
    (arrival: Character)
    (refused: Encounter.Refused)
    : Checked<unit> =
    match overBudget ctx world arrival with
    | None -> Ok()
    | Some(oneOver, over) -> Error(Encounter.refusal oneOver refused over)

// ---------- new things ----------

let private gearItem (world: World) (taken: string -> bool) (owner: CharacterId) (name: string) (kind: ItemKind) =
    let id = Slug.unique (fun slug -> World.idTaken world slug || taken slug) (Slug.ofName name)

    { Id = ItemId id
      Name = name
      Kind = kind
      Description = ""
      Holder = HeldBy owner
      Quantity = 1
      Tags = Set.empty }

/// Things made in someone's hands, in order, each with whether they wear or wield it. Each item's id must differ from the
/// character's own (not in the world yet, for a new one) and from the ids already given to this character's earlier items.
let private madeFor (world: World) (owner: CharacterId) (wanted: (string * ItemKind * bool) list) : Event list =
    wanted
    |> List.fold
        (fun (made, taken: Set<string>) (name, kind, equip) ->
            let item = gearItem world taken.Contains owner name kind
            (item, equip) :: made, taken.Add(Id.item item.Id))
        ([], Set.singleton (Id.character owner))
    |> fst
    |> List.rev
    |> List.collect (fun (item, equip) ->
        [ ItemCreated item
          if equip then
              Equipped(owner, item.Id) ])

/// The answer made a body as a person (docs/design/nobody-here.md): the name says so, and the concept or the look says it again;
/// it is no foe and has no creature's numbers. A corpse that walks has both.
let private isMadeDead (spec: NewCharacter) =
    let told =
        Cues.wholeWords [ @"(?:corpse|carcass|dead body|lifeless (?:body|form)|remains of)(?! (?:that|who|which)\b)" ]

    spec.Attitude <> Hostile
    && Srd.chosen spec.StatBlock |> Option.forall ((=) Srd.commoner.Key)
    && Names.isBody spec.Name
    && (told.IsMatch spec.Concept || told.IsMatch spec.Visual)

let private asBody (body: Character) =
    { body with
        Life = Dead
        Hp = { body.Hp with Current = 0 } }

/// A new NPC from an SRD stat block (or a commoner), with the stat block's gear equipped, what a commoner's look says
/// that they have (#442), and their own extras. Someone the
/// player asked for looks as the player said (#222), someone given to the arc is who they were given as (#331), and
/// someone the arc cast has the arc's pronouns (#311) and a look that does not say their secret role (#505), whoever makes
/// them: the arc, or a page's own op.
let newNpc (world: World) (spec: NewCharacter) (home: LocationId) (id: CharacterId) =
    // Someone planned as a band is no commoner (docs/design/gangs.md).
    let ofBand =
        StoryArc.castNamed world spec.Name
        |> Option.bind (fun entry -> BandWords.block entry.Name entry.Role)

    let statBlock =
        // The plan's danger is what it is, whoever makes it (docs/design/real-dangers.md).
        Menaces.named world spec.Name
        |> Option.orElse (Srd.chosen spec.StatBlock)
        |> Option.filter (fun key -> key <> Srd.commoner.Key || ofBand.IsNone)
        |> Option.orElse ofBand
        |> Option.bind Srd.tryStatBlock
        |> Option.defaultValue Srd.commoner

    let hp = Srd.average statBlock.Hp
    let asked = StoryArc.askedLook world spec.Name
    let given = StoryArc.given world spec.Name
    let cast = StoryArc.castPronouns world spec.Name

    let character =
        { Id = id
          Name = spec.Name
          Kind = NonPlayer
          Concept = given |> Option.map _.Role |> Option.defaultValue spec.Concept
          Visual = asked |> Option.defaultValue spec.Visual
          Description = asked |> Option.defaultValue spec.Description
          Class = None
          Level = 1
          Xp = 0
          Abilities = statBlock.Abilities
          SkillProficiencies = Set.ofList statBlock.Skills
          Expertise = Set.ofList statBlock.Expertise
          SaveProficiencies = Set.ofList statBlock.Saves
          Hp = { Current = hp; Max = hp; Temp = 0 }
          HitDie = statBlock.Hp.Sides
          HitDice =
            { Current = statBlock.Hp.Count
              Max = statBlock.Hp.Count
              Recharge = OnLongRest }
          Attacks = statBlock.Attacks
          StatBlock = Some statBlock.Key // the block actually used (a commoner when none or an unknown key was asked for)
          ArmorClass = statBlock.Ac
          Conditions = Map.empty
          Exhaustion = 0
          Life = Alive
          Attitude = spec.Attitude
          Location = home
          Resources = Map.empty
          Equipped = Set.empty
          Purse = 0
          Tags = Set.empty
          Spells = None // no SRD stat block here casts spells
          Concentration = None
          Active = None
          DeathSaves = None
          Joined = None
          Brought = None
          Pronouns = given |> Option.bind _.Pronouns |> Option.orElse cast |> Option.orElse spec.Pronouns
          FightsWith = None
          Improved = None }

    let gear =
        [ for key in statBlock.Gear do
              match Srd.tryWeapon key, Srd.tryArmor key with
              | Some weaponData, _ -> weaponData.Name, Weapon key, true
              | None, Some armorData -> armorData.Name, Armor key, true
              | None, None -> () ]

    let own = gear |> List.map (fun (name, _, _) -> Slug.ofName name)

    let wanted =
        [ yield! gear
          match Arms.withLook character spec.Carrying with
          | Some(name, kind) -> name, kind, kind.IsWeapon
          | None -> ()
          // Their stat block's own gear, named again (#545), is the same gear.
          for name in spec.Carrying do
              if not (List.contains (Slug.ofName name) own) then
                  name, Gear, false ]

    let made = CharacterCreated(StoryArc.withPublicLook world character) :: madeFor world id wanted
    made @ Arms.settled (Evolve.fold world made) id

/// The events for a condition on a living character, once its checks have passed: the AddCondition op's, and code's
/// own for a won shove or grapple (Rulings, #133). The duration rules are `addCondition`'s (#138).
let conditionAdded (world: World) (character: Character) (condition: Condition) (minutes: int option) =
    addCondition world character condition minutes

// ---------- decide one op ----------

/// The arc's own person whom `spec` makes again (#356): a named, living non-player bound to the cast of the arc or of a
/// side quest, or one of a side job's people (#334: its asker, and who is at its place), by the same name.
let castNamesake (world: World) (spec: NewCharacter) : Character option =
    let cast =
        (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)

    let bound =
        cast
        |> List.choose (fun entry ->
            match entry.Bound with
            | Some(EntityRef.Character id, _) -> Some id
            | _ -> None)

    let ofJobs =
        [ for hook in world.Hooks do
              match hook.Holder with
              | ContactPerson asker -> asker
              | ContactPlace _ -> ()

              yield! hook.Place |> Option.map (_.Wants >> List.map fst) |> Option.defaultValue [] ]

    if Names.isNamedPerson spec.Name then
        bound @ ofJobs
        |> List.choose world.Characters.TryFind
        |> List.tryFind (fun person ->
            person.Kind = NonPlayer && person.Life <> Dead && Names.answersTo world person spec.Name)
    else
        None

/// The arc's own person comes to the scene instead of being made again (#356), as themselves: their id, look, hit points
/// and secret, and so the arc's hold on them. Of `spec` they take the attitude (Indifferent, the usual one for somebody
/// new, says nothing of them) and what it has them carry and they do not hold yet. Refused when they cannot come: they
/// cannot act or are held fast, no way leads there, they said no to coming along on this page, or `spec` is a she and they
/// are a he. The refusal does not say which, nor where they are: the DM screen shows it.
let private comesInstead
    (ctx: Context)
    (world: World)
    (spec: NewCharacter)
    (toward: LocationId)
    (person: Character)
    : Checked<Event list> =
    let deniedHere (op: Op) =
        ctx.Denials |> Option.exists (fun denials -> (Denials.contradiction denials world op).IsSome)

    let otherPerson =
        match person.Pronouns, spec.Pronouns with
        | Some Pronouns.She, Some Pronouns.He
        | Some Pronouns.He, Some Pronouns.She -> true
        | _ -> false

    let heldFast =
        not (Sheet.canAct person) || [ Grappled; Restrained ] |> List.exists person.Conditions.ContainsKey

    let attitude =
        if spec.Attitude = Indifferent || deniedHere (SetAttitude(person.Id, spec.Attitude)) then
            person.Attitude
        else
            spec.Attitude

    let held = World.itemsHeldBy person.Id world |> List.map (_.Name >> Names.nameKey) |> Set.ofList

    result {
        do!
            require
                [ not (
                      otherPerson
                      || heldFast
                      || World.isAway world person
                      || not (reachable world person.Location toward)
                      || deniedHere (MoveCharacter(person.Id, spec.Place))
                  ),
                  $"{spec.Name} cannot come into this page: leave them out, and then the beat must not show them; or, if this is somebody else, give them another name" ]

        do!
            if attitude = Hostile then
                withinBudget
                    ctx
                    world
                    { person with
                        Location = toward
                        Attitude = Hostile }
                    (Encounter.Moved(person.Name, placeName world toward))
            else
                Ok()

        return
            [ if person.Tags.Contains "hidden" then
                  TagRemoved(EntityRef.Character person.Id, "hidden")
              // A band's leader does not come without the band (docs/design/gangs.md).
              for one in person :: World.followers world person do
                  CharacterMoved(one.Id, toward)

                  if attitude <> one.Attitude then
                      AttitudeChanged(one.Id, attitude)
              yield!
                  spec.Carrying
                  |> List.filter (fun name -> not (held.Contains(Names.nameKey name)))
                  |> List.map (fun name -> name, Gear, false)
                  |> madeFor world person.Id ]
    }

let private decideCreateCharacter (ctx: Context) (world: World) (spec: NewCharacter) : Checked<Event list> =
    validation {
        let! id = newId world spec.Name
        and! locationId = place world spec.Place

        and! () =
            require
                [ notBlank "Name" spec.Name
                  notBlank "Visual" spec.Visual
                  (Srd.chosen spec.StatBlock |> Option.forall (Srd.tryStatBlock >> Option.isSome)),
                  $"""unknown stat block; use one of: {Srd.statBlockKeys |> String.concat ", "}, or {Srd.noKey}"""
                  // Each carried thing becomes an item with an id from its name.
                  for name in spec.Carrying do
                      Slug.ofName name <> "", $"Carrying: '{name}' is not a name (it gives an empty id)" ]

        // On a round page, code has just settled who is dead: a body here is not a new character (#220), whatever
        // its name (a wolf the party just killed is not "Grey Wolf" again, nor "Dead Grey Wolf", which got up and bit:
        // #524; nor is a dead Lean Wolf a "Dead Wolf": one such body was a zombie with a second set of gear). Off a round
        // page a name may be reused.
        do!
            world.Characters.Values
            |> Seq.tryFind (fun earlier ->
                ctx.RoundPage
                && earlier.Life = Dead
                && Names.isBodyOf earlier.Name spec.Name
                && (earlier.Location = world.PartyLocation || earlier.Location = locationId))
            |> function
                | Some body ->
                    Error
                        [ $"{body.Name} is dead here, with the id '{Id.character body.Id}': the body is not a new character, do not create them again" ]
                | None -> Ok()

        // A named person who is already here is not made again (#55): the Resolver is told their id, and the
        // metric of the same name (Eval Recreations) counts what slips by. Kinds and roles ("Wolf", "Hooded
        // Figure") are crowds and may repeat; so may the dead. The arc's own person who is elsewhere comes (#356).
        do!
            world.Characters.Values
            |> Seq.tryFind (fun earlier ->
                Names.isNamedPerson spec.Name
                && Names.answersTo world earlier spec.Name
                && earlier.Life <> Dead
                && (earlier.Location = world.PartyLocation || earlier.Location = locationId))
            |> function
                | Some existing ->
                    Error
                        [ $"{existing.Name} is already here, with the id '{Id.character existing.Id}': refer to that id, do not create them again" ]
                | None -> Ok()

        // Nor is a band whose leader the story has seen die (docs/design/gangs.md): else a new gang would come each time.
        do!
            world.Bands
            |> List.tryFind (fun band ->
                Names.isNamedPerson band.Called
                && Names.nameKey band.Called = Names.nameKey spec.Name
                && world.Characters.TryFind band.Leader |> Option.exists (fun leader -> leader.Life = Dead))
            |> function
                | Some band ->
                    let left =
                        band.Others
                        |> List.choose world.Characters.TryFind
                        |> List.filter (fun one -> one.Life <> Dead)
                        |> List.map (fun one -> $"{one.Name} ('{Id.character one.Id}')")

                    let fate =
                        if left.IsEmpty then
                            "are dead, all of them"
                        else
                            $"""are beaten; of them {left |> String.concat ", "} still lives"""

                    Error
                        [ $"{band.Called} {fate}, and {band.LeaderCalled} ('{Id.character band.Leader}'), who led them, is dead: do not create them again; others need another name" ]
                | None -> Ok()

        // Nor is the body of a named person who is here alive (#588): "Dead Cob", after a page that told a death the rules
        // did not make.
        do!
            world.Characters.Values
            |> Seq.tryFind (fun earlier ->
                Names.isNamedPerson earlier.Name
                && Names.bodyKey spec.Name <> Names.nameKey spec.Name
                && Names.bodyKey spec.Name = Names.nameKey earlier.Name
                && earlier.Life <> Dead
                && (earlier.Location = world.PartyLocation || earlier.Location = locationId))
            |> function
                | Some living ->
                    Error
                        [ $"{living.Name} is here and alive, with the id '{Id.character living.Id}': there is no body to create" ]
                | None -> Ok()

        // The leader of a band that the story has met, who stands somewhere else, comes too: no second band of the name.
        let bandLeader =
            world.Bands
            |> List.tryPick (fun band ->
                world.Characters.TryFind band.Leader
                |> Option.filter (fun leader ->
                    leader.Life <> Dead
                    && Names.isNamedPerson band.Called
                    && Names.nameKey band.Called = Names.nameKey spec.Name))

        match castNamesake world spec |> Option.orElse bandLeader with
        | Some person -> return! comesInstead ctx world spec locationId person
        | None ->
            let made spec =
                let events =
                    newNpc world spec locationId (CharacterId id)
                    |> List.map (function
                        | CharacterCreated body when isMadeDead spec -> CharacterCreated(asBody body)
                        | event -> event)

                events,
                events
                |> List.tryPick (function
                    | CharacterCreated character when character.Attitude = Hostile -> Some character
                    | _ -> None)

            // One too strong for the party comes all the same, as the page tells it, with a weaker stat block. Refused, it was
            // told on the page and was nobody in the log (docs/design/real-monsters.md).
            let weaker =
                option {
                    let! foe = snd (made spec)
                    let! oneOver, over = overBudget ctx world foe
                    let! refused = foe.StatBlock
                    let isIt = foe.Pronouns |> Option.forall _.IsIt
                    let! key = Encounter.standIn oneOver over isIt refused
                    return { spec with StatBlock = Some key }
                }

            let events, foe = weaker |> Option.defaultValue spec |> made

            do!
                foe
                |> Option.map (fun character ->
                    withinBudget
                        ctx
                        world
                        character
                        (Encounter.Created(character.Name, defaultArg character.StatBlock Srd.commoner.Key)))
                |> Option.defaultValue (Ok())

            return events
    }

let private decideCreateItem (world: World) (spec: NewItem) : Checked<Event list> =
    validation {
        let! id = newId world spec.Name
        and! newHolder = holder world None spec.Destination

        and! kind =
            let key = Srd.chosen spec.SrdKey |> Option.map Slug.ofName

            match spec.Category with
            | ItemCategory.Gear -> Ok Gear
            | ItemCategory.Treasure -> Ok(Treasure(max 0 (defaultArg spec.Worth 0)))
            | ItemCategory.Weapon ->
                key
                |> Option.bind Srd.tryWeapon
                |> Option.map (fun weapon -> Weapon weapon.Key)
                |> Result.requireSome
                    [ $"""a weapon needs an SRD key; use one of: {Srd.weapons |> List.map _.Key |> String.concat ", "}""" ]
            | ItemCategory.Armor ->
                key
                |> Option.bind Srd.tryArmor
                |> Option.map (fun armor -> Armor armor.Key)
                |> Result.requireSome
                    [ $"""armour needs an SRD key; use one of: {Srd.armor |> List.map _.Key |> String.concat ", "}""" ]

        and! () = require [ notBlank "Name" spec.Name; spec.Quantity >= 1, "Quantity must be at least 1" ]

        return
            [ ItemCreated
                  { Id = ItemId id
                    Name = Slug.toWords spec.Name
                    Kind = kind
                    Description = spec.Description
                    Holder = newHolder
                    Quantity = spec.Quantity
                    Tags = Set.empty } ]
    }

/// Why nobody gets from one place to the other while a way between them is shut (#567): with what is seen there when the
/// party is there to see it, and else how far they get.
let private shutOff (world: World) (from: LocationId) (toward: LocationId) : string option =
    World.shutBetween world from toward
    |> Option.map (fun way ->
        let name = World.placeName world

        let there =
            if way.Has world.PartyLocation then
                way.Seen
            else
                let nearEnd =
                    if (World.shutBetween world world.PartyLocation way.One).IsNone then way.One else way.Other

                $"If the party goes that way they get as far as {name nearEnd} [{Id.location nearEnd}] and no further."

        $"the way between {name way.One} and {name way.Other} is shut, so nobody gets to {name toward} on this page. {there} Make no other way there, and do not say what would open it")

/// Does the arc or a side story have a place of this name that no page has made yet?
let private isPlannedPlace (world: World) (name: string) =
    [ yield! world.Arc |> Option.map _.Cast |> Option.defaultValue []
      yield! world.Sides |> List.collect _.Cast ]
    |> List.exists (fun entry -> entry.Kind = CastPlace && entry.Bound.IsNone && Slug.samePlace entry.Name name)

/// The place a CreateLocation names that is already there (#368): the same name but for case and "the". Two inns may
/// each have a Common Room, so the name is enough only for the place it is to be joined to (the party's when it names
/// none) or one at most two ways from that; farther off the description must be word for word the same too, or begin with the
/// same six words, or nothing is told yet of the one there. Two ways off or known by its words only in the same land: each land
/// may have a pay office (#626, docs/design/twin-places.md).
/// So is the inside of the joint or of one beside it (#560, docs/design/place-in-place.md): "The Gull Interior" is the Gull,
/// where what waits for the party waits. The edge or the doorway only of the place where the party is. But a place that the
/// plan has by that name is made.
let private placeNamed (world: World) (spec: NewLocation) (connect: LocationId option) =
    let joint = connect |> Option.defaultValue world.PartyLocation

    let leadsTo toward (location: Location) = location.Exits |> List.exists (fun way -> way.To = toward)

    let beside (location: Location) =
        leadsTo joint location || world.Locations.TryFind joint |> Option.exists (leadsTo location.Id)

    let toldTheSame (location: Location) =
        spec.Description.Trim() <> "" && location.Description.Trim() = spec.Description.Trim()

    let sameLand (location: Location) = World.isSameLand world joint location.Id

    let twoWaysOff (location: Location) =
        world.Locations.TryFind joint
        |> Option.exists (
            _.Exits
            >> List.exists (fun way -> world.Locations.TryFind way.To |> Option.exists (leadsTo location.Id))
        )

    let firstWords (text: string) = (Slug.ofName text).Split '-' |> Array.truncate 6

    let begunTheSame (location: Location) =
        Slug.ofName location.Description <> ""
        && firstWords location.Description = firstWords spec.Description

    let isUntold (location: Location) = Slug.samePlace location.Description location.Name

    let named =
        world.Locations.Values
        |> Seq.filter (fun location -> Slug.samePlace spec.Name location.Name)
        |> Seq.toList

    let whole () =
        world.Locations.Values
        |> Seq.tryFind (fun location ->
            (location.Id = joint || beside location)
            && (Slug.isInsideOf location.Name spec.Name
                || location.Id = world.PartyLocation && Slug.isEdgeOf location.Name spec.Name))

    let known location = sameLand location && (begunTheSame location || isUntold location)

    [ (fun (location: Location) -> location.Id = joint)
      beside
      toldTheSame
      fun location -> twoWaysOff location && sameLand location
      known ]
    |> List.tryPick (fun isIt -> named |> List.tryFind isIt)
    |> Option.orElseWith (fun () -> if isPlannedPlace world spec.Name then None else whole ())

/// The place that a CreateLocation is joined to, when it would really be a new one: not one that is there already
/// (`placeNamed`), and not one that the plan has by that name (#560).
let newPlaceAt (world: World) (spec: NewLocation) =
    let joint = spec.ConnectTo |> Option.traverseResult (place world) |> Result.toOption

    match joint |> Option.map (Option.defaultValue world.PartyLocation) with
    | Some at when (placeNamed world spec (Some at)).IsNone && not (isPlannedPlace world spec.Name) ->
        world.Locations.TryFind at
    | _ -> None

/// The known place that an op takes the party to: by a move, or by a "new" place that is there already (#626).
let goesTo (world: World) (op: Op) : LocationId option =
    match op with
    | MoveParty toward -> Some toward
    | CreateLocation spec when spec.PartyEntersNow ->
        spec.ConnectTo
        |> Option.traverseResult (place world)
        |> Result.toOption
        |> Option.bind (placeNamed world spec)
        |> Option.map _.Id
        |> Option.filter ((<>) world.PartyLocation)
    | _ -> None

/// Whether this is the name of a whole land (#365): of a map, or of the one where an act to come happens. A place of that
/// name beside the party would be days off its mark.
let private isLand (world: World) (name: string) =
    let toCome = world.Arc |> Option.map (_.Acts >> List.choose _.Land) |> Option.defaultValue []

    (world.Regions |> List.map _.Name) @ toCome |> List.exists (Slug.samePlace name)

/// The ops of the answer that the rules judge together.
let private answersOps (ctx: Context) = ctx.Denials |> Option.map _.Ops |> Option.defaultValue []

let private decideCreateLocation (ctx: Context) (world: World) (spec: NewLocation) : Checked<Event list> =
    validation {
        let joint = spec.ConnectTo |> Option.traverseResult (place world)
        let known = joint |> Result.toOption |> Option.bind (placeNamed world spec)

        let! id =
            match known with
            | Some place -> Ok place.Id
            | None -> newId world spec.Name |> Result.map LocationId

        and! connect = joint

        and! () =
            require
                [ notBlank "Name" spec.Name
                  notBlank "Visual" spec.Visual
                  not (isLand world spec.Name),
                  $"{spec.Name} is a whole land and no place in it; the way to another land is a long road, and the party is not there yet" ]

        let enters = spec.PartyEntersNow && id <> world.PartyLocation

        let routed =
            (connect |> Option.exists (reachable world world.PartyLocation))
            || (known.IsSome && reachable world world.PartyLocation id)

        // Where the new place, or the known one of that name, would be joined on (#567).
        let shut =
            match connect with
            | Some from when known.IsSome && from <> id -> shutOff world from id
            | _ -> None
            |> Option.orElseWith (fun () ->
                if enters then
                    (if known.IsSome then Some id else connect) |> Option.bind (shutOff world world.PartyLocation)
                else
                    None)

        // Entering needs a route from the party's place (#83): the new place must join one the party can reach
        // by exits, here included. That is MoveParty's rule, so it allows exactly what CreateLocation (not
        // entering) followed by MoveParty already allows; joining only "here" would make the one op stricter
        // than the two.
        let! () =
            require
                [ not enters || world.Combat.IsNone, "the party is in a fight; it leaves only by a Flee order (#99)"
                  shut.IsNone, Option.defaultValue "" shut
                  shut.IsSome || not enters || connect.IsSome || routed,
                  "the party can only enter a new place connected to a known one"
                  shut.IsSome || not enters || connect.IsNone || routed,
                  "the party can only enter a new place joined to here or to a place it can reach from here" ]

        let way from toward label =
            let there =
                world.Locations.TryFind from |> Option.exists (_.Exits >> List.exists (fun way -> way.To = toward))

            if there then
                []
            else
                [ ExitAdded(
                      from,
                      { To = toward
                        Label = label
                        Tags = Set.empty }
                  ) ]

        let made =
            [ if known.IsNone then
                  LocationCreated
                      { Id = id
                        Name = spec.Name
                        Description = spec.Description
                        Visual = spec.Visual
                        Exits = []
                        Tags = Set.empty }
              match connect with
              // A known place that one can walk to from there needs no new way: its own may be long.
              | Some from when from <> id && not (known.IsSome && reachable world from id) ->
                  yield! way from id spec.WayThere
                  yield! way id from spec.WayBack
              | _ -> () ]

        return made @ (if enters then Escorted.moves (answersOps ctx) (Evolve.fold world made) id else [])
    }

let private decideAddExit (world: World) (from, toward, label) : Checked<Event list> =
    validation {
        let! origin = findLocation world from
        and! endpoint = findLocation world toward
        and! () = require [ notBlank "label" label ]

        do!
            require
                [ origin.Id <> endpoint.Id, "an exit cannot lead to the same place"
                  (shutOff world origin.Id endpoint.Id).IsNone,
                  shutOff world origin.Id endpoint.Id |> Option.defaultValue ""
                  not (origin.Exits |> List.exists (fun exit -> exit.To = endpoint.Id)),
                  $"{origin.Name} already has an exit to {endpoint.Name}" ]

        return
            [ ExitAdded(
                  origin.Id,
                  { To = endpoint.Id
                    Label = label
                    Tags = Set.empty }
              ) ]
    }

/// The party's prisoner goes nowhere alone (docs/design/bound.md): the ops may come in any order.
let private walksOff (ctx: Context) (world: World) (person: Character) (destination: LocationId) =
    World.isBound world person
    && destination <> person.Location
    && destination <> world.PartyLocation
    && not (List.contains (MoveParty destination) (answersOps ctx))
    && not (List.contains (RemoveCondition(person.Id, Restrained)) (answersOps ctx))

let private decideMoveCharacter (ctx: Context) (world: World) (who, toward) : Checked<Event list> =
    validation {
        let! character = findCharacter world who
        and! destination = place world toward

        do!
            require
                [ character.Kind = NonPlayer, $"{character.Name} is in the party; the party moves together (MoveParty)"
                  alive character
                  not (World.isAway world character),
                  $"{character.Name} waits where the party told them to; leave them there"
                  not (inFight world character.Id), $"{character.Name} is in the fight; code moves combatants (#99)"
                  not (walksOff ctx world character destination),
                  $"{character.Name} is tied up, and goes only where the party leads them"
                  (shutOff world character.Location destination).IsNone,
                  shutOff world character.Location destination |> Option.defaultValue "" ]

        // A Hostile foe moved in is an arrival at its new place (#171).
        do!
            if character.Attitude = Hostile && character.Life = Alive && character.Location <> destination then
                withinBudget
                    ctx
                    world
                    { character with
                        Location = destination }
                    (Encounter.Moved(character.Name, placeName world destination))
            else
                Ok()

        // Somebody who is already there goes nowhere: told as news, they arrive a second time (#492).
        // A band's leader does not go without the band.
        return
            if character.Location = destination then
                []
            else
                character :: World.followers world character
                |> List.map (fun one -> CharacterMoved(one.Id, destination))
    }

let private decideMoveParty (ctx: Context) (world: World) toward : Checked<Event list> =
    result {
        let! destination = findLocation world toward
        let shut = shutOff world world.PartyLocation destination.Id

        do!
            require
                [ world.Combat.IsNone, "the party is in a fight; it leaves only by a Flee order (#99)"
                  destination.Id <> world.PartyLocation, "the party is already there"
                  shut.IsNone, Option.defaultValue "" shut
                  shut.IsSome || reachable world world.PartyLocation destination.Id,
                  $"no route from here to {destination.Name}; create or connect it first" ]

        return Escorted.moves (answersOps ctx) world destination.Id
    }

/// The answer's ops come in any order, and the party may leave before the op that picks a thing up (#370). A thing not
/// moved since the page began (`start`), in the place where the member who takes it stood then, was within reach.
let private wasWithinReach (start: World) (world: World) (item: Item) (Destination target) =
    let placeIn (at: World) (found: Item) = placeOf at Set.empty found.Holder

    option {
        let! taker = Denials.holderOf world Set.empty target
        let! stood = start.Characters.TryFind taker |> Option.map _.Location
        let! lay = start.Items.TryFind item.Id |> Option.bind (placeIn start)

        // Between two of the party as the page began, though one of them stays behind (#582).
        let isWithinParty =
            List.contains taker start.Party
            && World.keeperOf start start.Items[item.Id]
               |> Option.exists (fun keeper -> List.contains keeper start.Party)

        return lay = stood && (isWithinParty || List.contains taker world.Party && placeIn world item = Some lay)
    }
    |> Option.defaultValue false

let private decideTransferItem (start: World) (world: World) (id, toward) : Checked<Event list> =
    validation {
        let! item = findItem world id
        and! newHolder = holder world (Some id) toward

        // An item changes hands only within one place (#54): a reward is not handed over by someone elsewhere.
        do!
            match placeOf world Set.empty item.Holder, placeOf world Set.empty newHolder with
            | Some from, Some into when from <> into && not (wasWithinReach start world item toward) ->
                let (Destination target) = toward

                Error
                    [ $"{item.Name} is at {placeName world from} but '{target}' is at {placeName world into}; "
                      + "an item changes hands only within one place (move someone there first)" ]
            | _ -> Ok()

        let unequip =
            [ for character in world.Characters.Values do
                  if character.Equipped.Contains item.Id && newHolder <> HeldBy character.Id then
                      Unequipped(character.Id, item.Id) ]

        let transfer = [ ItemTransferred(item.Id, newHolder) ]

        let events =
            // Laid down in a fight: it leaves the hand first, so that the log knows whether it was ready (#535).
            if world.Combat.IsSome && item.Kind.IsWeapon && newHolder.IsInLocation then
                transfer @ unequip
            else
                unequip @ transfer

        // The one who let go of it may have lost armour: recompute their AC.
        let previousHolder =
            option {
                let! owner =
                    unequip
                    |> List.tryPick (function
                        | Unequipped(owner, _) -> Some owner
                        | _ -> None)

                return! world.Characters.TryFind owner
            }

        return
            previousHolder
            |> Option.map (fun holder -> acAfter world holder events)
            |> Option.defaultValue events
    }

let private decideDestroyItem (ctx: Context) (world: World) (id, reason) : Checked<Event list> =
    result {
        let! item = findItem world id

        // On a round page code settles the fight: the party's held or worn gear (a pack's contents too) is not
        // destroyed, because a foe died or the round ended (#221). Someone's gear is lost only off a round page.
        let owner =
            containerChain world item.Id
            |> List.tryPick (fun link ->
                match world.Items.TryFind link with
                | Some { Holder = HeldBy who } -> world.Characters.TryFind who
                | _ -> None)

        do!
            match owner with
            | Some wearer when ctx.RoundPage && wearer.Kind = PlayerCharacter ->
                Error
                    [ $"{item.Name} is {wearer.Name}'s gear and a round does not destroy it: leave it with them, do not use DestroyItem here" ]
            | _ -> Ok()

        let wearers = world.Characters.Values |> Seq.filter _.Equipped.Contains(item.Id) |> Seq.toList
        let unequip = wearers |> List.map (fun character -> Unequipped(character.Id, item.Id))

        // Whoever wore it (a shield, armour) may have a new AC.
        return
            wearers
            |> List.fold
                (fun events wearer -> acAfter world wearer events)
                (unequip @ spilled world item @ [ ItemDestroyed(item.Id, reason) ])
    }

/// Whether this `Damage` is a blow that lands on nobody, since no fight is on (#578). Not a hurt that is applied already or a
/// dead hero's: those are refused for their own reasons. A round page plays its blows itself, and the page that ends a
/// fight has no fight left in the world.
let isBlowOutsideFight (ctx: Context) (world: World) (who: CharacterId) (reason: string) : bool =
    not ctx.RoundPage
    && not (ctx.AttackedThisPage.Contains who)
    && World.tryCharacter who world |> Option.exists (fun hero -> hero.Life <> Dead)
    && Blow.isBlow world who reason

let private decideDamage (ctx: Context) (world: World) (who, reason, severity, damageType) : Checked<Event list> =
    result {
        let! character = findCharacter world who

        do!
            require
                [ alive character
                  not (ctx.AttackedThisPage.Contains who),
                  $"{character.Name} was attacked this page and that damage is already applied; Damage is for hazards" ]

        do!
            require
                [ not (isBlowOutsideFight ctx world who reason),
                  $"no fight is on, so this blow lands on nobody and {character.Name} is not hurt. Leave this Damage out and write the Beat again: the blow misses {character.Name}, or a shield, a wall or the ground stops it. No wound, blood or pain from it in the Beat, and no op that tells of one" ]

        let level = if character.Kind = PlayerCharacter then character.Level else partyLevel world
        let dice = Srd.hazardDamage severity level
        let faces, amount = Rng.roll ctx.Rng dice
        let hurt = damageRolled ctx.Rng world false character amount damageType reason
        return hurt @ diceKept (OfHazard character.Id) [ Dice.kept dice faces ] hurt
    }

/// The most that a fall on a page with a lost roll takes from a hero who had at least half their hit points (#583,
/// docs/design/slip-falls.md): all but one. One bad roll does not fell a healthy hero, however high the story has them. Not in
/// a fight, whose pages have no `Denials`, nor without a lost roll: who jumps falls as far as it is. Nor at Hard (`Denials.SparesSlips`).
let private slipSpares (ctx: Context) (world: World) (character: Character) : int option =
    let hp = character.Hp

    if
        ctx.Denials |> Option.exists (fun page -> page.Failed && page.SparesSlips)
        && world.Combat.IsNone
        && List.contains character.Id world.Party
        && character.Life = Alive
        && hp.Current * 2 >= hp.Max
    then
        Some(hp.Current + hp.Temp - 1)
    else
        None

let private decideFall (ctx: Context) (world: World) (who, feet, reason) : Checked<Event list> =
    result {
        let! character = findCharacter world who
        do! require [ alive character; feet >= 0, "Feet must not be negative" ]

        match Srd.fallDamage feet with
        | None -> return [] // under 10 feet: no damage (SRD)
        | Some dice ->
            let faces, rolled = Rng.roll ctx.Rng dice

            let amount, reason =
                match slipSpares ctx world character with
                | Some most when rolled > most -> most, $"{reason}, but catches hold on the way down"
                | _ -> rolled, reason

            let hurt = damageRolled ctx.Rng world false character amount Bludgeoning reason

            let dead =
                hurt
                |> List.exists (function
                    | LifeChanged(_, Dead) -> true
                    | _ -> false)

            let unhurt =
                hurt
                |> List.forall (function
                    | Damaged(_, taken, _, _, _) -> taken = 0
                    | _ -> true)

            // The SRD's fall leaves a creature that took damage Prone (going Down already adds it).
            let proneAlready =
                hurt
                |> List.exists (function
                    | ConditionAdded(_, Prone, _) -> true
                    | _ -> false)

            let told = diceKept (OfHazard character.Id) [ Dice.kept dice faces ] hurt

            return
                if dead || proneAlready || unhurt || character.Conditions.ContainsKey Prone then
                    hurt @ told
                else
                    hurt @ [ ConditionAdded(character.Id, Prone, None) ] @ told
    }

let private decideHeal (ctx: Context) (start: World) (world: World) (who, reason, size) : Checked<Event list> =
    result {
        let! character = findCharacter world who
        let isUnhurt = character.Hp.Current >= character.Hp.Max
        let ops = ctx.Denials |> Option.map _.Ops |> Option.defaultValue []
        let isOnlyDrunk = isUnhurt && Potions.isDrunkUnhurt start world ops who reason
        do! require [ alive character; not isUnhurt || isOnlyDrunk, $"{character.Name} is not hurt" ]

        let healing =
            match Srd.healDice (Potions.healSize start world who reason size) with
            | Some dice -> healRolled character dice (Rng.roll ctx.Rng dice)
            | None -> heal character (character.Hp.Max - character.Hp.Current)

        return if isOnlyDrunk then [] else healing
    }

/// Paid care (#250): the coin and the hit points together, or neither.
let private decideTendWound (ctx: Context) (world: World) (healer, patient, payer, price) : Checked<Event list> =
    validation {
        let! tender = findCharacter world (Id.ofHealer healer)
        and! hurt = findCharacter world patient
        and! paying = findCharacter world payer

        do!
            require
                [ not ctx.RoundPage && world.Combat.IsNone, "nobody tends wounds in a fight"
                  Care.patients world |> List.exists (fun person -> person.Id = hurt.Id),
                  $"{hurt.Name} is not a hurt party member here"
                  (Care.patients world).IsEmpty
                  || Care.healers world |> List.exists (fun person -> person.Id = tender.Id),
                  $"{tender.Name} cannot tend a wound now: a healer is someone here outside the party, able to act and not hostile"
                  List.contains paying.Id world.Party,
                  $"{paying.Name} is not a party member: a member pays for the care"
                  price > 0, "the price must be above 0"
                  price <= paying.Purse, $"{paying.Name} has only {paying.Purse} gold" ]

        return
            GoldChanged(paying.Id, -price)
            :: GoldChanged(tender.Id, price)
            :: healRolled hurt Srd.careDice (Rng.roll ctx.Rng Srd.careDice)
    }

let private decideAddCondition (world: World) (who, condition, minutes) : Checked<Event list> =
    result {
        let! character = findCharacter world who
        // No minutes (null, 0 or less) is never refused: code picks the duration (#138, `addCondition`).
        do! require [ alive character ]
        return addCondition world character condition minutes
    }

let private decideRemoveCondition (world: World) (who, condition) : Checked<Event list> =
    result {
        let! character = findCharacter world who

        do!
            require
                [ character.Conditions.ContainsKey condition, $"{character.Name} is not {condition}"
                  not (condition = Unconscious && character.Life = Down),
                  $"{character.Name} is down at 0 HP; heal them instead"
                  // SRD 5.2.1 Unconscious: a downed PC is Prone until they wake (#94).
                  not (condition = Prone && character.Life = Down),
                  $"{character.Name} is down and unconscious, so stays Prone; heal them first" ]

        return [ ConditionRemoved(character.Id, condition) ]
    }

let private decideAddExhaustion (world: World) (who, levels) : Checked<Event list> =
    result {
        let! character = findCharacter world who
        do! require [ alive character; levels <> 0, "levels must not be zero" ]
        let level = max 0 (min 6 (character.Exhaustion + levels))

        // Removing a level at 0 (or adding one at 6) changes nothing: no event (#88).
        return
            [ if level <> character.Exhaustion then
                  ExhaustionSet(character.Id, level)
              if level = 6 && character.Exhaustion <> 6 then
                  LifeChanged(character.Id, Dead) ]
    }

let private decideSetAttitude (ctx: Context) (world: World) (who, attitude) : Checked<Event list> =
    result {
        let! character = findCharacter world who

        do!
            require
                [ alive character
                  character.Kind = NonPlayer, "attitude is for NPCs"
                  character.Attitude <> attitude, $"{character.Name} is already {attitude}"
                  not (attitude = Hostile && World.isBound world character),
                  $"{character.Name} is tied up, and can turn on nobody"
                  // A foe stops fighting only with a cause this round (§3.2), not because the fight is dull.
                  not (
                      foeInFight world character.Id
                      && character.Attitude = Hostile
                      && not (ctx.MayStopFighting.Contains character.Id)
                  ),
                  $"{character.Name} has no cause to stop fighting" ]

        // Turning on the party is a Hostile arrival (#134); an attack still turns anyone Hostile (Mechanics).
        do!
            if attitude = Hostile && character.Kind = NonPlayer && character.Life = Alive then
                withinBudget
                    ctx
                    world
                    { character with Attitude = Hostile }
                    (Encounter.Turned(character.Name, character.Attitude))
            else
                Ok()

        // A band turns, gives way or is won over as one.
        return
            character :: World.bandMates world character
            |> List.map (fun one -> AttitudeChanged(one.Id, attitude))
    }

// Tags and fact keys are normalised to slugs ("climb_path" -> "climb-path") rather than rejected.

let private decideSetTag (world: World) (target, tag) : Checked<Event list> =
    validation {
        let tag = Slug.ofName tag
        let! () = entityExists world target

        and! () =
            require
                [ Slug.isValid tag, "tag must be a short word or phrase like 'locked'"
                  // On an item, "destroyed" hides it from everything (ItemDestroyed); only DestroyItem sets it.
                  not (target.IsItem && tag = "destroyed"), "to destroy an item use DestroyItem" ]

        return [ TagSet(target, tag) ]
    }

let private decideRemoveTag (world: World) (target, tag) : Checked<Event list> =
    result {
        let tag = Slug.ofName tag
        let! () = entityExists world target
        return [ TagRemoved(target, tag) ]
    }

let private decideSetFact (key, value) : Checked<Event list> =
    result {
        let key = Slug.ofName key
        do! require [ Slug.isValid key, "fact key must be a short word or phrase"; notBlank "value" value ]
        return [ FactSet(key, value) ]
    }

let private decideAddLore (world: World) text : Checked<Event list> =
    result {
        do! require [ notBlank "text" text; not (List.contains text world.Lore), "that is already in the lore" ]

        return [ LoreAdded text ]
    }

let private decideStartQuest (world: World) (title, goal) : Checked<Event list> =
    validation {
        let! id = newId world title
        and! () = require [ notBlank "title" title; notBlank "goal" goal ]

        return
            [ QuestStarted
                  { Id = QuestId id
                    Title = title
                    Goal = goal
                    Notes = []
                    Status = Active } ]
    }

let private decideUpdateQuest (world: World) (id, note) : Checked<Event list> =
    validation {
        let! quest = findQuest world id
        and! () = require [ notBlank "note" note ]
        do! require [ quest.Status = Active, $"'{quest.Title}' is over" ]
        return [ QuestNoted(quest.Id, note) ]
    }

let private decideQuestEnd (world: World) (op: Op) (id, outcome) : Checked<Event list> =
    validation {
        let! quest = findQuest world id
        and! () = require [ notBlank "outcome" outcome ]
        do! require [ quest.Status = Active, $"'{quest.Title}' is already over" ]

        // A completed quest pays High XP by rule (#133, move 6 of the #130 audit); a failed one pays nothing.
        return
            match op with
            | CompleteQuest _ -> QuestEnded(quest.Id, Completed outcome) :: questXp world
            | _ -> [ QuestEnded(quest.Id, Failed outcome) ]
    }

let private decideAdvanceTime (world: World) minutes : Checked<Event list> =
    result {
        do! require [ minutes > 0 && minutes <= 60 * 24 * 30, "minutes must be between 1 and 43200 (30 days)" ]
        return advanceTime world minutes
    }

let private decideSetWeather weather : Checked<Event list> =
    result {
        do! require [ notBlank "weather" weather ]
        return [ WeatherSet weather ]
    }

// Code pays quests and foes by rule (#133); the Resolver's own award is a small bonus for clever play, so
// any size it asks for pays Low.

let private decideAwardXp (world: World) reason : Checked<Event list> =
    result {
        do! require [ notBlank "reason" reason; not world.Party.IsEmpty, "there is no party" ]
        return awardXp world Low
    }

let private decideEquip (world: World) (who, id) : Checked<Event list> =
    validation {
        let! character = findCharacter world who
        and! item = findItem world id

        do!
            require
                [ not (World.isAnimal character), $"{character.Name} is an animal, which wears and wields nothing"
                  item.Holder = HeldBy character.Id, $"{character.Name} is not holding {item.Name}"
                  not (character.Equipped.Contains item.Id), $"{item.Name} is already equipped"
                  (match item.Kind with
                   | Weapon _
                   | Armor _ -> true
                   | _ -> false),
                  $"{item.Name} is not a weapon or armour" ]

        // One suit of armour and one shield at a time: equipping replaces.
        let sameSlot (other: Item) =
            match item, other with
            | Sheet.ShieldItem _, Sheet.ShieldItem _
            | Sheet.BodyArmorItem _, Sheet.BodyArmorItem _ -> true
            | _ -> false

        let replaced =
            Sheet.equippedItems world character
            |> List.filter sameSlot
            |> List.map (fun other -> Unequipped(character.Id, other.Id))

        return acAfter world character (replaced @ [ Equipped(character.Id, item.Id) ])
    }

let private decideUnequip (world: World) (who, id) : Checked<Event list> =
    validation {
        let! character = findCharacter world who
        and! item = findItem world id
        do! require [ character.Equipped.Contains item.Id, $"{item.Name} is not equipped" ]
        return acAfter world character [ Unequipped(character.Id, item.Id) ]
    }

let private decideSpendResource (world: World) (who, name, amount) : Checked<Event list> =
    result {
        let! character = findCharacter world who

        let! resource =
            character.Resources.TryFind name
            |> Result.requireSome
                [ $"""{character.Name} has no resource '{name}' (has: {character.Resources.Keys |> String.concat ", "})""" ]

        do!
            require
                [ amount > 0, "amount must be positive"
                  resource.Current >= amount, $"{character.Name} has only {resource.Current} {name}"
                  // A slot is spent by the cast itself (#119), never by an op.
                  not (Spellcasting.isSlotPool name), "spell slots are spent by casting, not by an op"
                  // A feature's uses are spent by the feature itself (#27, `useFeature`), never by an op.
                  not (Features.isPool name), "a class feature's uses are spent by using it, not by an op"
                  name <> Srd.BreathPool && name <> Srd.BreathSign, "a breath is spent by breathing, not by an op" ]

        return [ ResourceSet(character.Id, name, resource.Current - amount) ]
    }

/// A shopkeeper pays and is paid out of the till, as at the counter. What the till does not hold comes out of their own purse: half a
/// payment refused would leave a hero with gold that nobody paid.
let private decideChangeGold (world: World) (who, gold) : Checked<Event list> =
    result {
        let! character = findCharacter world who

        let shop = if List.contains who world.Party then None else world.Shops.TryFind who

        let has = character.Purse + (shop |> Option.map _.Till |> Option.defaultValue 0)

        do!
            require
                [ gold <> 0, "gold must not be zero"
                  not (gold > 0 && World.isAnimal character),
                  $"{character.Name} is an animal and keeps no coin: give it to someone who does"
                  has + gold >= 0, $"{character.Name} has only {has} gold" ]

        return
            [ match shop with
              | Some shop ->
                  let till = max 0 (shop.Till + gold)

                  if till <> shop.Till then
                      ShopSet(who, { shop with Till = till })

                  if shop.Till + gold < 0 then
                      GoldChanged(who, shop.Till + gold)
              | None -> GoldChanged(who, gold) ]
    }

/// Someone here promises the party a reward now (#245): present, able to speak for themself, outside the party and
/// not Hostile; coin above 0 or an item they hold, not both; a reason; no promise of theirs still open; and not the reward
/// they have just paid (#332), unless the answer starts a quest (`newJob`).
let private decidePromiseReward
    (world: World)
    (newJob: bool)
    (who: CharacterId, gold: int, item: ItemId option, reason: string)
    : Checked<Event list> =
    validation {
        let! promiser = findCharacter world who
        let id = Promises.nextId world who

        do!
            require
                [ promiser.Location = world.PartyLocation && Sheet.canAct promiser,
                  $"{promiser.Name} is not here and able to promise anything"
                  not (world.Party |> List.contains who), "the party does not promise itself rewards"
                  promiser.Attitude <> Hostile, $"{promiser.Name} is hostile and promises nothing"
                  (gold > 0) <> item.IsSome,
                  "promise coin (gold above 0) or an item they hold (gold 0), not both or neither"
                  item
                  |> Option.forall (fun id ->
                      world.Items.TryFind id |> Option.exists (fun found -> found.Holder = HeldBy who)),
                  $"{promiser.Name} can promise only an item they hold"
                  notBlank "reason" reason
                  not (Promises.opened world |> List.exists (fun promise -> promise.From = who)),
                  $"{promiser.Name} has a promise to the party not yet paid"
                  newJob || not (Promises.justPaid world who gold item),
                  $"{promiser.Name} has just paid the party this same reward, and it is not promised again; leave the PromiseReward out" ]

        return
            [ PromiseMade
                  { Id = id
                    From = who
                    Amount = max gold 0
                    Item = item
                    For = reason
                    Made = world.Clock
                    Open = true } ]
    }

/// A promise still owed is paid in one op that carries the whole payment (#251, docs/design/exploit-hunter.md section
/// 24): its promiser here and able to act; a party member receives it; coin and the items the promiser holds
/// (hands or containers), each once. A promise of coin takes coin and treasure, worth above 0 and no more than what is
/// still owed: all of it settles the promise (`PromiseKept`), less pays that part (`PromisePaid`). A promise of an
/// item takes that item and no coin. A member who promised it before they joined (#224) pays out of their purse, as far
/// as it goes: nobody counted a stranger's coin, so the debt is never refused for it (#324). One bad part rejects the
/// whole op. The events are the parts' own (items handed
/// over, coin gained, the purse it came out of used up: `Promises.paidFrom`, #354) and then the promise's.
let private decidePayPromise
    (world: World)
    (id: PromiseId, receiver: CharacterId, gold: int, items: ItemId list)
    : Checked<Event list> =
    let money = Gold.words

    validation {
        let! owed =
            Promises.opened world
            |> List.tryFind (fun promise -> promise.Id = id)
            |> Result.requireSome
                [ $"no promise '{Id.promise id}' is owed to the party (paid already, or its promiser is dead or no longer holds the item)" ]

        and! taker = findCharacter world receiver

        let! promiser = findCharacter world owed.From
        let found = items |> List.choose world.Items.TryFind
        let value = gold + (found |> List.sumBy Promises.worth)
        let nameOf (item: ItemId) = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

        do!
            require
                [ promiser.Location = world.PartyLocation && Sheet.canAct promiser,
                  $"{promiser.Name} is not here and able to pay"
                  world.Party |> List.contains taker.Id,
                  $"{taker.Name} is not in the party: a promise is paid to a party member"
                  // A promiser may have joined since (#224).
                  taker.Id <> promiser.Id, $"{promiser.Name} cannot pay a promise to themselves"
                  not (World.isAnimal taker), $"{taker.Name} is an animal: a promise is paid to a hero"
                  taker.Life <> Dead, $"{taker.Name} is dead: a promise is paid to a living hero"
                  gold >= 0, "gold must not be negative"
                  gold > 0 || not items.IsEmpty, "a payment holds coin or items"
                  List.distinct items = items, "name each item once"
                  yield!
                      items
                      |> List.map (fun item ->
                          Promises.holds world promiser.Id item, $"{nameOf item} is not {promiser.Name}'s to give")
                  match owed.Item with
                  | Some promised ->
                      items = [ promised ] && gold = 0,
                      $"{promiser.Name} promised the {nameOf promised}: pay that item alone, with no coin"
                  | None ->
                      found |> List.forall (fun item -> Promises.worth item > 0),
                      $"{promiser.Name} promised coin: pay it in coin or treasure"
                  match owed.Item with
                  | Some _ -> true, ""
                  | None -> value <= owed.Amount, $"this pays {money value} but {money owed.Amount} is owed" ]

        let handed =
            items
            |> List.fold
                (fun (sofar: Checked<World * Event list>) item ->
                    sofar
                    |> Result.bind (fun (current, events) ->
                        // Someone elsewhere pays nothing, wherever they were when the page began.
                        decideTransferItem current current (item, Destination(Id.character receiver))
                        |> Result.map (fun moved -> Evolve.fold current moved, events @ moved)))
                (Ok(world, []))

        let! _, moved = handed

        let settled =
            if owed.Item.IsSome || value >= owed.Amount then
                PromiseKept owed.Id
            else
                PromisePaid(owed.Id, value)

        return
            moved
            @ [ if gold > 0 then
                    GoldChanged(receiver, gold)

                    if List.contains promiser.Id world.Party && promiser.Purse > 0 then
                        GoldChanged(promiser.Id, -(min gold promiser.Purse)) ]
            @ (Promises.paidFrom (Evolve.fold world moved) owed gold
               |> Option.map (fun purse -> spilled world purse @ [ ItemDestroyed(purse.Id, Promises.paidOut) ])
               |> Option.defaultValue [])
            @ [ settled ]
    }

/// Words of a look that say somebody is out or dead ("unconscious and battered", "is now dead").
let private outOrDead =
    System.Text.RegularExpressions.Regex(
        @"\b(?:unconscious|lifeless|comatose|out cold|knocked out|passed out)\b|(?:^\W*|\b(?:is|lies|lying|remains|now)\s+(?:now\s+)?)dead\b(?!\s+\w*(?:tired|weary|calm|still|silent|set))",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
        ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )

/// ... and that it is over ("no longer unconscious", "awake again after being knocked out"): such a look may replace an old one.
let private isOver =
    System.Text.RegularExpressions.Regex(
        @"\b(?:no longer|not|was|were|after|awake|awakes|awoke|wakes|woke|woken|waking)\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase
        ||| System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )

/// How somebody looks never says their secret role (#505); no event when it says nothing else. Of a party member it never says
/// that they are out or dead (#591): their hit points and life say so, and the look would stay on every later page and on
/// their portrait after they wake.
let private decideUpdateDescription (world: World) (target, text) : Checked<Event list> =
    validation {
        let! () = entityExists world target

        and! () =
            require
                [ notBlank "text" text
                  (match target with
                   | Location _ -> false
                   | _ -> true),
                  "a place keeps its description; mark lasting changes with SetTag (e.g. 'flooded', 'burned') or SetFact" ]

        let text =
            match target with
            | Character id -> StoryArc.withoutRole world world.Characters[id].Name text
            | _ -> text

        let isStateOfHero =
            match target with
            | Character id -> List.contains id world.Party && outOrDead.IsMatch text && not (isOver.IsMatch text)
            | _ -> false

        return
            [ if text <> "" && not isStateOfHero then
                  DescriptionUpdated(target, text) ]
    }

// No events here: initiative is rolled at commit (`Combat.ambush`), against the page's final world.

let private decideStartFight (world: World) foes : Checked<Event list> =
    validation {
        let! characters = foes |> List.distinct |> List.traverseValidationA (findCharacter world)

        do!
            require
                [ world.Combat.IsNone, "a fight is already on"
                  not foes.IsEmpty, "name the foes"
                  yield!
                      characters
                      |> List.collect (fun foe ->
                          [ foe.Kind = NonPlayer, $"{foe.Name} is in the party"
                            foe.Location = world.PartyLocation, $"{foe.Name} is not here"
                            foe.Life = Alive, $"{foe.Name} cannot fight"
                            foe.Attitude = Hostile, $"{foe.Name} is not hostile" ]) ]

        return []
    }

let private decideOp (ctx: Context) (start: World) (world: World) (op: Op) : Checked<Event list> =
    match op with
    | CreateCharacter spec -> decideCreateCharacter ctx world spec
    | CreateItem spec -> decideCreateItem world spec
    | CreateLocation spec -> decideCreateLocation ctx world spec
    | AddExit(from, toward, label) -> decideAddExit world (from, toward, label)
    | MoveCharacter(who, toward) -> decideMoveCharacter ctx world (who, toward)
    | MoveParty toward -> decideMoveParty ctx world toward
    | TransferItem(id, toward) -> decideTransferItem start world (id, toward)
    | DestroyItem(id, reason) -> decideDestroyItem ctx world (id, reason)
    | Damage(who, reason, severity, damageType) -> decideDamage ctx world (who, reason, severity, damageType)
    | Fall(who, feet, reason) -> decideFall ctx world (who, feet, reason)
    | Heal(who, reason, size) -> decideHeal ctx start world (who, reason, size)
    | TendWound(healer, patient, payer, price) -> decideTendWound ctx world (healer, patient, payer, price)
    | AddCondition(who, condition, minutes) -> decideAddCondition world (who, condition, minutes)
    | RemoveCondition(who, condition) -> decideRemoveCondition world (who, condition)
    | AddExhaustion(who, levels) -> decideAddExhaustion world (who, levels)
    | SetAttitude(who, attitude) -> decideSetAttitude ctx world (who, attitude)
    | SetTag(target, tag) -> decideSetTag world (target, tag)
    | RemoveTag(target, tag) -> decideRemoveTag world (target, tag)
    | SetFact(key, value) -> decideSetFact (key, value)
    | AddLore text -> decideAddLore world text
    | StartQuest(title, goal) -> decideStartQuest world (title, goal)
    | UpdateQuest(id, note) -> decideUpdateQuest world (id, note)
    | CompleteQuest(id, outcome) -> decideQuestEnd world op (id, outcome)
    | FailQuest(id, outcome) -> decideQuestEnd world op (id, outcome)
    | AdvanceTime minutes -> decideAdvanceTime world minutes
    | SetWeather weather -> decideSetWeather weather
    | AwardXp(reason, _) -> decideAwardXp world reason
    | Equip(who, id) -> decideEquip world (who, id)
    | Unequip(who, id) -> decideUnequip world (who, id)
    | SpendResource(who, name, amount) -> decideSpendResource world (who, name, amount)
    | ChangeGold(who, gold) -> decideChangeGold world (who, gold)
    | UpdateDescription(target, text) -> decideUpdateDescription world (target, text)
    | StartFight(foes, _, _) -> decideStartFight world foes
    | PromiseReward(who, gold, item, reason) ->
        // Beside a new quest, the same sum again is for the new one (#350).
        let newJob = ctx.Denials |> Option.exists (fun denials -> denials.Ops |> List.exists _.IsStartQuest)

        decidePromiseReward world newJob (who, gold, item, reason)
    | KeepPromise _ -> Error [ "a promise is paid by the ops code fills in for it (Payments.fill)" ]
    | PayPromise(promise, receiver, gold, items) -> decidePayPromise world (promise, receiver, gold, items)
    | JoinParty(who, classKey) -> findCharacter world who |> Result.bind (Companions.join world classKey)
    | LeaveParty(who, attitude) -> findCharacter world who |> Result.bind (Companions.leave world attitude)

/// The op's own rules, and on a Resolver's page the guards against granting what the page refused (#244). `start`: the
/// world before the answer's first op.
let private decideFrom (start: World) (ctx: Context) (world: World) (op: Op) : Checked<Event list> =
    let own = decideOp ctx start world op

    let denied = ctx.Denials |> Option.bind (fun denials -> Denials.contradiction denials world op)

    match denied, own with
    | None, _ -> own
    | Some reason, Ok _ -> Error [ reason ]
    | Some reason, Error errors -> Error(errors @ [ reason ])

/// One op alone: the page begins with it.
let decide (ctx: Context) (world: World) (op: Op) : Checked<Event list> = decideFrom world ctx world op

/// A refused op that says nothing the story needs (#325), so it is dropped, not repaired: a place's new look (nearly
/// always its mood, which the beat already tells), no coin, the end of a condition on a living person who has none, harm to
/// the dead, lore already known word for word (#394), the purse whose coin has just paid a promise (#354, `Promises.paidFrom`), and a named person made twice alike in one answer (`accepted`: the ops before it). What may hold news is
/// repaired: healing (the wrong person, or a beat that raises the dead), the end of the wrong condition, a sentence for a
/// tag or a fact's key, someone from an earlier page made again, a pack's next creature (two alike are two of them).
let private changesNothing (world: World) (accepted: Op list) (op: Op) =
    let holds (test: Character -> bool) who = world.Characters.TryFind who |> Option.exists test

    match op with
    | UpdateDescription(Location _, _) -> true
    | ChangeGold(_, gold) -> gold = 0
    | RemoveCondition(who, _) -> who |> holds (fun person -> person.Life <> Dead && person.Conditions.IsEmpty)
    | AddCondition(who, _, _)
    | Fall(who, _, _)
    | Damage(who, _, _, _) -> who |> holds (fun person -> person.Life = Dead)
    | AddLore text -> world.Lore |> List.contains text
    // Tied up, they turn on nobody and walk nowhere: the page's words may stand (docs/design/bound.md).
    | SetAttitude(who, Hostile) -> who |> holds (World.isBound world)
    | MoveCharacter(who, _) -> who |> holds (World.isBound world)
    | CreateCharacter spec -> Names.isNamedPerson spec.Name && List.contains op accepted
    | TransferItem(item, _) ->
        accepted |> List.exists _.IsPayPromise
        && world.Items.TryFind item |> Option.exists _.Tags.Contains("destroyed")
    | _ -> false

/// Of the ops in `Applied.Idle`, those that are the same money twice: `TreasureCoin`'s (`changesNothing` never takes a sum
/// of coin or an item made), the heroes' new gold taken back (`TakenBack`, #538), and the purse whose coin paid (#354).
let sameMoney (idle: Op) =
    match idle with
    | ChangeGold(_, gold) -> gold <> 0
    | idle -> idle.IsCreateItem || idle.IsTransferItem

/// Ops applied in order (`applyInOrder`): the world after them, their events, the rejected ops, and each accepted op
/// with the world it was decided against, in answer order (#251: by position, so two equal ops stay two). `Lowered`: the whole answer as applied and what the page tells of it, when a finished quest's
/// reward was brought down (`PageLimit.lowered`, #312).
type Applied =
    {
        World: World
        Events: Event list
        Rejected: Rejection list
        /// Refused ops the answer is right without, each with its position in it: those that would have changed nothing
        /// (`changesNothing`, #325), the same money twice (`TreasureCoin`, #413) or taken back (`TakenBack`, #538), a thing made twice (`FoundTwice`, #411) and a paid
        /// reward's own promise (`Rewards.paidHere`, #350). Not in Rejected, so not repaired.
        Idle: (int * Rejection) list
        Accepted: (Op * World) list
        /// The ops that hand over a thing the answer only made (`FoundTwice.instead`, #424), each with the position of the CreateItem it took the
        /// place of. None of them in a `Lowered` answer.
        Taken: (int * Op) list
        Lowered: PageLimit.Lowered option
    }

/// What the whole answer showed of an op, before the rules see it.
type private Verdict =
    | Unjudged
    | Refused of reasons: string list
    /// The same money as a treasure in the answer (`TreasureCoin`), or a thing it hands over made again (`FoundTwice`):
    /// dropped, not repaired. So are a paid reward's own promise (`Rewards.paidHere`, #350) and new gold taken back (`TakenBack`, #538).
    | Repeats of reason: string

/// A new thing found where the answer has taken the party, a place it made (#519, docs/design/new-place-finds.md). That
/// place has no id the answer could write, so the thing is often put, by id, in a place from before the page (`start`):
/// it is decided as made "here". So too when the place it made was there already (`placeNamed`), by the `earlier` ops that
/// stood. Not when a `later` op moves the party again: then the id says where they went.
let private foundHere (start: World) (world: World) (earlier: Op list) (later: Op list) (op: Op) =
    let moves op =
        match op with
        | MoveParty _ -> true
        | CreateLocation place -> place.PartyEntersNow
        | _ -> false

    let isMade =
        not (start.Locations.ContainsKey world.PartyLocation)
        || world.PartyLocation <> start.PartyLocation
           && earlier |> List.tryFindBack moves |> Option.exists _.IsCreateLocation

    match op with
    | CreateItem({ Destination = Destination(PlaceIn start _) } as spec) when isMade && not (List.exists moves later) ->
        CreateItem
            { spec with
                Destination = Destination "here" }
    | _ -> op

/// One pass of `applyInOrder`: an op refused already is rejected again, unseen by the rules.
/// Also returns each accepted op with its position.
let private applyPass (ctx: Context) (world: World) (judged: (Op * Verdict) list) =
    // The page denials judge these ops together (#244): a purchase or a completed quest among them.
    let ctx =
        { ctx with
            Denials =
                ctx.Denials
                |> Option.map (Denials.withOps (judged |> List.filter (snd >> _.IsUnjudged) |> List.map fst)) }

    // An op that brings on the chapter's one foe over the encounter budget spends it (#134): later ops are Strict.
    // Each event is judged in the world the ones before it left: someone may arrive and then turn (#356).
    let spends tier (world: World) (decided: Event list) =
        List.zip decided (decided |> List.scan Evolve.evolve world |> List.take decided.Length)
        |> List.exists (fun (event, world) ->
            match event with
            | CharacterCreated character when character.Attitude = Hostile ->
                (Encounter.over tier world character).IsSome
            | AttitudeChanged(who, Hostile) ->
                world.Characters.TryFind who
                |> Option.exists (fun character ->
                    (Encounter.over tier world { character with Attitude = Hostile }).IsSome)
            | CharacterMoved(who, toward) ->
                world.Characters.TryFind who
                |> Option.exists (fun character ->
                    character.Attitude = Hostile
                    && character.Life = Alive
                    && character.Location <> toward
                    && (Encounter.over tier world { character with Location = toward }).IsSome)
            | _ -> false)

    // An op that brings the party to a new place begins a new chapter: the allowance is back (#171).
    let newPlace (visited: Set<LocationId>) (decided: Event list) =
        decided
        |> List.exists (fun event ->
            match event with
            | PartyMoved(toward, _) -> not (visited.Contains toward)
            | _ -> false)

    let start = world

    let folder (ctx: Context, world, events, (rejections, idle), accepted) (index, (op, verdict)) =
        let decided =
            match verdict with
            | Unjudged ->
                let later = judged |> List.skip (index + 1) |> List.map fst
                let earlier = accepted |> List.map (fun (_, op, _) -> op)
                decideFrom start ctx world (foundHere start world earlier later op)
            | Refused reasons -> Error reasons
            | Repeats reason -> Error [ reason ]

        match decided with
        | Ok decided ->
            let ctx =
                match ctx.Budget with
                | Budget.OneOver tier when spends tier world decided -> { ctx with Budget = Budget.Strict tier }
                | Budget.StrictUntilNewPlace(tier, visited) when newPlace visited decided ->
                    { ctx with
                        Budget = Budget.OneOver tier }
                | _ -> ctx

            // Concentration ends for anyone the op left unable to act (#24): a condition, a fall to 0 HP.
            let decided = decided @ Spellcasting.lapses (Evolve.fold world decided)
            // So does a Rage, or one whose bearer put on Heavy armour (#27).
            let decided = decided @ ClassFeatures.lapses (Evolve.fold world decided)
            // And a promise whose promiser died or whose item left them (#251), recorded once.
            let decided = decided @ Promises.lapses (Evolve.fold world decided)
            ctx, Evolve.fold world decided, events @ decided, (rejections, idle), accepted @ [ index, op, world ]
        | Error errors ->
            let refused = { Op = op; Errors = errors }

            let refusals =
                if
                    verdict.IsRepeats || changesNothing world (accepted |> List.map (fun (_, earlier, _) -> earlier)) op
                then
                    rejections, idle @ [ index, refused ]
                else
                    rejections @ [ refused ], idle

            ctx, world, events, refusals, accepted

    let _, after, events, (rejections, idle), accepted =
        // The page itself may have begun with a walk to a new place (#574).
        let ctx =
            match ctx.Budget with
            | Budget.StrictUntilNewPlace(tier, visited) when not (visited.Contains world.PartyLocation) ->
                { ctx with
                    Budget = Budget.OneOver tier }
            | _ -> ctx

        judged |> List.indexed |> List.fold folder (ctx, world, [], ([], []), [])

    { World = after
      Events = events
      Rejected = rejections
      Idle = idle
      Accepted = accepted |> List.map (fun (_, op, before) -> op, before)
      Taken = []
      Lowered = None },
    accepted

/// The ops of an answer without those it is right without (`Applied.Idle`, by position).
let private withoutIdle (applied: Applied) (ops: Op list) =
    let idle = applied.Idle |> List.map fst |> Set.ofList
    ops |> List.indexed |> List.filter (fst >> idle.Contains >> not) |> List.map snd

/// Each `CompleteQuest` that the rules refused and no earlier pass has marked, by position with the reason: a quest that did not end
/// excuses no gain (#350), so the page denials must judge the answer again without it. Coin that nobody paid is `BothSides`'s.
let private refusedExcuses (judged: (Op * Verdict) list) (applied: Applied) accepted =
    let stood = accepted |> List.map (fun (index, _, _) -> index) |> Set.ofList

    judged
    |> List.indexed
    |> List.choose (fun (index, (op, verdict)) ->
        if op.IsCompleteQuest && verdict.IsUnjudged && not (stood.Contains index) then
            applied.Rejected
            |> List.tryFind (fun refused -> refused.Op = op)
            |> Option.map (fun refused -> index, String.concat "; " refused.Errors)
        else
            None)

/// Reject what only the whole answer shows to be wrong and apply the answer again, until a pass finds nothing new: a
/// quest's end that the rules refused (`refusedExcuses`), the reward of a quest that so did not end (`Rewards.unfinished`, #503), too
/// much of a job's pay, or any once it is over (`JobAdvance`, `JobClosed`, #334), then the heroes' other new gold taken back (`TakenBack`, #538: dropped, not repaired), what cannot be had (`NothingThere`), the duplicates of a payment, then the gifts nothing stands behind (`Gifts`, #261), then a treasure paid as coin too
/// (`TreasureCoin`, #353; not after a sum was lowered, for that can make two sums alike), then a thing handed over that is made again
/// too (`FoundTwice`, #411), all on an exploration page, then a finished quest's reward promised beside its payment
/// (`Rewards.repeated`, #350: dropped, not repaired; nor this after a sum was lowered), then the gains over the page's limit (`PageLimit.over`, #271), so a
/// duplicate uses up none of it, then the payments for a thing that was refused (`Gifts.paidForNothing`, #465), and last the other side of a payment of which one side was refused (`BothSides`, #586). Then a finished quest's reward is brought down (`PageLimit.lowered`, #312), and the
/// smaller answer is judged the same way. Ends: each round rejects one more op or lowers a sum. A rejection is never
/// lifted, even if a later pass rejects the PayPromise that made the op a duplicate, or lowers a sum the rules said no to;
/// the repair is then asked for the whole answer again. `judged`: the ops, each with what was found of it so far;
/// `down`: a sum was lowered already. Returns the accepted ops too, by position.
[<TailCall>]
let rec private settled
    (ctx: Context)
    (world: World)
    (judged: (Op * Verdict) list)
    (down: bool)
    (applied: Applied, accepted: (int * Op * World) list)
    : Applied * (int * Op * World) list =
    let onPage find = ctx.Denials |> Option.map find |> Option.defaultValue []
    let refuse = List.map (fun (index, reason) -> index, Refused [ reason ])
    let repeats reason = List.map (fun index -> index, Repeats reason)
    let idle = applied.Idle |> List.map snd

    let found =
        [ fun () -> refuse (refusedExcuses judged applied accepted)
          fun () -> refuse (Rewards.unfinished accepted applied.Rejected applied.World)
          fun () -> onPage (fun denials -> refuse (JobAdvance.refused denials accepted applied.World))
          fun () -> onPage (fun denials -> refuse (JobClosed.refused denials accepted applied.World))
          fun () -> onPage (fun denials -> refuse (PaidAgain.refused denials accepted))
          fun () -> onPage (fun denials -> refuse (PotionKept.refused denials world accepted))
          fun () -> onPage (fun denials -> refuse (NothingThere.refused denials accepted applied.World))
          fun () -> onPage (fun denials -> TakenBack.payments denials accepted |> repeats TakenBack.reason)
          fun () -> onPage (fun _ -> refuse (Promises.duplicates accepted))
          fun () -> onPage (fun denials -> refuse (Gifts.unearned denials accepted (applied.Rejected |> List.map _.Op)))
          if not down then
              fun () ->
                  onPage (fun denials ->
                      // Where a job ends, code wrote the coin of its pay (`JobPaid`), and a stone found there is another thing.
                      let isJobPaid =
                          denials.Jobs
                          |> List.exists (fun job ->
                              job.Sum > 0
                              && accepted
                                 |> List.exists (fun (_, op, _) ->
                                     match op with
                                     | CompleteQuest(quest, _) -> quest = job.Quest
                                     | _ -> false))

                      if isJobPaid then
                          []
                      else
                          TreasureCoin.again (idle |> List.map _.Op) accepted applied.World
                          |> repeats "the same money as a treasure in this answer")

              fun () ->
                  onPage (fun denials ->
                      let copies =
                          idle |> List.filter (fun refused -> refused.Errors = [ FoundTwice.reason ]) |> List.map _.Op

                      FoundTwice.again denials.Said copies accepted applied.World
                      @ FoundTwice.standing denials.Said copies accepted
                      @ FoundTwice.ownAgain denials.Said accepted
                      @ (FoundTwice.letGo denials.Said accepted
                         |> List.choose (fun (index, take) -> if take.IsNone then Some index else None))
                      |> List.distinct
                      |> repeats FoundTwice.reason)

              fun () ->
                  Rewards.repeated accepted
                  |> List.map (fun (index, reason) ->
                      index, (if reason = Rewards.paidHere then Repeats reason else Refused [ reason ]))
          fun () -> refuse (PageLimit.over accepted applied.World)
          fun () ->
              onPage (fun denials -> refuse (Gifts.paidForNothing denials accepted (applied.Rejected |> List.map _.Op)))
          fun () -> onPage (fun _ -> refuse (BothSides.refused accepted (applied.Rejected |> List.map _.Op))) ]
        |> List.tryPick (fun find ->
            match find () with
            | [] -> None
            | found -> Some found)
        |> Option.defaultValue []

    match found with
    | [] ->
        let ops = List.map fst judged

        match PageLimit.lowered accepted applied.World ops with
        | None when down ->
            { applied with
                Lowered = Some(PageLimit.told world accepted applied.World (withoutIdle applied ops)) },
            accepted
        | None -> applied, accepted
        | Some fair ->
            let stood = accepted |> List.map (fun (index, _, _) -> index) |> Set.ofList
            let idle = Map.ofList applied.Idle

            let verdicts, _ =
                judged
                |> List.indexed
                |> List.mapFold
                    (fun (rejected: Rejection list) (index, (_, verdict)) ->
                        match idle.TryFind index with
                        | Some _ when verdict.IsRepeats -> verdict, rejected
                        | Some refused -> Refused refused.Errors, rejected
                        | None when stood.Contains index -> Unjudged, rejected
                        | None -> Refused rejected.Head.Errors, rejected.Tail)
                    applied.Rejected

            let judged =
                List.zip fair verdicts
                |> List.choose (fun (op, verdict) -> op |> Option.map (fun op -> op, verdict))

            settled ctx world judged true (applyPass ctx world judged)
    | found ->
        let found = Map.ofList found

        let judged =
            judged
            |> List.mapi (fun index (op, verdict) -> op, found.TryFind index |> Option.defaultValue verdict)

        settled ctx world judged down (applyPass ctx world judged)

/// Take each thing itself where the answer only made it (`FoundTwice.instead`, #424), one at a time. The answer is judged as written first, so what the
/// rules refuse to make is never taken, and again with each handing over: when that changes any refusal or dropped op, the made one stands.
let private takingThings (ctx: Context) (world: World) (judged: (Op * Verdict) list) (written: Applied, accepted) =
    match ctx.Denials with
    | Some denials when written.Lowered.IsNone ->
        let swap (ops: (Op * Verdict) list, applied: Applied) (index, take) =
            let swapped =
                ops |> List.mapi (fun at (op, verdict) -> (if at = index then take, verdict else op, verdict))

            let tried, stood = settled ctx world swapped false (applyPass ctx world swapped)

            if
                tried.Rejected = applied.Rejected
                && tried.Idle = applied.Idle
                && tried.Lowered.IsNone
                && stood |> List.exists (fun (at, _, _) -> at = index)
            then
                swapped,
                { tried with
                    Taken = applied.Taken @ [ index, take ] }
            else
                ops, applied

        let letGo =
            FoundTwice.letGo denials.Said accepted
            |> List.choose (fun (index, take) -> take |> Option.map (fun take -> index, take))

        FoundTwice.instead denials.Said denials.FailedAgainst accepted @ letGo
        |> List.fold swap (judged, written)
        |> snd
    | _ -> written

/// Apply ops in order, each against the world left by the ones before. Rejected ops change nothing. On a Resolver's
/// exploration page (denials on), an accepted op that pays a promise again beside the answer's `PayPromise`
/// (`Promises.duplicates`, #251) is rejected by position, and the answer applied again without it, until no new
/// duplicate appears: rejecting one can undo the payout that covered another (`251c-blind3-new`, reeve-split r2: Mira's
/// payout failed once her coin was rejected, and it had covered Bram's). There and on a round page, so are the gains over
/// the page's limit (#271), and there a thing only made is taken instead (`takingThings`, #424); the story's setup, the arc and table answers are neither. A
/// finished quest's payment is then kept as a promise paid (`Rewards.kept`, #350). Last, what a companion sold to the
/// party or paid it as a reward is no longer theirs to take back (`Companions.givenForGood`, #324).
let applyInOrder (ctx: Context) (world: World) (ops: Op list) : Applied =
    let judged = ops |> List.map (fun op -> op, Unjudged)
    let applied, accepted = applyPass ctx world judged

    let applied =
        if ctx.Denials.IsSome || ctx.RoundPage then
            settled ctx world judged false (applied, accepted) |> takingThings ctx world judged
        else
            applied

    let paid =
        if ctx.Denials.IsSome || ctx.RoundPage then
            let dropped =
                applied.Idle
                |> List.map snd
                |> List.filter (fun refused -> List.contains Rewards.paidHere refused.Errors)
                |> List.map _.Op

            Rewards.kept applied.Accepted dropped applied.World
        else
            []

    let after = paid @ Companions.givenForGood applied.Accepted

    { applied with
        World = Evolve.fold applied.World after
        Events = applied.Events @ after }

/// Apply ops in order, each against the world left by the ones before: the world after, the events, the rejected ops
/// (with those in `Idle`: only the Resolver's answers let them pass).
let applyOps (ctx: Context) (world: World) (ops: Op list) =
    let applied = applyInOrder ctx world ops
    applied.World, applied.Events, applied.Rejected @ List.map snd applied.Idle
