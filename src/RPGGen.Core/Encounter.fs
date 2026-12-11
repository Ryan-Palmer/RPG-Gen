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

/// The party's budget at a tier: each living PC's XP budget per character at that tier, at that PC's level.
let budget (tier: XpAward) (world: World) =
    world.Characters.Values
    |> Seq.filter (fun character -> character.Kind = PlayerCharacter && character.Life <> Dead)
    |> Seq.sumBy (fun character -> Srd.xpAward tier character.Level)

/// A creature's XP: its stat block's, or a commoner's when it has none.
let xp (character: Character) =
    character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner |> _.Xp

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

/// The stat blocks that fit in `left` XP, strongest first.
let fitting (left: int) = Srd.statBlocks |> List.filter (fun block -> block.Xp <= left) |> List.sortByDescending _.Xp

/// The Hostile arrivals on a page that broke the budget, in order, each with how: characters created Hostile, and those the page's
/// accepted `SetAttitude ... Hostile` ops turned (not code's own: an attack, a fight's start). `before` is the world
/// before the page.
let overBudgetArrivals (tier: XpAward) (before: World) (page: Page) =
    let rejected = page.Rejected |> List.map _.Op

    let turned =
        page.Requested
        |> List.filter (fun op -> not (List.contains op rejected))
        |> List.choose (fun op ->
            match op with
            | SetAttitude(who, Hostile) -> Some who
            | _ -> None)
        |> Set.ofList

    Evolve.pageEvents page
    |> List.fold
        (fun (world, found) event ->
            let arrival =
                match event with
                | CharacterCreated character when character.Kind = NonPlayer && character.Attitude = Hostile ->
                    Some character
                | AttitudeChanged(who, Hostile) when turned.Contains who ->
                    world.Characters.TryFind who |> Option.map (fun character -> { character with Attitude = Hostile })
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
