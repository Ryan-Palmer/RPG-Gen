/// Dangers that arrive, after a warning (#286, docs/design/dangers.md). A page shows the foe threatening the party,
/// the next page is the player's to answer, and only then does code start the fight, as the page after that closes.
/// One danger at a time, kept in the notebook. The model only reads the page (was that a threat? was it answered?);
/// code decides who may threaten, when they strike and when they let it go. Pure: the plot step asks and records.
module RPGGen.Core.Dangers

/// Pages after a danger ends, or after a fight's last round, on which no new one begins.
let restPages = 3

/// Pages asked to show a clock's foe before it is let go.
let maxTries = 3

/// Pages a strike may hold back before the danger is let go.
let maxWaits = 2

/// The most XP the Hostile foes at the party's place may total: half the party's Low budget (coordinator, 22 Dec).
let limit (world: World) = Encounter.budget Low world / 2

/// The classes with a caster's armour and hit points.
let private casterClasses = set [ "bard"; "cleric"; "druid"; "sorcerer"; "warlock"; "wizard" ]

/// Whether a stat block is fair to this party beyond its XP: a skeleton is left out against casters alone, who fell
/// to one in 29% of fights (spikes/dangers-286/onefoe.fsx).
let suits (world: World) (statBlock: string option) =
    let casters =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.forall (fun hero -> hero.Class |> Option.exists casterClasses.Contains)

    not (casters && statBlock = Some "skeleton")

/// The story's own people and things: the arc's and the side quests' cast.
let private cast (world: World) =
    (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)

/// Someone of the cast is never a danger: their part is written.
let private isCast (world: World) (id: CharacterId) =
    cast world |> List.exists (fun entry -> StoryArc.entityOf entry = Some(Character id))

/// The Hostile foes at the party's place, with `joining` counted there too, are few and weak enough, and none is the
/// story's own.
let private fair (world: World) (joining: Character list) =
    let foes = Encounter.foesAt world world.PartyLocation @ joining |> List.distinctBy _.Id

    foes |> List.sumBy Encounter.xp <= limit world
    && foes |> List.forall (fun foe -> suits world foe.StatBlock && not (isCast world foe.Id))

let private heroDown (world: World) =
    world.Party |> List.choose world.Characters.TryFind |> List.exists (fun hero -> hero.Life = Down)

let private isFoe (character: Character) =
    character.Kind = NonPlayer && character.Attitude = Hostile && character.Life = Alive

/// A fight was played on one of the last `restPages` pages. No danger begins that soon after one, so a danger in play
/// that sees one ends with it.
let private foughtLately (pages: Page list) = pages |> List.rev |> List.truncate restPages |> List.exists _.Round.IsSome

/// The danger's foe can still attack: standing, Hostile, with the party, not in a safe place, and a fair fight.
let private stands (world: World) (danger: Danger) =
    world.Combat.IsNone
    && not (StoryArc.isSafe world)
    && world.Characters.TryFind danger.Foe
       |> Option.exists (fun foe -> isFoe foe && foe.Location = world.PartyLocation)
    && fair world []

/// The danger in play: not over.
let current (notebook: DmNotebook) = notebook.Danger |> Option.filter (_.Stage.IsOver >> not)

/// A new danger may begin after the last of `pages` (`world`: the state after it): none in play or just over, no
/// fight now or lately, no hero down, and not in a safe place.
let mayBegin (pages: Page list) (world: World) =
    let rested =
        match world.Notebook.Danger, List.tryLast pages with
        | Some { Stage = DangerStage.Over on }, Some last -> last.Number - on > restPages
        | Some _, _ -> false
        | None, _ -> true

    rested
    && world.Combat.IsNone
    && not (StoryArc.isSafe world)
    && not (heroDown world)
    && not (foughtLately pages)

