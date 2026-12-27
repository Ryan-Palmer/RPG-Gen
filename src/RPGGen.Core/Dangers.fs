/// Dangers that arrive, after a warning (#286, docs/design/dangers.md). A page shows the foe threatening the party,
/// the next page is the player's to answer, and only then does code start the fight, as the page after that closes.
/// One danger at a time, kept in the notebook. The model only reads the page (was that a threat? was it answered?);
/// code decides who may threaten, when they strike and when they let it go. Pure: the plot step asks and records.
module RPGGen.Core.Dangers

/// Pages after a danger ends, or after a fight's last round, on which no new one begins.
let restPages = 3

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
        World.heroes world |> List.forall (fun hero -> hero.Class |> Option.exists casterClasses.Contains)

    not (casters && statBlock = Some "skeleton")

/// The story's own people (the arc's and the side quests' cast): never a danger, their part is written.
let isCast (world: World) (id: CharacterId) =
    (world.Arc |> Option.map _.Cast |> Option.defaultValue []) @ (world.Sides |> List.collect _.Cast)
    |> List.exists (fun entry -> StoryArc.entityOf entry = Some(Character id))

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

/// Words in a tag that say its bearer cannot attack. Tags are the Resolver's own words ("trapped-in-rubble"), so this is
/// only a net behind the conditions, and a word it wrongly catches costs no more than a strike.
let private helpless =
    set
        [ "hidden"
          "captured"
          "captive"
          "prisoner"
          "bound"
          "tied"
          "trapped"
          "asleep"
          "sleeping"
          "unconscious"
          "dead"
          "fled" ]

/// A foe a danger may be about, and that may join its fight: able to attack, and not hidden, since the players could
/// not answer that one.
let mayThreaten (character: Character) =
    isFoe character
    && Sheet.canAct character
    && not (character.Conditions.ContainsKey Restrained || character.Conditions.ContainsKey Charmed)
    && character.Tags |> Seq.collect (_.Split('-', ' ')) |> Seq.forall (helpless.Contains >> not)

/// A fight was played on one of the last `restPages` pages. No danger begins that soon after one, so a danger in play
/// that sees one ends with it.
let private foughtLately (pages: Page list) = pages |> List.rev |> List.truncate restPages |> List.exists _.Round.IsSome

/// The danger's foe can still attack: able, Hostile, with the party, not in a safe place, a fair fight, and not on the
/// page that closes the book.
let private stands (world: World) (danger: Danger) =
    world.Combat.IsNone
    && not (StoryArc.isSafe world)
    && not (StoryArc.closing world)
    && world.Characters.TryFind danger.Foe
       |> Option.exists (fun foe -> mayThreaten foe && foe.Location = world.PartyLocation)
    && fair world []

/// The danger in play: not over.
let current (notebook: DmNotebook) = notebook.Danger |> Option.filter (_.Stage.IsOver >> not)

/// The danger in play that can still go on in `world`, with the last of `pages` stored: a fight lately ends it, and so
/// does its foe being gone. The plot step does not run its rule on round pages, so its stage alone does not tell.
let live (pages: Page list) (world: World) =
    current world.Notebook
    |> Option.filter (fun danger -> not (foughtLately pages) && stands world danger)

/// A new danger may begin after the last of `pages` (`world`: the state after it): none in play or just over, no
/// fight now or lately, no hero down, not in a safe place, and the book not about to close.
let mayBegin (pages: Page list) (world: World) =
    let rested =
        match world.Notebook.Danger, List.tryLast pages with
        | Some { Stage = DangerStage.Over on }, Some last -> last.Number - on > restPages
        | Some _, _ -> false
        | None, _ -> true

    rested
    && world.Combat.IsNone
    && not (StoryArc.isSafe world)
    && not (StoryArc.closing world)
    && not (heroDown world)
    && not (foughtLately pages)

