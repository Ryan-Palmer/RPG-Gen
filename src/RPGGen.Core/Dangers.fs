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

/// A foe a danger may be about: no one hidden, whom the players could not answer.
let private mayThreaten (character: Character) = isFoe character && not (character.Tags.Contains "hidden")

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

/// The foe on its way may still come: one to be made, or the story's own, standing and Hostile.
let private mayCome (world: World) (danger: Danger) (make: Newcomer option) =
    world.Combat.IsNone
    && not (StoryArc.isSafe world)
    && (match world.Characters.TryFind danger.Foe with
        | Some foe -> isFoe foe
        | None -> make.IsSome)

/// The danger in play that can still go on in `world`, with the last of `pages` stored: a fight lately ends it, and so
/// does its foe being gone. The plot step does not run its rule on round pages, so its stage alone does not tell.
let live (pages: Page list) (world: World) =
    current world.Notebook
    |> Option.filter (fun danger ->
        not (foughtLately pages)
        && match danger.Stage with
           | DangerStage.Coming(_, _, make) -> mayCome world danger make
           | _ -> stands world danger)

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

/// The places an exit away from the party's.
let private nextDoor (world: World) =
    world.Locations.TryFind world.PartyLocation
    |> Option.map (fun place -> place.Exits |> List.map _.To |> Set.ofList)
    |> Option.defaultValue Set.empty

/// The foe already there that may be a danger: a Hostile one with the party, or one in the next place that the page
/// names (the page has it here, the world does not). The strongest first.
let private standing (page: Page) (world: World) =
    let nextDoor = nextDoor world
    let foes = world.Characters.Values |> Seq.filter mayThreaten |> Seq.toList
    let here, elsewhere = foes |> List.partition (fun foe -> foe.Location = world.PartyLocation)

    let named =
        elsewhere
        |> List.filter (fun foe -> nextDoor.Contains foe.Location && PlayersView.named foe.Name page.Narration)

    (here |> List.sortByDescending Encounter.xp) @ (named |> List.sortByDescending Encounter.xp)
    |> List.tryFind (fun foe -> fair world [ foe ])

/// A danger's foe as the questions name it. It may not be in the world yet.
type Foe =
    { Id: CharacterId
      Name: string
      Concept: string }

let private asFoe (character: Character) =
    { Id = character.Id
      Name = character.Name
      Concept = character.Concept }

/// What the plot step must ask about the last page.
type Question =
    /// Did the page show this foe threatening or closing in on the party? `known`: it was there before any danger,
    /// so whether it is an enemy at all is asked too.
    | Threatens of foe: Foe * known: bool
    /// Did the party deal with this foe, or get away from it?
    | Answered of foe: Foe

/// The kinds of new foe a clock may name for this party (#315): one alone is a fair danger to it.
let kinds (world: World) : string list =
    Encounter.fitting (limit world)
    |> List.filter (fun block -> suits world (Some block.Key))
    |> List.map _.Key

/// Someone free to come at the party: not held, and able to act.
let private isFree (character: Character) =
    Sheet.canAct character
    && not (character.Conditions.ContainsKey Restrained || character.Conditions.ContainsKey Grappled)

/// Where the party was when the clock was written: a new foe comes from there.
let private written (pages: Page list) (clock: ProgressClock) =
    Pacing.worldsOf pages
    |> List.tryFind (fun world -> world.Notebook.Clocks |> List.exists (fun held -> held.Name = clock.Name))
    |> Option.map _.PartyLocation

/// Who comes at the party with a clock's last step (#315): a foe the story has, or the one to make. All of it is judged
/// by the world as it is now, not as it was when the clock was written. The story's own foe must be Hostile, standing,
/// free and known to the players; a new one may not have the name of one of the cast, met or not. Either must be fair
/// beside the foes already here, and come from this place or the next: one that the party left further behind stays there.
let private arrival
    (pages: Page list)
    (world: World)
    (clock: ProgressClock)
    : (string * Choice<CharacterId, Newcomer>) option =
    let step = clock.Steps |> List.tryLast |> Option.defaultValue clock.Name
    let isNear place = place = world.PartyLocation || (nextDoor world).Contains place

    match clock.Comes with
    | Some(Arrival.Someone who) ->
        world.Characters.TryFind who
        |> Option.filter (fun foe ->
            mayThreaten foe
            && isFree foe
            && isNear foe.Location
            && not ((PlayersView.unrevealed pages "" world).Contains(Character who))
            && fair world [ foe ])
        |> Option.map (fun _ -> step, Choice1Of2 who)
    | Some(Arrival.NewFoe foe) ->
        let (FoeKind kind) = foe.Kind
        let spent = Encounter.foesAt world world.PartyLocation |> List.sumBy Encounter.xp

        let fits =
            Srd.tryStatBlock kind
            |> Option.exists (fun block -> spent + block.Xp <= limit world && suits world (Some kind))

        let castName =
            cast world |> List.exists (fun entry -> Names.nameKey entry.Name = Names.nameKey foe.Name)

        let near = written pages clock |> Option.exists isNear

        if fits && near && fair world [] && not castName then Some(step, Choice2Of2 foe) else None
    | Some(Arrival.Nobody _)
    | None -> None

