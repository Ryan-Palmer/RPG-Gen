/// The DM screen (#212, docs/design/dm-screen.md): what the engine did on each page, for curiosity and for diagnosis.
/// The events in plain words, the dice, the ops and what the rules did with them, and each stage's call with its time,
/// its odds and its trace. Read-only: nothing here changes a story. The page's own fields come from the log; the calls
/// come from the spans of the run that wrote the page, recorded in calls.jsonl by `listen` and sent live while a turn
/// streams. The DM's notebook and the story arc (#225) are spoilers: each is served only when asked for.
module RPGGen.Server.DmScreen

open System
open System.Text
open System.Collections.Concurrent
open System.Diagnostics
open System.Threading.Channels
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// The Aspire Dashboard's address (CLAUDE.md, "Machine and services").
let dashboard = "http://127.0.0.1:18888"

/// The dashboard's page for one span of a trace (its own route, `DashboardUrls.TraceDetailUrl`).
let traceLink (trace: string) (span: string) =
    $"{dashboard}/traces/detail/{Uri.EscapeDataString trace}?spanId={Uri.EscapeDataString span}"

/// The plot step's and the arc's calls (#30, #211) by name: their questions name the DM's secrets, so they are spoilers
/// like the notebook. Since #238 the rule is the span's place (`Store.CallLine.Spoiler`: under the plot step or the arc
/// writer, so a new question there is blanked by default); the names cover lines recorded before it.
let spoilerStages =
    set [ "plot"; "scenecheck"; "cluecheck"; "hindercheck"; "arc"; "arccheck"; "beatcheck"; "safecheck" ]

/// The companion questions (#224): that one was asked at all says the arc lets a person on the page join (and one never
/// asked about may own a front), so without spoilers the call and the page's timings of it are left out whole.
/// So too the question asked only when an event waits where the party stands (#469).
let private hiddenStage (name: string) =
    name.StartsWith "companion"
    || name = "awaycheck"
    || name = "deedcheck"
    || name = "deedends"
    || name = "opencheck"
    || name = "wherecheck"
    || name = "eventcheck"
    || name = "withincheck"

let private shows (spoilers: bool) (line: Store.CallLine) = spoilers || not (hiddenStage line.Stage)

/// The root span of a page's run, and its tags.
let rootName = "page"
let private storyTag = "rpggen.screen.story"
let private pageTag = "rpggen.screen.page"

// ---------- Plain words ----------

/// A value as its JSON, unquoted: a fieldless case is its name ("Prone"), one with fields its object.
let private plain (value: 'value) = (Json.serialize value).Trim('"')

let private time (GameTime minutes) = $"day {minutes / 1440 + 1}, {minutes % 1440 / 60:D2}:{minutes % 60:D2}"

let private until (expiry: GameTime option) =
    expiry |> Option.map (fun at -> $" until {time at}") |> Option.defaultValue ""

let private nameOf (world: World) id =
    world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

let private placeOf (world: World) id =
    world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

let private itemOf (world: World) id = world.Items.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.item id)

/// What a check is made against (`Obstacles`): a person, a thing, a place, or an exit by the place it leads to.
let private againstOf (world: World) against =
    let id = Id.obstacle against

    world.Characters.TryFind(CharacterId id)
    |> Option.map _.Name
    |> Option.orElse (world.Items.TryFind(ItemId id) |> Option.map _.Name)
    |> Option.orElse (world.Locations.TryFind(LocationId id) |> Option.map _.Name)
    |> Option.defaultValue id