/// The foe already there that may be a danger: a Hostile one with the party, or one in the next place that the page
/// names (the page has it here, the world does not). The strongest first.
let private standing (page: Page) (world: World) =
    let nextDoor =
        world.Locations.TryFind world.PartyLocation
        |> Option.map (fun place -> place.Exits |> List.map _.To |> Set.ofList)
        |> Option.defaultValue Set.empty

    let foes = world.Characters.Values |> Seq.filter mayThreaten |> Seq.toList
    let here, elsewhere = foes |> List.partition (fun foe -> foe.Location = world.PartyLocation)

    let named =
        elsewhere
        |> List.filter (fun foe -> nextDoor.Contains foe.Location && PlayersView.named foe.Name page.Narration)

    (here |> List.sortByDescending Encounter.xp) @ (named |> List.sortByDescending Encounter.xp)
    |> List.tryFind (fun foe -> fair world [ foe ])

// ---------- Doing what the foe asked (#492, #509's cure A) ----------

/// The answer question's words: the player's line does what was asked or answers it plainly (A), does or tells only a part
/// (B), pretends or lies (C), or is something else (D).
let obeyWords = [ "A"; "B"; "C"; "D" ]

/// The share of A, in every order, that makes the line an answer. In doubt every act keeps its roll. Set on the tuning lines,
/// where the surest lie, a false name, had 0.68 in both orders.
let obeyThreshold = 0.7

let obeys (odds: Map<string, float> option list) = Odds.allAtLeast obeyThreshold obeyWords "A" odds

/// The reason on an act that does what the foe asked, or answers it plainly.
[<Literal>]
let ObeyedReason = "does what was asked, or answers it plainly"

let private isSly =
    function
    | SkillCheck(Stealth | Deception | SleightOfHand) -> true
    | _ -> false

/// The party strikes, or tries a trick, on this page: then no act of it is an answer, whoever else obeys.
let hostileOrSly (actions: PlannedAction list) =
    actions
    |> List.exists (fun action ->
        match action.Kind with
        | Attack _ -> true
        | Check(_, check, _, _, _)
        | Contest(check, _, _) -> isSly check
        | kind -> (ActionKinds.harmfulCast kind).IsSome)

/// Whether this hero's act may be an answer to the foe: a roll, or an act that needs none.
let mayObey (world: World) (foe: CharacterId) (action: PlannedAction) =
    List.contains action.Actor world.Party
    && (match action.Kind with
        | Check _ -> true
        | Contest(_, opponent, _) -> opponent = foe
        | NoRoll reason -> reason <> AttackChoice.NoBlowReason
        | _ -> false)

/// An act that answers the foe needs no roll. The intent says so: the Interpreter's often says "tries to persuade".
let settleObeyed (action: PlannedAction) =
    { action with
        Intent = $"{action.Intent.TrimEnd().TrimEnd('.')} ({ObeyedReason})"
        Kind = NoRoll ObeyedReason }

/// The party did what the foe asked on a page with these acts. That ends the danger: the foe has its answer.
let obeyed (actions: PlannedAction list) = actions |> List.exists (fun action -> action.Kind = NoRoll ObeyedReason)

/// What the plot step must ask about the last page.
type Question =
    /// Did the page show this foe, an enemy, threatening or closing in on the party?
    | Threatens of Character
    /// Did the party deal with this foe, or get away from it?
    | Answered of Character

/// The question about the last of `pages`, if there is one to ask. None after the opening or a round page, and none on a
/// page that did what the foe asked: `after` then ends the danger.
let question (pages: Page list) : Question option =
    match List.tryLast pages with
    | Some page when page.Number > 0 && page.Round.IsNone && not (obeyed page.Actions) ->
        let world = Evolve.ofPages pages

        match current world.Notebook with
        | Some _ ->
            live pages world
            |> Option.bind (fun danger -> world.Characters.TryFind danger.Foe)
            |> Option.map Answered
        | None -> if mayBegin pages world then standing page world |> Option.map Threatens else None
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