/// The foe already there that may be a danger: a Hostile one with the party, or one in the next place that the page
/// names (the page has it here, the world does not). The strongest first.
let private standing (page: Page) (world: World) =
    let nextDoor =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (fun place -> place.Exits |> List.map _.To |> Set.ofList)
        |> Option.defaultValue Set.empty

    let foes = world.Characters.Values |> Seq.filter isFoe |> Seq.toList
    let here, elsewhere = foes |> List.partition (fun foe -> foe.Location = world.PartyLocation)

    let named =
        elsewhere
        |> List.filter (fun foe -> nextDoor.Contains foe.Location && PlayersView.named foe.Name page.Narration)

    (here |> List.sortByDescending Encounter.xp) @ (named |> List.sortByDescending Encounter.xp)
    |> List.tryFind (fun foe -> fair world [ foe ])

/// What the plot step must ask about the last page.
type Question =
    /// Did the page show this foe threatening or closing in on the party? `known`: it was there before any danger,
    /// so whether it is an enemy at all is asked too.
    | Threatens of foe: Character * known: bool
    /// Did the party deal with this foe, or get away from it?
    | Answered of foe: Character

/// The notebook clocks (never the arc's fronts) whose last step came in this step: running in `before`, full now.
let filled (before: DmNotebook) (world: World) : ProgressClock list =
    let fronts =
        world.Arc |> Option.map (fun arc -> arc.Acts |> List.map _.Front.Name) |> Option.defaultValue []

    let ran = before.Clocks |> List.filter Notebook.running |> List.map _.Name

    world.Notebook.Clocks
    |> List.filter (fun clock ->
        not clock.Stopped
        && not (Notebook.running clock)
        && List.contains clock.Name ran
        && not (List.contains clock.Name fronts))

/// The foes the story has that a filled clock may bring: Hostile, standing, known to the players, and fair here.
let known (pages: Page list) (world: World) : Character list =
    let unrevealed = PlayersView.unrevealed pages "" world

    world.Characters.Values
    |> Seq.filter (fun foe -> isFoe foe && not (unrevealed.Contains(Character foe.Id)) && fair world [ foe ])
    |> Seq.toList

/// The stat blocks a new foe may have here, strongest first; none when the foes here leave no room.
let blocks (world: World) : Srd.StatBlock list =
    let spent = Encounter.foesAt world world.PartyLocation |> List.sumBy Encounter.xp

    if fair world [] then
        Encounter.fitting (limit world - spent) |> List.filter (fun block -> suits world (Some block.Key))
    else
        []

/// A new foe may have this name: it is not one of the cast's, met or not.
let mayName (world: World) (name: string) =
    cast world |> List.forall (fun entry -> Names.nameKey entry.Name <> Names.nameKey name)

/// The notebook once a filled clock's foe is on its way: the danger in place of the clock's own note, which would
/// keep it "away from the party".
let coming (clock: ProgressClock) (foe: CharacterId) (notebook: DmNotebook) : DmNotebook =
    let step = clock.Steps |> List.tryLast |> Option.defaultValue clock.Name

    { notebook with
        Pending =
            notebook.Pending
            |> List.filter (fun note -> note <> Meanwhile step && note <> Complication(Some step))
        Danger =
            Some
                { Foe = foe
                  Stage = DangerStage.Coming(step, 0) } }

/// The question about the last of `pages`, if there is one to ask. None after the opening or a round page.
let question (pages: Page list) : Question option =
    match List.tryLast pages with
    | Some page when page.Number > 0 && page.Round.IsNone ->
        let world = Evolve.ofPages pages

        match current world.Notebook with
        | Some({ Stage = DangerStage.Coming _ } as danger) ->
            world.Characters.TryFind danger.Foe |> Option.map (fun foe -> Threatens(foe, false))
        | Some danger ->
            if stands world danger && not (foughtLately pages) then
                world.Characters.TryFind danger.Foe |> Option.map Answered
            else
                None
        | None ->
            if mayBegin pages world then
                standing page world |> Option.map (fun foe -> Threatens(foe, true))
            else
                None
    | _ -> None

/// A threat, or an answer, read from the odds: the word at `threshold` in both orders.
let private threshold = 0.8