/// A case's name as words: "SleightOfHand" is "sleight of hand".
let private spaced (case: 'case) =
    RegularExpressions.Regex.Replace(string case, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant()

let private checkWords check =
    match check with
    | SkillCheck skill -> $"{spaced skill} check"
    | AbilityCheck ability -> $"{spaced ability} check"
    | SavingThrow ability -> $"{spaced ability} saving throw"

/// What an action asks of the rules, in plain words (#363). Total over `ActionKind`, as `words` is over `Event`.
let private kindWords (world: World) (kind: ActionKind) =
    let named ids = ids |> List.map (nameOf world) |> String.concat ", "

    match kind with
    | Check(reason, check, difficulty, advantage, against) ->
        let how =
            match advantage with
            | Normal -> ""
            | Advantage -> ", with advantage"
            | Disadvantage -> ", with disadvantage"

        let against =
            against |> Option.map (fun it -> $" against {againstOf world it}") |> Option.defaultValue ""

        $"Roll: {checkWords check}{against} ({spaced difficulty}{how}): {reason}"
    | Contest(check, opponent, opposing) ->
        $"Roll: {checkWords check} against {nameOf world opponent}'s {checkWords opposing}"
    | Attack(target, weapon) ->
        // None: unarmed, or a creature's own claws and teeth.
        let how = weapon |> Option.map (fun held -> $" with {itemOf world held}") |> Option.defaultValue ""
        $"Attack on {nameOf world target}{how}"
    | UseFeature(feature, target) ->
        let name =
            Features.tryUsable (Id.feature feature)
            |> Option.map _.Name
            |> Option.defaultValue (Id.feature feature)

        let on = target |> Option.map (fun who -> $" on {nameOf world who}") |> Option.defaultValue ""
        $"Uses {name}{on}"
    | Cast(spell, targets) ->
        let name = Spells.tryFind (Id.spell spell) |> Option.map _.Name |> Option.defaultValue (Id.spell spell)
        let on = if targets.IsEmpty then "" else $" on {named targets}"
        $"Casts {name}{on}"
    | TakeRest kind -> $"Takes a {spaced kind}"
    | NoRoll reason -> $"No roll: {reason}"
    | Impossible reason -> $"Impossible: {reason}"
    | Help whom -> $"Helps {nameOf world whom}, who rolls"
    | Dodge reason -> $"Dodges: {reason}"
    | Flee toward -> $"Flees toward {placeOf world toward}"
    | Yield said -> $"Yields: {said}"
    | Breathe breath -> $"Breathes: {breath}"

/// An action in plain words: what they do, then what the rules are asked. The actor is named once.
let actionWords (world: World) (action: PlannedAction) =
    let name = nameOf world action.Actor
    let intent = action.Intent.Trim().TrimEnd '.'
    let told = if intent.StartsWith(name, StringComparison.Ordinal) then intent else $"{name}: {intent}"
    $"{told}. {kindWords world action.Kind}"

/// One event in plain words, with every number it carries. `world` names the ids (the world after the page, so a
/// character made on the page has its name). Total over `Event`: a new case must be given words here.
let words (world: World) (event: Event) : string =
    let character = nameOf world
    let place = placeOf world
    let item = itemOf world

    let obstacle against =
        match against with
        | Person who -> character who
        | Thing thing -> item thing
        | Scene location -> place location
        | Way(one, other) -> $"the way between {place one} and {place other}"

    let quest id = world.Quests.TryFind id |> Option.map _.Title |> Option.defaultValue (Id.quest id)

    let entity target =
        match target with
        | EntityRef.Character id -> character id
        | EntityRef.Item id -> item id
        | EntityRef.Location id -> place id
        | EntityRef.Quest id -> quest id

    let holder target =
        match target with
        | InLocation location -> $"left at {place location}"
        | HeldBy who -> $"to {character who}"
        | InContainer container -> $"into {item container}"

    let hp (points: Hp) =
        if points.Temp > 0 then
            $"HP {points.Current}/{points.Max} (+{points.Temp} temporary)"
        else
            $"HP {points.Current}/{points.Max}"

    let effect feature =
        match feature with
        | Raging -> "Rage"
        | Inspired(sides, from) -> $"Bardic Inspiration d{sides} from {character from}"
        | Dodging -> "Dodge"
        | InnateSorcery -> "Innate Sorcery"
        | HalvedBlow -> "Uncanny Dodge"
        | TurnedBlow -> "Deflect Attacks"
        | Reckless -> "Reckless Attack"
        | Turned -> "turned"
        | Spelled(spell, by) -> $"{spell} by {character by}"
        | Stunning foe -> $"Stunning Strike on {character foe}"

    match event with
    | StoryBegan(bible, start) -> $"the story begins: {bible.Title} ({bible.Genre}), at {place start}"
    | CharacterCreated made -> $"{made.Name} is made ({plain made.Kind}, {hp made.Hp})"
    | ItemCreated made -> $"{made.Name} is made ({holder made.Holder})"
    | LocationCreated made -> $"a place is made: {made.Name}"
    | ExitAdded(from, way) ->
        let tags = if way.Tags.IsEmpty then "" else $""" [{String.Join(", ", way.Tags)}]"""
        $"a way from {place from}: {way.Label}, to {place way.To}{tags}"
    | CharacterMoved(who, toward) -> $"{character who} goes to {place toward}"
    | PartyMoved(toward, members) ->
        $"""the party goes to {place toward} ({String.Join(", ", members |> List.map character)})"""
    | CompanionJoined joined ->
        $"""{joined.Name} joins the party ({joined.Class |> Option.orElse joined.StatBlock |> Option.defaultValue "no class"}, level {joined.Level}, {hp joined.Hp})"""
    | CompanionLeft(who, attitude, _) -> $"{character who} leaves the party, now {plain attitude}"
    | BroughtGiven(who, things) ->
        $"""{character who} gives up {String.Join(", ", things |> List.map item)} for good: sold, or a promised reward"""
    | BroughtToo(who, thing) -> $"{item thing} is {character who}'s own"
    | WaitSet(who, Some at) -> $"{character who} waits at {place at}"
    | WaitSet(who, None) -> $"{character who} waits no longer"
    | BoundSet(who, true) -> $"{character who} is tied up, the party's prisoner"
    | BoundSet(who, false) -> $"{character who} is the party's prisoner no more"
    | JoinRefused(who, _) -> $"{character who} will not join the party"
    | ItemTransferred(thing, toward) -> $"{item thing} goes {holder toward}"
    | ItemDestroyed(thing, reason) -> $"{item thing} is destroyed ({reason})"
    | Damaged(who, amount, damageType, reason, after) ->
        $"{character who} takes {amount} {plain damageType} damage from {reason}: {hp after}"
    | Healed(who, amount, after) -> $"{character who} heals {amount}: {hp after}"
    | DamageRolled(source, dice) ->
        let whose =
            match source with
            | OfAttack(roller, target)
            | OfSpellOnHit(roller, target)
            | OfDarts(roller, target) -> $"{character roller} on {character target}"
            | OfArea(roller, name) -> $"{character roller}'s {name}"
            | OfHazard who -> $"a hazard to {character who}"

        let thrown =
            dice
            |> List.filter (fun group -> not group.Faces.IsEmpty)
            |> List.map (fun group ->
                let faces = String.Join(", ", group.Faces)
                $"{group.Faces.Length}d{group.Sides} rolled {faces}, modifier {group.Modifier}")

        $"""damage dice of {whose}: {String.Join("; ", thrown)}"""
    | HealingRolled(who, sides, faces, modifier) ->
        let rolled = String.Join(", ", faces)
        $"healing dice for {character who}: {faces.Length}d{sides} rolled {rolled}, modifier {modifier}"
    | LifeChanged(who, life) -> $"{character who} is now {plain life}"
    | ConditionAdded(who, condition, expiry) -> $"{character who} is {plain condition}{until expiry}"
    | ConditionRemoved(who, condition) -> $"{character who} is no longer {plain condition}"
    | ConditionTimed(who, condition, at) -> $"{character who} stays {plain condition} until {time at}"
    | ExhaustionSet(who, level) -> $"{character who}'s exhaustion is now level {level}"
    | AttitudeChanged(who, attitude) -> $"{character who} is now {plain attitude} toward the party"
    | TagSet(target, tag) -> $"{entity target} is tagged \"{tag}\""
    | TagRemoved(target, tag) -> $"{entity target} is no longer tagged \"{tag}\""
    | FactSet(key, value) -> $"fact {key} = {value}"
    | LoreAdded text -> $"lore: {text}"
    | QuestStarted started -> $"quest begins: {started.Title} ({started.Goal})"
    | QuestNoted(id, note) -> $"quest {quest id}: {note}"
    | QuestEnded(id, Completed outcome) -> $"quest {quest id} is done: {outcome}"
    | QuestEnded(id, Failed outcome) -> $"quest {quest id} has failed: {outcome}"
    | QuestEnded(id, Active) -> $"quest {quest id} is open again"
    | PromiseMade promise ->
        let what = promise.Item |> Option.map item |> Option.defaultValue (Gold.words promise.Amount)

        $"{character promise.From} promises the party {what}, for {promise.For}"
    | PromiseKept id -> $"promise {Id.promise id} is paid"
    | PromisePaid(id, gold) -> $"promise {Id.promise id} is paid {Gold.words gold} in part"
    | PromiseLapsed id -> $"promise {Id.promise id} lapses (its promiser is dead, or the promised item left them)"
    | TimeAdvanced 1 -> "a minute passes"
    | TimeAdvanced minutes -> $"{minutes} minutes pass"
    | SecondsPassed seconds -> $"{seconds} seconds pass"
    | LongRestEnded at -> $"the long rest has its eight hours at {time at}"
    | WeatherSet weather -> $"the weather: {weather}"
    | XpGained(who, amount) -> $"{character who} gains {amount} XP"
    | FoesPaid foes -> foes |> List.map character |> String.concat ", " |> sprintf "XP paid for %s"
    | AbilitiesImproved(who, points, _, after) ->
        let raised = points |> List.countBy id |> List.map (fun (ability, count) -> $"+{count} {ability}")
        $"""{character who} improves: {String.Join(", ", raised)}, {hp after}"""
    | LevelGained(who, level, after) -> $"{character who} reaches level {level}: {hp after}"
    | Equipped(who, thing) -> $"{character who} equips {item thing}"
    | TookUp(who, OwnThing.Thing thing) -> $"{character who} fights with {item thing} from now on"
    | TookUp(who, OwnThing.BareHands) -> $"{character who} fights with bare hands from now on"
    | Unequipped(who, thing) -> $"{character who} unequips {item thing}"
    | ArmorClassSet(who, ac) -> $"{character who}'s AC is now {ac}"
    | ResourceGranted(who, Srd.BreathSign, _) ->
        $"{character who} draws in its breath, and breathes next round if it can"
    | ResourceSet(who, Srd.BreathSign, _) -> $"{character who} no longer holds its breath in"
    | ResourceSet(who, Srd.BreathPool, _) -> $"{character who}'s breath is ready again"
    | ResourceGranted(who, Srd.BreathPool, _) -> $"{character who}'s breath is spent"
    | ResourceSet(who, resource, current) -> $"{character who}'s {resource} is now {current}"
    | HitDiceSet(who, remaining) -> $"{character who} has {remaining} Hit Dice left"
    // An old story's few copper pieces, paid or gained (#329).
    | GoldChanged(who, 0) -> $"{character who}'s purse stays as it was"
    | GoldChanged(who, gold) when gold >= 0 -> $"{character who} gains {Gold.words gold}"
    | GoldChanged(who, gold) -> $"{character who} spends {Gold.words -gold}"
    | DescriptionUpdated(target, text) -> $"{entity target} is now described: {text}"
    // The notebook is a spoiler (served apart, behind the toggle).
    | NotebookUpdated _ -> "the DM's notebook changes"
    // The arc is behind the spoiler toggle (#211 §9, the DM screen ticket #225): one neutral line until then.
    | ArcDrafted _
    | ActDetailed _
    | ActBegan _
    | ActEnded _
    | MenaceJudged _
    | MenaceFitted _
    | MenaceRisen _
    | PlaceJudged _
    | HubJudged _
    | KindJudged _
    | PartJudged _
    | RegionOpened _
    | ResidentsKnown _
    | BookClosed _
    | BeatOpened _
    | BeatPushed _
    | BeatReached _
    | BeatGone _
    | CastBound _
    // A look written for what the arc made (#243) names it, maybe before any page has: the arc's line.
    | LookWritten _
    | LookRefused _
    | ArcEdited _ -> "the DM's arc changes"
    // Side quests (#227) are the DM's too: a hook is no more than words until a page tells it.
    | HooksSeeded _
    | HookTaken _
    | GoalRefused _
    | JobDoubted _
    | JobTold _
    | SideQuestDrafted _
    | QuestServed _
    | SideQuestReturning _
    | SideQuestEnded _ -> "the DM's side quests change"
    | NightsWritten _
    | NightReady _ -> "the DM's plans for the nights change"
    | NightTold _ -> "an event in the night is told"
    | CampRaided _ -> "foes come upon the camp in the night"
    // Which event, and where, is the story's secret until a page tells it (#469).
    | WayFound _
    // Nor that a way is shut, and until when (#567).
    | WayShut _
    | BeatDue _
    | MomentFaced _
    | MomentWeighed _
    | BeatGiven _ -> "the DM's plans for the story change"
    // It may hold the spots of places that no page has shown yet (#327).
    | MapDrawn _ -> "the map is drawn further"
    | CameBack _ -> "the DM settles who or what of the earlier books comes back"
    | SequelBegan _ -> "the DM settles what the new book is about"
    | TroublePicked _ -> "the DM settles what kind of trouble the story is about"
    | ArcRevised _ -> "the DM looks over the arc"
    | BriefGiven brief -> $"The tale asked for: {brief.MainQuest}"
    | PeopleGiven people -> $"""Picked from the library: {people |> List.map _.Name |> String.concat ", "}"""
    // A land may have very many (#640): their number, not their names.
    | PeopleKept people -> $"From the library, who may be met: {people.Length}"
    | ScaleKept _ -> "The tale is as long as the earlier book was asked to be"
    | SecretsCarried _ -> "the DM keeps some secrets of the earlier book"
    | StrangersCarried _ -> "somebody of the earlier book has not told their name yet"
    // A link may be one the players do not know, or a lie they believe (#226): one neutral line, as for the arc.
    | FactionFounded _
    | LinkChanged _ -> "the DM's web of links changes"
    | FightBegan combat ->
        let order =
            combat.Order |> List.map (fun combatant -> $"{character combatant.Id} {combatant.Initiative}")

        $"""a fight begins; initiative: {String.Join(", ", order)}"""
    | RoundBegan round -> $"round {round} begins"
    | CombatantJoined combatant ->
        $"{character combatant.Id} joins the fight ({plain combatant.Side}, initiative {combatant.Initiative})"
    | CombatantLeft(who, how) -> $"{character who} leaves the fight ({plain how})"
    | ZoneChanged(who, zone) -> $"{character who} is now {plain zone}"
    | RoundTimerSet timer ->
        $"{character timer.Who} is {plain timer.Condition} until the end of round {timer.EndsAfterRound}"
    | RoundTimerCleared(who, condition) -> $"{character who}'s round timer for {plain condition} is cleared"
    | EdgeWon edge when edge.Kind = EdgeKind.Steeled -> $"{character edge.On} held when told to give up"
    | EdgeWon edge ->
        $"{character edge.On} is {plain edge.Kind} until the end of round {edge.EndsAfterRound} (won by {character edge.By})"
    | EdgeEnded(who, kind) -> $"{character who} is no longer {plain kind}"
    | DeathSaveRolled(who, tally) ->
        $"{character who}'s death saves: {tally.Successes} successes, {tally.Failures} failures"
    | WeaponThrown thing -> $"{item thing} was thrown: in hand again as the next page begins"
    | MercyBegan -> "Gentle: the first blow of this fight that would fell a hero will leave them at 1 HP"
    | HeroSpared who -> $"{character who} is left at 1 HP, still up: Gentle's one mercy of this fight is used"
    | FoeAimed(who, aim) ->
        let wants =
            match aim with
            | FoeAim.Rob -> "the party's money"
            | FoeAim.DriveOff -> "to drive the party off"
            | FoeAim.Feed -> "to eat"

        $"{character who} wants {wants}"
    | BandGathered band ->
        let names = World.bandMembers band |> List.map character |> String.concat ", "
        let rest = if band.HungBack then "; the rest hang back" else ""
        $"{band.Called} are several, the leader first: {names}{rest}"
    | RansomAsked(by, gold) -> $"{character by} asks the party for {gold} gold, and will leave once it is paid"
    | RansomMet _ -> "the party pays the robbers: neither side strikes at the other in this round"
    | RansomPaid(robber, gang, shares) ->
        let paid = shares |> List.map (fun (who, gold) -> $"{character who} {gold}")
        $"""{character robber} is paid: {String.Join(", ", paid)} gold; {gang.Length} of them leave, without XP"""
    | RansomReturned(robber, shares) ->
        let back = shares |> List.map (fun (who, gold) -> $"{character who} {gold}")
        $"""the gold paid to {character robber} comes back: {String.Join(", ", back)}"""
    | FightEnded ending -> $"the fight ends: {plain ending}"
    | ResourceGranted(who, resource, pool) -> $"{character who} gets {resource} {pool.Current}/{pool.Max}"
    | SpellsSet(who, spells) -> $"""{character who}'s spells: {String.Join(", ", spells)}"""
    | ConcentrationStarted(who, held) -> $"{character who} concentrates on {held.Spell}{until held.Until}"
    | TwoDice(who, why) -> $"{character who} attacks with two dice: {why}"
    | ConcentrationTried(who, spell, dc, roll, held) ->
        let word = if held then "keeps" else "cannot keep"
        $"{character who} {word} {spell} in mind (Constitution save {roll.Total} against DC {dc})"
    | ConcentrationEnded(who, spell, reason) -> $"{character who} stops concentrating on {spell} ({reason})"
    | FeatureStarted(who, held) -> $"{character who} starts {effect held.Feature}{until held.Ends}"
    | FeatureEnded(who, feature, reason) -> $"{character who}'s {effect feature} ends ({reason})"
    | TemporaryHpGained(who, amount, after) -> $"{character who} gains {amount} temporary HP: {hp after}"
    | DcSet set -> $"the DC for {plain set.Check} against {obstacle set.Against} is now {plain set.Difficulty}"
    | PackTaken(pack, thing, count) -> $"{count} of the {thing} taken out of {item pack}"
    | PackUsed(pack, thing, count) when count < 0 -> $"the {thing} are in {item pack} again"
    | PackUsed(pack, thing, count) -> $"{count} of the {thing} in {item pack} used up"
    | QuantitySet(what, count) -> $"there are now {count} of {item what}"
    | ShopSet(trader, shop) -> $"{character trader}'s shop: {shop.Till} gold in the till, {plain shop.Mood}"
    | SellsNothing who -> $"{character who} keeps no shop"
    | WayOpened(one, other, _) -> $"the way between {place one} and {place other} is open now"
    | WayMeasured way ->
        $"the way between {place way.One} and {place way.Other} is {way.Miles} miles, {plain way.Terrain}"
    | RoadTaken([], marched) -> $"the party has marched {marched} minutes today"
    | RoadTaken(through, marched) ->
        let past = through |> List.map place |> String.concat ", "
        $"the party goes past {past}, and has marched {marched} minutes today"
    | RoadStopped stop -> $"the journey to {place stop.Goal} stops at {place stop.Place}: {plain stop.Kind}"
    | RideOffered ride -> $"a ride to {place ride.Toward} is on offer, for {ride.Fare} gold or a hand with the load"
    | DcsForgotten against -> $"the DCs set against {obstacle against} are forgotten"

// ---------- Screens ----------

/// An op the rules turned away, and every reason.
type Rejected = { Op: string; Reasons: string list }

/// A span of the page's run as the screen shows it.
type Call =
    {
        Stage: string
        Started: DateTimeOffset
        Seconds: float
        Question: string option
        Odds: string option
        Failed: string option
        /// The span on the Aspire Dashboard.
        Trace: string
    }

/// A question asked at the table (#120) while the page was the latest, with what its answer set.
type AsideScreen =
    { Question: string
      Answer: string
      Events: string list
      Rejected: Rejected list }

/// One page on the DM screen.
type PageScreen =
    {
        Number: int
        Input: string
        Round: int option
        Actions: string list
        Dice: string list
        Refused: string list
        Ops: string list
        Rejected: Rejected list
        Repaired: bool
        FirstOps: string list
        FirstRejected: Rejected list
        Events: string list
        Asides: AsideScreen list
        /// Each offer at a trader's counter (#328): what it set, in plain words.
        Counter: string list list
        Beat: string
        Summary: string
        Timings: Map<string, float>
        Calls: Call list
    }

/// The latest run after the last stored page that left no page: a turn that failed, or a page torn out since.
type Unwritten = { Number: int; Calls: Call list }

/// The DM screen of a story: every page, oldest first, and the run after them that wrote nothing, if any.
type StoryScreen =
    { Pages: PageScreen list
      Unwritten: Unwritten option }

/// What the turn's stream carries beside the players' events when the DM screen asks (`Screen` events).
type Screen =
    /// A span of the run, as it stops.
    | Called of Call
    /// The page as stored, as soon as it is (its calls come as `Called`).
    | PageShown of PageScreen

let private rejected (rejections: Rejection list) =
    rejections
    |> List.map (fun rejection ->
        { Op = Json.serialize rejection.Op
          Reasons = rejection.Errors })

/// A recorded span as the screen shows it; a spoiler's question, odds and failure are left out unless `spoilers`.
let call (spoilers: bool) (line: Store.CallLine) : Call =
    let hidden = not spoilers && (line.Spoiler = Some true || spoilerStages.Contains line.Stage)

    { Stage = line.Stage
      Started = line.Started
      Seconds = line.Seconds
      Question = if hidden then None else line.Question
      Odds = if hidden then None else line.Odds
      Failed = if hidden then line.Failed |> Option.map (fun _ -> "failed") else line.Failed
      Trace = traceLink line.Trace line.Span }

/// The calls of page `number`'s latest run (a page written again after a tear-out has a later one), in start order.
let callsOf (spoilers: bool) (lines: Store.CallLine list) (number: int) =
    let runs =
        lines
        |> List.filter (fun line -> line.Number = number)
        |> List.groupBy _.Run
        |> List.map (fun (_, calls) -> calls)

    match runs with
    | [] -> []
    | _ ->
        runs
        |> List.maxBy (List.map _.Started >> List.max)
        |> List.sortBy _.Started
        |> List.filter (shows spoilers)
        |> List.map (call spoilers)

/// Page `page` on the screen, after the world `before` it, with its calls. What the page makes for the DM's arc (the
/// opening's people, #238), and what a sequel's page 0 says of anyone or anything the players do not know (#223), reads
/// as the arc's neutral line unless `spoilers`.
let ofPage (spoilers: bool) (before: World) (page: Page) (calls: Call list) : PageScreen =
    let after = Evolve.fold before page.Events

    let name id = after.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)
    let unknown = if spoilers then [] else PlayersView.openingSecrets page after

    let dice =
        (Slice.rolls after page.Rolls).Split('\n')
        |> Array.map (fun line -> line.TrimStart('-', ' '))
        |> Array.filter (fun line -> line <> "")
        |> Array.toList

    // A refusal by or for the companion questions (#224) would say that one was asked: with its op, for spoilers only.
    let kept, refusals =
        if spoilers then
            page.Requested, page.Rejected
        else
            let telling, refusals = page.Rejected |> List.partition CompanionCheck.tells

            page.Requested
            |> List.filter (fun op -> not (telling |> List.exists (fun refusal -> refusal.Op = op))),
            refusals

    { Number = page.Number
      Input = page.Input
      Round = page.Round
      Actions = page.Actions |> List.map (actionWords after)
      Dice = dice
      Refused =
        page.Rolls
        |> List.choose (fun roll ->
            match roll with
            | Refused(who, reason) -> Some $"{name who}: {reason}"
            | _ -> None)
      Ops = kept |> List.map Json.serialize
      Rejected = rejected refusals
      Repaired = page.Repaired
      FirstOps = page.FirstOps |> Option.defaultValue [] |> List.map Json.serialize
      FirstRejected = page.FirstRejected |> Option.map rejected |> Option.defaultValue []
      Events =
        // Without spoilers, that an event of the plan was given to this page, happened on it or ended an act is left
        // out whole: it would say where one waited (#469).
        let plan (event: Event) =
            event.IsBeatGiven
            || event.IsBeatReached
            || event.IsMomentFaced
            || event.IsActEnded
            || event.IsActBegan

        [ for event in page.Events |> List.filter (fun event -> spoilers || not (plan event)) do
              let told = words after event

              if not spoilers && (PlayersView.makesForArc page event || unknown |> List.exists told.Contains) then
                  "the DM's arc changes"
              else
                  told

          // Who turned out to keep a shop (#328) is found in the plot step: with its question, for spoilers only.
          for event in page.Arced |> Option.defaultValue [] do
              if spoilers && (event.IsShopSet || event.IsSellsNothing) then
                  words after event ]
      Asides =
        page.Asides
        |> Option.defaultValue []
        |> List.map (fun aside ->
            { Question = aside.Question
              Answer = aside.Answer
              Events = aside.Events |> List.map (words after)
              Rejected = rejected aside.Rejected })
      Counter =
        page.Counter
        |> Option.defaultValue []
        |> List.map (fun entry ->
            [ if entry.TakesBack then
                  "the last deal is taken back"
              yield! entry.Events |> List.map (words after) ])
      Beat = page.Beat
      Summary = page.Summary
      Timings = page.Timings |> Map.filter (fun name _ -> spoilers || not (hiddenStage name))
      Calls = calls }

/// Every page of a story on the screen, oldest first, each with its latest run's calls; and the latest run after them
/// that left no page (its calls are the diagnosis of a failed turn).
let ofStory (spoilers: bool) (story: Store.Story) (lines: Store.CallLine list) : StoryScreen =
    let pages =
        story.Pages
        |> List.mapFold
            (fun before page ->
                ofPage spoilers before page (callsOf spoilers lines page.Number),
                Evolve.fold before (Evolve.pageEvents page))
            Evolve.empty
        |> fst

    let next = story.Pages.Length

    { Pages = pages
      Unwritten =
        match callsOf spoilers lines next with
        | [] -> None
        | calls -> Some { Number = next; Calls = calls } }

/// The DM's notebook after each page that has one (#30): the spoiler, served only when the reader asks.
let notebooks (story: Store.Story) =
    story.Pages
    |> List.choose (fun page ->
        page.Plotted
        |> Option.map (fun notebook ->
            {| Number = page.Number
               Notebook = notebook |}))

// ---------- The story arc (#225): the spoiler beside the notebook ----------

/// A beat: `State` is "reached", "lost", "open" (its lead is earned or it was pushed to the party) or "not reached";
/// `Page` is the page it was reached, lost or opened on. `Aim` marks the one the story leans toward now.
type BeatScreen =
    { What: string
      Lead: string
      Turn: bool
      State: string
      Page: int option
      Pushed: bool
      Aim: bool }

/// `Filled` is how far the front's notebook clock has run (None: it has no clock).
type FrontScreen =
    { Name: string
      Wants: string
      Owner: string option
      Steps: string list
      Filled: int option }

/// An act: `State` is "done", "in play" or "to come"; a `Sketch` has only its turning point so far.
type ActScreen =
    { Number: int
      Question: string
      State: string
      Sketch: bool
      Front: FrontScreen
      Beats: BeatScreen list }

/// Someone or something the arc needs. `Bound` is the page that brought it into the world; `Gone` is dead or destroyed.
type CastScreen =
    { Name: string
      Kind: string
      Role: string
      Wants: string option
      Bound: int option
      Gone: bool }

/// The arc as it stands after the latest page. `Act` is the act in play, `Safe` whether the party's place adds no
/// pressure, `Closing` that the next page ends the book and `Closed` the page that did.
type ArcScreen =
    { Throughline: string
      Ending: string
      Act: int option
      Safe: bool
      Closing: bool
      Closed: int option
      Acts: ActScreen list
      Cast: CastScreen list }

let private beatScreen (aim: Beat option) (beat: Beat) : BeatScreen =
    let state, page =
        match beat.Lost, beat.Reached, beat.Opened with
        | Some lost, _, _ -> "lost", Some lost
        | None, Some reached, _ -> "reached", Some reached
        | None, None, Some opened -> "open", Some opened
        | None, None, None -> "not reached", None

    { What = beat.What
      Lead = beat.Lead
      Turn = beat.Turn
      State = state
      Page = page
      Pushed = beat.Pushed.IsSome
      Aim = aim |> Option.exists (fun aimed -> aimed.Key = beat.Key) }

/// The story arc (#211) with its cast keys as names; None for a story that has none.
let arc (world: World) : ArcScreen option =
    world.Arc
    |> Option.map (fun arc ->
        let aim = StoryArc.aim world
        let named key = StoryArc.tryCast key arc |> Option.map _.Name

        let act (act: Act) =
            { Number = act.Number
              Question = act.Question
              State =
                match act.Began, act.Ended with
                | _, Some _ -> "done"
                | Some _, None -> "in play"
                | None, None -> "to come"
              Sketch = not act.Detailed
              Front =
                { Name = act.Front.Name
                  Wants = act.Front.Wants
                  Owner = act.Front.Owner |> Option.bind named
                  Steps = act.Front.Steps
                  Filled = StoryArc.clockOf world.Notebook act.Front |> Option.map _.Filled }
              Beats = StoryArc.beatsOf act.Number arc |> List.map (beatScreen aim) }

        let entry (cast: CastEntry) =
            { Name = cast.Name
              Kind =
                match cast.Kind with
                | CastPerson -> "person"
                | CastCreature -> "creature"
                | CastPlace -> "place"
                | CastThing -> "thing"
              Role = cast.Role
              Wants = cast.Wants
              Bound = cast.Bound |> Option.map snd
              Gone = StoryArc.gone world cast }

        { Throughline = arc.Throughline
          Ending = arc.Ending
          Act = StoryArc.current arc |> Option.map _.Number
          Safe = StoryArc.isSafe world
          Closing = StoryArc.closing world
          Closed = arc.Closed
          Acts = arc.Acts |> List.map act
          Cast = arc.Cast |> List.map entry })

// ---------- Recording the calls ----------

/// Where each live run's calls go, by its root span's id: the turn's stream while the DM screen watches it. A shared
/// concurrent sink (the listener runs on whichever thread ends a span).
let private watchers = ConcurrentDictionary<string, Call -> unit>()

let private tag (activity: Activity) (key: string) =
    match activity.GetTagItem key with
    | null -> None
    | value -> Some(string value)

/// Is `activity`, or a span above it below the run's root, one of the DM's plans (Telemetry.spoilerTag)?
let rec private spoiler (activity: Activity | null) =
    match activity with
    | null -> false
    | activity when activity.OperationName = rootName -> false
    | activity when tag activity Telemetry.spoilerTag = Some "true" -> true
    | activity -> spoiler activity.Parent

/// The run's root span above `activity`, with its story and page.
let rec private rootOf (activity: Activity | null) =
    match activity with
    | null -> None
    | activity when activity.OperationName = rootName ->
        match tag activity storyTag, tag activity pageTag with
        | Some story, Some page ->
            match Int32.TryParse page with
            | true, number -> Some(activity, story, number)
            | _ -> None
        | _ -> None
    | activity -> rootOf activity.Parent

/// A stopped span as a calls.jsonl line under its run's root.
let private lineOf (root: Activity) (number: int) (activity: Activity) : Store.CallLine =
    { Number = number
      Run = root.TraceId.ToHexString()
      Stage = activity.OperationName
      Started = DateTimeOffset(activity.StartTimeUtc, TimeSpan.Zero)
      Seconds = Math.Round(activity.Duration.TotalSeconds, 3)
      Trace = activity.TraceId.ToHexString()
      Span = activity.SpanId.ToHexString()
      Question = tag activity "rpggen.question"
      Odds = tag activity "rpggen.odds"
      Failed =
        if activity.Status = ActivityStatusCode.Error then
            Some(activity.StatusDescription |> Option.ofObj |> Option.defaultValue "failed")
        else
            None
      Spoiler = if spoiler activity then Some true else None }

/// What the disk writer is fed: a line for a story's calls.jsonl, or a barrier that completes once every line fed
/// before it is written.
type private Write =
    | Line of story: string * number: int * line: Store.CallLine
    | Barrier of TaskCompletionSource

/// The disk writer of one `listen`: a single reader of a channel, so lines are written in the order the spans
/// stopped and no span's thread waits on the disk (or on the store's retry sleeps). A shared concurrent sink.
type private Writer = { Feed: Channel<Write>; Done: Task }

/// `log` that never throws: a failing log must not kill the writer or a span's thread.
let private safely (log: Log.Note -> unit) (note: Log.Note) =
    try
        log note
    with _ ->
        ()

let private startWriter (root: Store.StoriesRoot) (log: Log.Note -> unit) =
    let feed = Channel.CreateUnbounded<Write>(UnboundedChannelOptions(SingleReader = true))

    let write item =
        match item with
        | Barrier gate -> gate.TrySetResult() |> ignore
        | Line(story, number, line) ->
            try
                match Store.appendCall root story line with
                | Ok() -> ()
                | Error error -> safely log (Log.because $"story {story}, page {number}: a call was not recorded" error)
            with error ->
                safely log (Log.because "a call was not recorded" error.Message)

    // Unkillable: a fault in reading the channel is logged and reading goes on, until the channel is completed
    // and drained (Dispose).
    let drain () =
        task {
            while not feed.Reader.Completion.IsCompleted do
                try
                    do! feed.Reader.ReadAllAsync() |> TaskSeq.iter write
                with error ->
                    safely log (Log.because "the calls.jsonl writer faulted, and goes on" error.Message)
                    do! Task.Delay 100
        }

    { Feed = feed
      Done = Task.Factory.StartNew((fun () -> drain () :> Task), TaskCreationOptions.LongRunning).Unwrap() }

/// The live writers (one per `listen`, normally one), so a run can wait for its lines to reach the disk.
let private writers = ConcurrentDictionary<Guid, Writer>()

/// Complete once every line fed to the live writers so far is on disk. Each gate races its writer's end and a
/// timeout, so a stuck or dead writer delays a turn by at most `wait` and never hangs it.
let private flushed (log: Log.Note -> unit) (wait: TimeSpan) =
    task {
        let gates =
            [ for writer in writers.Values do
                  let gate = TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)

                  if writer.Feed.Writer.TryWrite(Barrier gate) then
                      yield writer, gate.Task ]

        for writer, gate in gates do
            let! first = Task.WhenAny(gate, writer.Done, Task.Delay wait)

            if not (obj.ReferenceEquals(first, gate)) then
                safely log (Log.fault "gave up waiting for calls.jsonl to be written")
    }

