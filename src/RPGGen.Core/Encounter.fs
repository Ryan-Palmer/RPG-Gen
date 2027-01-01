/// The encounter budget for new Hostile creatures (#134, move 5 of the #130 audit; Ryan, 10 Dec: a soft cap).
/// SRD 5.2.1 "Combat Encounter Difficulty": an encounter's XP budget is the sum, over the party, of each character's
/// "XP Budget per Character" at their own level, for a difficulty tier (`XpAward`: Low, Moderate or High).
/// A story's difficulty picks the tier (`tierFor`, #154); `defaultTier`, High, is a story's without one. A creature the Resolver brings on
/// Hostile, or turns Hostile, must fit that budget together with the Hostile foes already at its place; one that does
/// not fit may still come if it is not Hostile. One over-budget foe a chapter is allowed, up to 1.5 times the budget
/// (`ceiling`; Ryan, 10 Dec) (`Decide.Budget`, set by the Engine from `allowanceUsed`). Code-made hostility (an
/// attacked NPC, a fight's start) is never checked: that is the party's choice. Pure: Decide, the Engine and the
/// offline measure (spikes/phase6/encounter_budget.fsx) share it.
module RPGGen.Core.Encounter

/// The tier for a story without a difficulty: High, the rule before #154.
let defaultTier = High

/// The budget's tier for a story's difficulty (#154): Gentle = Low, Normal = Moderate, Hard = High; None (a story
/// without one) = `defaultTier`. The one boss a chapter is still capped at 1.5 times this tier's budget (`ceiling`).
let tierFor (difficulty: StoryDifficulty option) =
    match difficulty with
    | Some StoryDifficulty.Gentle -> Low
    | Some StoryDifficulty.Normal -> Moderate
    | Some StoryDifficulty.Hard -> High
    | None -> defaultTier

/// The party's budget at a tier: each living hero's XP budget per character at that tier, at that PC's level.
let budget (tier: XpAward) (world: World) =
    World.heroes world
    |> List.filter (fun hero -> hero.Life <> Dead)
    |> List.sumBy (fun character -> Srd.xpAward tier character.Level)

/// How many times its block's strength a grown creature has (`Menaces.grown`), read from its sheet: its hit points and its damage dice
/// against the block's. 1 for anybody else: a companion who gained hit points has seldom a whole number of times the block's.
let size (character: Character) =
    match character.StatBlock |> Option.bind Srd.tryStatBlock with
    | Some block when character.Kind = NonPlayer && character.Joined.IsNone ->
        let blows =
            match character.Attacks, block.Attacks with
            | mine :: _, own :: _ -> mine.Damage.Count / max 1 own.Damage.Count
            | _ -> 1

        let own = max 1 (Srd.average block.Hp)

        if character.Hp.Max % own = 0 then max 1 (character.Hp.Max / own) * max 1 blows else 1
    | _ -> 1

/// A creature's XP: its stat block's, or a commoner's when it has none; a grown one's as many times as it is stronger.
let xp (character: Character) =
    size character
    * (character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner |> _.Xp)

/// The Hostile foes standing at a place: NPCs neither down nor dead.
let foesAt (world: World) (place: LocationId) =
    world.Characters.Values
    |> Seq.filter (fun character ->
        character.Kind = NonPlayer
        && character.Attitude = Hostile
        && character.Life = Alive
        && character.Location = place)
    |> Seq.toList

/// The most the chapter's one foe over the budget may take the foes at a place to: 1.5 times the budget, rounded
/// down (Ryan, 10 Dec). Above it a Hostile arrival is refused even as the chapter's first.
let ceiling (budget: int) = budget * 3 / 2

/// How a Hostile arrival breaks the budget: the party's budget, the XP of the foes already at its place, its own XP.
type Over =
    { Budget: int
      Spent: int
      Xp: int }

    /// Whether the chapter's one allowance may let it through: the foes already there fit the budget, and with it
    /// they fit the ceiling.
    member this.WithinCeiling = this.Spent <= this.Budget && this.Spent + this.Xp <= ceiling this.Budget

/// Whether `arrival`, Hostile at its location, takes the foes there over the party's budget at `tier`. `world` is the world
/// before it arrives or turns Hostile.
let over (tier: XpAward) (world: World) (arrival: Character) : Over option =
    let spent =
        foesAt world arrival.Location |> List.filter (fun foe -> foe.Id <> arrival.Id) |> List.sumBy xp

    let budget = budget tier world

    if spent + xp arrival <= budget then
        None
    else
        Some
            { Budget = budget
              Spent = spent
              Xp = xp arrival }

/// The stat blocks on offer that fit in `left` XP, strongest first.
let fitting (left: int) = Srd.offeredBlocks |> List.filter (fun block -> block.Xp <= left) |> List.sortByDescending _.Xp