/// The first foe that a clock whose last step came in this step (running in `before`, full now) brings.
let arriving (before: DmNotebook) (pages: Page list) (world: World) =
    let ran = before.Clocks |> List.filter Notebook.running |> List.map _.Name

    if mayBegin pages world then
        world.Notebook.Clocks
        |> List.filter (fun clock -> not clock.Stopped && not (Notebook.running clock) && List.contains clock.Name ran)
        |> List.tryPick (arrival pages world)
    else
        None

/// The danger's foe: from the world, or as it will be made.
let foeOf (world: World) (danger: Danger) : Foe option =
    match world.Characters.TryFind danger.Foe, danger.Stage with
    | Some character, _ -> Some(asFoe character)
    | None, DangerStage.Coming(_, _, Some make) ->
        Some
            { Id = danger.Foe
              Name = make.Name
              Concept = make.Name }
    | None, _ -> None

/// The notebook once a filled clock's foe is on its way with the clock's last step: the danger in place of the
/// clock's own note, which would keep it "away from the party".
let coming (step: string) (foe: CharacterId) (make: Newcomer option) (notebook: DmNotebook) : DmNotebook =
    { notebook with
        Pending =
            notebook.Pending
            |> List.filter (fun note -> note <> Meanwhile step && note <> Complication(Some step))
        Danger =
            Some
                { Foe = foe
                  Stage = DangerStage.Coming(step, 0, make) } }

/// The question about the last of `pages`, if there is one to ask. None after the opening or a round page.
let question (pages: Page list) : Question option =
    match List.tryLast pages with
    | Some page when page.Number > 0 && page.Round.IsNone ->
        let world = Evolve.ofPages pages

        match current world.Notebook with
        | Some _ ->
            live pages world
            |> Option.bind (fun danger ->
                foeOf world danger
                |> Option.map (fun foe -> if danger.Stage.IsComing then Threatens(foe, false) else Answered foe))
        | None ->
            if mayBegin pages world then
                standing page world |> Option.map (fun foe -> Threatens(asFoe foe, true))
            else
                None
    | _ -> None

/// A threat, or an answer, read from the odds: the word at `threshold` in both orders.
let private threshold = 0.8

let threatened (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

/// The party surely did nothing that dealt with the foe. Anything less sure counts for the player: no strike.
let unanswered (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "NO" odds

/// The foe brought to the party's place, if it is not there.
let private bring (world: World) (foe: CharacterId) =
    match world.Characters.TryFind foe with
    | Some character when character.Location <> world.PartyLocation -> [ CharacterMoved(foe, world.PartyLocation) ]
    | _ -> []

/// The danger after the last of `pages`, given `question` and whether its answer was a sure one (`threatened` for
/// Threatens, `unanswered` for Answered), and the events that bring its foe here. `world` is the state after the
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
            match (live pages world).IsSome, danger.Stage with
            | true, DangerStage.Coming _ when sure -> at (DangerStage.Warned page.Number) danger, bring world danger.Foe
            | true, DangerStage.Coming(threat, tries, make) when tries + 1 < maxTries ->
                at (DangerStage.Coming(threat, tries + 1, make)) danger, []
            | true, DangerStage.Warned on when sure -> at (DangerStage.Striking(on, 0)) danger, []
            | true, DangerStage.Striking(on, waits) when sure && waits + 1 < maxWaits ->
                at (DangerStage.Striking(on, waits + 1)) danger, []
            | _ -> over danger, []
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
/// page no hero is down and none has won a roll (that too may be an answer; the page after the question decides). The
/// last of `pages` must be the one whose answer was judged: if a plot step was lost, nothing strikes. `world`: the
/// state after the page's dice, before the Resolver, so the Resolver can be told.
let strikes (pages: Page list) (world: World) (rolls: RollResult list) =
    match live pages world |> Option.map _.Stage, List.tryLast pages with
    | Some(DangerStage.Striking(on, waits)), Some last ->
        last.Number = on + 1 + waits && not (heroDown world) && not (won world rolls)
    | _ -> false

/// The fight a striking danger starts as its page closes (`Combat.ambush`), never by surprise: every Hostile foe
/// there. None when what the page did took the foe away (it left, fell or was won over; the party left).
let attack (world: World) : Op list =
    match current world.Notebook with
    | Some danger when stands world danger && not (heroDown world) ->
        let foes = Encounter.foesAt world world.PartyLocation |> List.map _.Id
        [ StartFight(foes, false, "a danger the party was warned of strikes") ]
    | _ -> []