/// A member's won roll on the page that by its own kind or target answers the foe: a check, contest or attack against
/// it, a Stealth check (hiding), or a check against a way out of here (fleeing, or barring the door). Any other won
/// roll, such as a search, is no answer.
let private wonAnswer (world: World) (foe: CharacterId) (page: Page) =
    let isExit id =
        Obstacles.here world |> List.exists (fun candidate -> candidate.Id = id && candidate.Obstacle.IsWay)

    let answers actor check =
        page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | Check(_, asked, _, _, against) when action.Actor = actor && asked = check ->
                check = SkillCheck Stealth
                || against |> Option.exists (fun id -> id = ObstacleId(Id.character foe) || isExit id)
            // Hiding from somebody who is not here is rolled as a check (#456).
            | Contest(SkillCheck Stealth, _, _) -> action.Actor = actor && check = SkillCheck Stealth
            | _ -> false)

    page.Rolls
    |> List.exists (function
        | Checked(actor, check, _, _, true) -> List.contains actor world.Party && answers actor check
        | Contested(actor, _, opponent, _, true) -> List.contains actor world.Party && opponent = foe
        | Attacked(attacker, target, _, _, _, true, _, _) -> List.contains attacker world.Party && target = foe
        | _ -> false)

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
        | None, Some(Threatens foe) when sure ->
            Some
                { Foe = foe.Id
                  Stage = DangerStage.Warned page.Number },
            bring world foe.Id
        | None, _ -> before, []
        | Some danger, _ ->
            // A long rest that ended on the page lets it go: the foe left them a whole night.
            // So does an answer that did what it asked (#492).
            let holds =
                (live pages world).IsSome
                && not (page.Events |> List.exists _.IsLongRestEnded)
                && not (obeyed page.Actions)

            match holds, danger.Stage with
            | true, DangerStage.Warned on when sure && not (wonAnswer world danger.Foe page) ->
                at (DangerStage.Striking(on, 0)) danger, []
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
/// page no hero is down, none has won a roll (that too may be an answer; the page after the question decides) and no
/// long rest ended, and none of its `actions` did what the foe asked. The last of `pages` must be the one whose answer was judged: if a plot step was lost, nothing
/// strikes. `world`: the state after the page's dice, before the Resolver, so the Resolver can be told.
let strikes (pages: Page list) (world: World) (actions: PlannedAction list) (rolls: RollResult list) =
    match live pages world |> Option.map _.Stage, List.tryLast pages with
    | Some(DangerStage.Striking(on, waits)), Some last ->
        last.Number = on + 1 + waits
        && not (heroDown world)
        && not (won world rolls)
        && not (obeyed actions)
        && (let before = Evolve.ofPages pages
            world.LastLongRest = before.LastLongRest && World.nightLeft world = World.nightLeft before)
    | _ -> false

/// What the page did to the foe, or gave it, that may be the party's answer though no dice were rolled: a condition or
/// a tag on it, an item it now holds, coin it got or a member paid (not to another member, #324). A tag on the place is not one: saved strike pages
/// had only scenery there ("slippery"; spikes/dangers-286/held.fsx).
let private mayAnswer (world: World) (foe: CharacterId) (events: Event list) (event: Event) =
    let inParty who = List.contains who world.Party

    let gotByMember paid =
        events
        |> List.exists (function
            | GoldChanged(who, gold) -> inParty who && gold >= paid
            | _ -> false)

    match event with
    | ConditionAdded(who, _, _)
    | TagSet(Character who, _)
    | ItemTransferred(_, HeldBy who) -> who = foe
    | GoldChanged(who, gold) -> (who = foe && gold > 0) || (gold < 0 && inParty who && not (gotByMember -gold))
    | _ -> false

/// The fight a striking danger starts as its page closes (`Combat.ambush`), never by surprise: every foe there that can
/// attack. `events`: the page's, dice and ops. None when they took the foe away (it left, fell or was won over; the
/// party left) or may have answered it: the strike then waits, and the page is judged like any other.
let attack (world: World) (events: Event list) : Op list =
    match current world.Notebook with
    | Some danger when
        stands world danger
        && not (heroDown world)
        && not (events |> List.exists (mayAnswer world danger.Foe events))
        ->
        let foes = Encounter.foesAt world world.PartyLocation |> List.filter mayThreaten |> List.map _.Id

        [ StartFight(foes, false, "a danger the party was warned of strikes") ]
    | _ -> []