/// The XP left for Hostile foes at the arrival's place: up to the ceiling while the chapter's one foe over the budget
/// may still come (`oneOver`) and the foes there fit the budget; otherwise up to the budget. Never below 0.
let left (oneOver: bool) (over: Over) =
    if oneOver && over.Spent <= over.Budget then
        ceiling over.Budget - over.Spent
    else
        max 0 (over.Budget - over.Spent)

/// A Hostile arrival the budget refused: a creature asked for Hostile with its stat block, one asked to turn
/// Hostile, with the attitude it has now, or a Hostile one asked to move to a place (#171), with the place's name.
type Refused =
    | Created of name: string * statBlock: string
    | Turned of name: string * attitude: Attitude
    | Moved of name: string * place: string

/// The stat blocks a refusal offers instead (#169): those that fit in `left` XP, kin of the refused block first (a
/// bandit for a bandit captain: a shared word in the key), then the strongest; at most four.
let alternatives (refused: string) (left: int) =
    let words (key: string) = key.Split '-' |> Set.ofArray

    let kin, others =
        fitting left
        |> List.filter (fun block -> block.Key <> refused)
        |> List.partition (fun block -> not (Set.intersect (words block.Key) (words refused)).IsEmpty)

    kin @ others |> List.truncate 4

/// Those who stand in for a foe too strong for the party (docs/design/real-monsters.md), strongest first: a person for a
/// person, a beast for anything else. No undead: it could be turned, and the story's thing may be none.
let private people, private beasts = [ "scout"; "bandit" ], [ "brown-bear"; "wolf"; "giant-rat" ]

/// The strongest stat block that a foe may have instead of its own, when the party could not meet its own even alone
/// (`oneOver`, `over`: how the budget turned it away). `isIt`: the storyteller calls it "it", or says nothing; an ogre who
/// is a he, a she or a they is a person as often as not. None: its own is not too strong, only one too many here, or
/// nothing weaker fits.
let standIn (oneOver: bool) (over: Over) (isIt: bool) (refused: string) : string option =
    let own = Srd.tryStatBlock refused |> Option.defaultValue Srd.commoner
    let isPerson = own.Talks && not (isIt && own.Key = "ogre")

    let tooStrong = over.Xp > left oneOver { over with Spent = 0 }
    let left = left oneOver over

    (if not tooStrong then []
     elif isPerson then people
     else beasts)
    |> List.choose Srd.tryStatBlock
    |> List.tryFind (fun block -> block.Xp < own.Xp && block.Xp <= left)
    |> Option.map _.Key

/// How every refusal by the budget begins (`refusal`): Eval's rejection kinds and `calmed` read it on a saved page.
let private refusedFor = "over the encounter budget"

/// What the Resolver is told when the budget refuses a Hostile arrival (#169): built from the numbers. Line 1 is fixed
/// (Eval's rejection kinds read it); line 2 names the XP left and each way out as an edit to the op (a stat block that
/// fits, the same creature not Hostile, or leaving them out of the page and its beat), and says the same op is refused
/// again; line 3 names the limit at the place.
let refusal (oneOver: bool) (refused: Refused) (over: Over) =
    let left = left oneOver over
    let leftHere = $"{left} XP are left for Hostile foes here, so the same op is refused again"

    let advice =
        match refused with
        | Created(name, statBlock) ->
            let cannot = $"{name} cannot come Hostile as {statBlock} ({over.Xp} XP): {leftHere}"
            let indifferent = $"keep StatBlock {statBlock} and set Attitude to Indifferent"
            let leaveOut = $"leave {name} out, and then the beat must not show them"

            match alternatives statBlock left with
            | [] -> $"{cannot}. Fix it one of two ways: (1) {indifferent}; or (2) {leaveOut}"
            | blocks ->
                let named = blocks |> List.map (fun block -> $"{block.Key} ({block.Xp} XP)") |> String.concat ", "

                $"{cannot}. Fix it one of three ways: (1) {indifferent}; or (2) keep Attitude Hostile and set StatBlock to one that fits in {left} XP: {named}; or (3) {leaveOut}"
        | Turned(name, attitude) ->
            $"{name} cannot turn Hostile ({over.Xp} XP): {leftHere}. Leave {name} {attitude}: a fight with them is the party's choice"
        | Moved(name, place) ->
            $"{name} cannot come Hostile to {place} ({over.Xp} XP): {leftHere}. Leave {name} where they are"

    let name =
        match refused with
        | Created(name, _)
        | Turned(name, _)
        | Moved(name, _) -> name

    let limit =
        if not oneOver then
            $"this chapter has already had its one foe over the budget, so the foes here may total {over.Budget} XP at most"
        elif over.Spent > over.Budget then
            $"the foes here are already over the budget of {over.Budget} XP, so no Hostile foe may join them"
        else
            $"the chapter's one foe over the budget may take the foes here to {ceiling over.Budget} XP at most, and with {name} they would total {over.Spent + over.Xp} XP"

    [ $"{refusedFor}: the party's Hostile foes in one place may total {over.Budget} XP, {over.Spent} XP are there already, and this one is {over.Xp} XP"
      advice
      limit ]