let threatened (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// The party surely did nothing that dealt with the foe. Anything less sure counts for the player: no strike.
let unanswered (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "NO" odds

/// A clock's foe that no page ever named is taken out of play when it is let go: hidden, and no enemy, so it cannot
/// join a later fight. Anyone a page has named stays as they are.
let private letGo (pages: Page list) (world: World) (foe: CharacterId) =
    if (PlayersView.unrevealed pages "" world).Contains(Character foe) then
        [ AttitudeChanged(foe, Indifferent); TagSet(Character foe, "hidden") ]
    else
        []

/// The foe brought to the party's place, if it is not there.
let private bring (world: World) (foe: CharacterId) =
    match world.Characters.TryFind foe with
    | Some character when character.Location <> world.PartyLocation -> [ CharacterMoved(foe, world.PartyLocation) ]
    | _ -> []

/// The danger after the last of `pages`, given `question` and whether its answer was a sure one (`threatened` for
/// Threatens, `unanswered` for Answered), and the events that move or hide its foe. `world` is the state after the
/// page. Nothing moves after the opening or a round page.
let after (pages: Page list) (asked: Question option) (sure: bool) : Danger option * Event list =
    let world = Evolve.ofPages pages
    let before = world.Notebook.Danger

    match List.tryLast pages with
    | Some page when page.Number > 0 && page.Round.IsNone ->
        let over (danger: Danger) =
            Some
                { danger with
                    Stage = DangerStage.Over page.Number }

        let at stage (danger: Danger) = Some { danger with Stage = stage }

        match current world.Notebook, asked with
        | None, Some(Threatens(foe, _)) when sure ->
            Some
                { Foe = foe.Id
                  Stage = DangerStage.Warned page.Number },
            bring world foe.Id
        | None, _ -> before, []
        | Some danger, _ ->
            match danger.Stage with
            | DangerStage.Coming(threat, tries) ->
                let possible =
                    world.Combat.IsNone
                    && not (StoryArc.isSafe world)
                    && not (foughtLately pages)
                    && world.Characters.TryFind danger.Foe |> Option.exists isFoe

                if possible && sure then
                    at (DangerStage.Warned page.Number) danger, bring world danger.Foe
                elif possible && tries + 1 < maxTries then
                    // Still unseen, a foe made for the clock keeps up with the party; one the story had stays put.
                    let follows =
                        if (PlayersView.unrevealed pages "" world).Contains(Character danger.Foe) then
                            bring world danger.Foe
                        else
                            []

                    at (DangerStage.Coming(threat, tries + 1)) danger, follows
                else
                    over danger, letGo pages world danger.Foe
            | DangerStage.Warned on when sure && stands world danger && not (foughtLately pages) ->
                at (DangerStage.Striking(on, 0)) danger, []
            | DangerStage.Striking(on, waits) when sure && stands world danger && waits + 1 < maxWaits ->
                at (DangerStage.Striking(on, waits + 1)) danger, []
            | DangerStage.Warned _
            | DangerStage.Striking _
            | DangerStage.Over _ -> over danger, []
    | _ -> before, []

let private won (world: World) (rolls: RollResult list) =
    rolls
    |> List.exists (fun roll ->
        match roll with
        | Checked(actor, _, _, _, success)
        | Contested(actor, _, _, _, success) -> success && List.contains actor world.Party
        | Attacked(attacker, _, _, _, _, hit, _, _) -> hit && List.contains attacker world.Party
        | _ -> false)

/// Whether the page being written ends with the danger's attack: its player did not answer the warning, and on this
/// page no hero is down and none has won a roll (that too may be an answer; the page after the question decides).
/// `world`: the state after the page's dice, before the Resolver, so the Resolver can be told.
let strikes (world: World) (rolls: RollResult list) =
    match current world.Notebook with
    | Some({ Stage = DangerStage.Striking _ } as danger) ->
        stands world danger && not (heroDown world) && not (won world rolls)
    | _ -> false

/// The fight a striking danger starts as its page closes (`Combat.ambush`), never by surprise: every Hostile foe
/// there. None when what the page did took the foe away (it left, fell or was won over; the party left).
let attack (world: World) : Op list =
    match current world.Notebook with
    | Some danger when stands world danger && not (heroDown world) ->
        let foes = Encounter.foesAt world world.PartyLocation |> List.map _.Id
        [ StartFight(foes, false, "a danger the party was warned of strikes") ]
    | _ -> []