/// Record every span of a page's run in its story's calls.jsonl, and send it to the run's watcher, if any. The line
/// is handed to a writer (a channel with one reader), so the thread that ends a span never waits on the disk; a
/// run's `underPage` waits for its lines, and disposing waits for the rest. Listens to our spans only
/// (Telemetry.sourceName), so the model calls' own spans are reached through the trace link. Never throws into the
/// span's code: a failure goes to `log`. Dispose to stop.
let listen (root: Store.StoriesRoot) (log: Log.Note -> unit) : IDisposable =
    let writer = startWriter root log
    let id = Guid.NewGuid()
    writers[id] <- writer

    let stopped (activity: Activity) =
        try
            if activity.OperationName <> rootName then
                match rootOf activity.Parent with
                | None -> ()
                | Some(runRoot, story, number) ->
                    let line = lineOf runRoot number activity

                    if not (writer.Feed.Writer.TryWrite(Line(story, number, line))) then
                        safely log (Log.fault $"story {story}, page {number}: a call arrived after the writer closed")

                    match watchers.TryGetValue(runRoot.SpanId.ToHexString()) with
                    | true, watch when shows false line -> watch (call false line)
                    | _ -> ()
        with error ->
            safely log (Log.because "a call was not recorded" error.Message)

    let listener =
        new ActivityListener(
            ShouldListenTo = (fun source -> source.Name = Telemetry.sourceName),
            Sample = SampleActivity<ActivityContext>(fun _ -> ActivitySamplingResult.AllDataAndRecorded),
            ActivityStopped = Action<Activity> stopped
        )

    ActivitySource.AddActivityListener listener

    { new IDisposable with
        member _.Dispose() =
            listener.Dispose()
            writers.TryRemove id |> ignore
            writer.Feed.Writer.TryComplete() |> ignore

            // Nothing is lost at shutdown: the rest of the queue is written before this returns.
            if not (writer.Done.Wait(TimeSpan.FromSeconds 15.0)) then
                safely log (Log.fault "calls.jsonl writes were still pending after 15 s") }