/// The Hostile arrivals on a page that broke the budget, in order, each with how: characters created Hostile, those the page's
/// accepted `SetAttitude ... Hostile` ops turned, and Hostile ones its accepted `MoveCharacter` ops brought to a place
/// (#171) (not code's own: an attack, a fight's start, a combatant's move). The arc's own person whom an accepted
/// `CreateCharacter` brought instead of making them again (#356) counts as moved and turned. `before` is the world before
/// the page.
let overBudgetArrivals (tier: XpAward) (before: World) (page: Page) =
    let rejected = page.Rejected |> List.map _.Op

    let accepted = page.Requested |> List.filter (fun op -> not (List.contains op rejected))

    let turned =
        accepted
        |> List.choose (fun op ->
            match op with
            | SetAttitude(who, Hostile) -> Some who
            | _ -> None)
        |> Set.ofList

    let moved =
        accepted
        |> List.choose (fun op ->
            match op with
            | MoveCharacter(who, _) -> Some who
            | _ -> None)
        |> Set.ofList

    let again =
        accepted
        |> List.choose (fun op ->
            match op with
            | CreateCharacter spec -> Some(Names.nameKey spec.Name)
            | _ -> None)
        |> Set.ofList

    let asked (listed: Set<CharacterId>) (world: World) who =
        listed.Contains who
        || world.Characters.TryFind who
           |> Option.exists (fun character -> again.Contains(Names.nameKey character.Name))

    Evolve.pageEvents page
    |> List.fold
        (fun (world, found) event ->
            let arrival =
                match event with
                | CharacterCreated character when character.Kind = NonPlayer && character.Attitude = Hostile ->
                    Some character
                | AttitudeChanged(who, Hostile) when asked turned world who ->
                    world.Characters.TryFind who |> Option.map (fun character -> { character with Attitude = Hostile })
                | CharacterMoved(who, toward) when asked moved world who ->
                    world.Characters.TryFind who
                    |> Option.filter (fun character ->
                        character.Kind = NonPlayer
                        && character.Attitude = Hostile
                        && character.Life = Alive
                        && character.Location <> toward)
                    |> Option.map (fun character -> { character with Location = toward })
                | _ -> None

            let found =
                arrival
                |> Option.bind (fun character ->
                    over tier world character |> Option.map (fun broke -> character, broke))
                |> Option.fold (fun found arrival -> arrival :: found) found

            Evolve.evolve world event, found)
        (before, [])
    |> snd
    |> List.rev

/// Whether the current chapter (the latest begun among `pages`, the story so far) has already had a Hostile arrival
/// over the budget: its one allowance is used. The opening page is not counted: its foes are the scenario's own.
let allowanceUsed (tier: XpAward) (pages: Page list) =
    match Chapters.ofPages pages |> List.tryLast with
    | None -> false
    | Some chapter ->
        let befores =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.take pages.Length

        List.zip pages befores
        |> List.exists (fun (page, before) ->
            page.Number > 0 && page.Number >= chapter.First && not (overBudgetArrivals tier before page).IsEmpty)

/// The creatures of a page that its first answer made Hostile and the budget refused, and that its repair then made
/// Indifferent under the same name.
let private calmedOn (page: Page) =
    let refused =
        page.FirstRejected
        |> Option.defaultValue []
        |> List.choose (fun rejection ->
            match rejection.Op with
            | CreateCharacter spec when
                spec.Attitude = Hostile && rejection.Errors |> List.exists _.StartsWith(refusedFor)
                ->
                Some(Names.nameKey spec.Name)
            | _ -> None)
        |> Set.ofList

    page.Events
    |> List.choose (function
        | CharacterCreated made when made.Attitude = Indifferent && refused.Contains(Names.nameKey made.Name) ->
            Some made.Id
        | _ -> None)

/// The creatures that only the budget made Indifferent (#529, docs/design/striker-529.md), and whose attitude nothing has
/// changed since: the storyteller meant an enemy, and the page often tells one.
let calmed (pages: Page list) =
    pages
    |> List.fold
        (fun (found: Set<CharacterId>) page ->
            let changed =
                Evolve.pageEvents page
                |> List.choose (function
                    | AttitudeChanged(who, _) -> Some who
                    | CompanionJoined who -> Some who.Id
                    | _ -> None)

            Set.difference (Set.union found (calmedOn page |> Set.ofList)) (Set.ofList changed))
        Set.empty