/// Run `work` (a turn or an opening writing page `number` of `story`) under the run's root span, so its spans are
/// recorded against the page; while it runs, `watch` (the DM screen's live stream) hears each as it stops.
let underPage (story: string) (number: int) (watch: (Call -> unit) option) (work: unit -> Task<'result>) =
    task {
        use span = Telemetry.span rootName
        span.Tag(storyTag, story)
        span.Tag(pageTag, string number)

        let key =
            match Activity.Current, watch with
            | NonNull current, Some watch when current.OperationName = rootName ->
                let key = current.SpanId.ToHexString()
                watchers[key] <- watch
                Some key
            | _ -> None

        try
            return! work ()
        finally
            key |> Option.iter (fun key -> watchers.TryRemove key |> ignore)
    }
    |> fun run ->
        task {
            let! outcome =
                task {
                    try
                        let! result = run
                        return Ok result
                    with error ->
                        return Error(Runtime.ExceptionServices.ExceptionDispatchInfo.Capture error)
                }

            // A failed or cancelled turn too: its lines are on disk before it goes on (and before anything reads
            // them back). A stuck writer costs at most ten seconds.
            do! flushed (Log.write "DM screen") (TimeSpan.FromSeconds 10.0)

            match outcome with
            | Ok result -> return result
            | Error failure ->
                failure.Throw()
                return Unchecked.defaultof<'result>
        }
