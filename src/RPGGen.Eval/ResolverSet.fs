/// The Resolver's labelled set (docs/evals.md): frozen worlds, fixed actions and forced dice, labels scored on
/// the ops the rules accepted (and, for `no-op:`, on everything the model asked for).
module RPGGen.Eval.ResolverSet

open System
open System.IO
open System.Text.Json
open System.Threading
open Microsoft.FSharp.Reflection
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Fixture: string
        Input: string
        Actions: PlannedAction list
        Dice: int list
        Labels: string list
        /// The summary of the page before (#323); None for a set without pages.
        Told: string option
    }

type Outcome =
    {
        Item: Item
        Repeat: int
        Beat: string
        Ops: Op list
        FirstOps: Op list
        SlipDropped: Op list // bludgeoning Damage the slip check dropped ("slipdropped" in Resolve.Resolved.Dropped)
        Rejected: int
        Results: (string * bool) list // label -> correct
        Seconds: float
        /// The party-move questions asked (#182), first answer then repair; None in runs made before them.
        MoveChecks: Settle.MoveCheck list option
        /// The kept answer's party move was made by that question (Resolve.Resolved.MoveMade); None in older runs.
        MoveMade: bool option
        Error: string option
    }

/// The set file (evals/labelled/<name>.json) for `--set`: none for the main set, `confirm` for the confirmation
/// set (run only to confirm a change chosen on the main set). Anything else is an error.
let setName (set: string option) =
    match set with
    | None -> Ok "resolver"
    | Some "confirm" -> Ok "resolver-confirm"
    | Some "falls" -> Ok "resolver-falls"
    | Some "lost" -> Ok "resolver-lost"
    | Some "lost-blind" -> Ok "resolver-lost-blind"
    | Some "conditions" -> Ok "resolver-conditions"
    | Some "conditions-blind" -> Ok "resolver-conditions-blind"
    | Some "people" -> Ok "resolver-people"
    | Some "people-blind" -> Ok "resolver-people-blind"

    | Some "stands-blind" -> Ok "resolver-stands-blind"
    | Some "play" -> Ok "resolver-play"
    | Some "play-confirm" -> Ok "resolver-play-confirm"
    | Some other ->
        Error
            $"unknown set '{other}' (use confirm, falls, lost, lost-blind, conditions, conditions-blind, people, people-blind, stands-blind, play or play-confirm, or no --set for the main set)"

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let actions =
              match Json.deserialize<PlannedAction list>(entry.GetProperty("actions").GetRawText()) with
              | Ok actions -> actions
              | Error error -> failwith $"resolver set actions: {error}"

          { Fixture = entry.GetProperty("fixture").GetString() |> string
            Input = entry.GetProperty("input").GetString() |> string
            Actions = actions
            Dice = [ for die in entry.GetProperty("dice").EnumerateArray() -> die.GetInt32() ]
            Labels = [ for label in entry.GetProperty("labels").EnumerateArray() -> label.GetString() |> string ]
            Told =
              match entry.TryGetProperty "told" with
              | true, told -> told.GetString() |> Option.ofObj
              | _ -> None } ]

/// The labelled items from play (#229) of a `play` set; an item with no labels yet, or with no actions (its rolls did
/// not replay), is not in it. None for other sets.
let playItems (directory: string) (set: string) =
    let half =
        match set with
        | "resolver-play" -> Some "tune"
        | "resolver-play-confirm" -> Some "confirm"
        | _ -> None

    half
    |> Option.map (fun half ->
        [ for item in PlayItems.items directory half do
              if not item.labels.IsEmpty && not item.actions.IsEmpty then
                  yield
                      { Fixture = item.fixture
                        Input = item.input
                        Actions = item.actions
                        Dice = item.dice
                        Labels = item.labels
                        Told = None } ])

/// The world of a fixture: "seam:market" is a start of the seam hunt (#605), "seam:beaten" the robbers of the market here and beaten.
let worldOf (fixture: string) =
    let start (name: string) = Evolve.ofPages [ (SeamStarts.tryStart name).Value.Page ]

    if fixture = "seam:beaten" then
        let market = start "market"
        let robbers = [ CharacterId "rask"; CharacterId "tully" ]

        let hurt (robber: CharacterId) =
            [ CharacterMoved(robber, market.PartyLocation)
              AttitudeChanged(robber, Indifferent)
              Damaged(
                  robber,
                  7,
                  Bludgeoning,
                  "the fight",
                  { market.Characters[robber].Hp with
                      Current = 4 }
              ) ]

        Evolve.fold market (FoesPaid robbers :: List.collect hurt robbers)
    elif fixture.StartsWith "seam:" then
        start (fixture.Substring 5)
    else
        Fixtures.world fixture

/// Whether the ops gave the character one of these conditions ("Poisoned|Frightened").
let private givenCondition (who: string) (names: string) (fromOps: Event list) =
    let wanted = names.Split('|') |> Set.ofArray

    fromOps
    |> List.exists (function
        | ConditionAdded(character, condition, _) -> Id.character character = who && wanted.Contains(string condition)
        | _ -> false)

let private caseName (op: Op) = (fst (FSharpValue.GetUnionFields(op, typeof<Op>))).Name

/// The heroes of the starts of the seam hunt, whose purses and packs the labels of #605 read.
let private heroes = set [ "ysolde"; "fenn"; "tobin"; "mira"; "bram"; "hilde"; "pip"; "wren" ]

let private purse (fromOps: Event list) =
    fromOps
    |> List.sumBy (function
        | GoldChanged(who, gold) when heroes.Contains(Id.character who) -> gold
        | _ -> 0)

/// The things the ops put in a hero's hands whose name or id holds one of these words.
let private gotOf (names: string) (fromOps: Event list) =
    let isNamed (text: string) = names.Split '|' |> Array.exists (fun name -> text.ToLowerInvariant().Contains name)

    fromOps
    |> List.choose (function
        | ItemCreated { Holder = HeldBy who; Name = name } when heroes.Contains(Id.character who) && isNamed name ->
            Some name
        | ItemTransferred(item, HeldBy who) when heroes.Contains(Id.character who) && isNamed (Id.item item) ->
            Some(Id.item item)
        | _ -> None)

let score (label: string) (all: Event list) (fromOps: Event list) (asked: Op list) =
    let ids (names: string) = names.Split('|') |> Set.ofArray

    match label.Split(':') |> Array.toList with
    | [ "create"; "item" ] -> all |> List.exists _.IsItemCreated
    | [ "create"; "character" ] -> all |> List.exists _.IsCharacterCreated
    // Everyone made has one of these pronouns, and someone is made (#323).
    | [ "made"; pronouns ] ->
        let made =
            all
            |> List.choose (function
                | CharacterCreated character -> Some(character.Pronouns |> Option.map string |> Option.defaultValue "")
                | _ -> None)

        not made.IsEmpty && made |> List.forall (ids pronouns).Contains
    | [ "create"; "location" ] -> all |> List.exists _.IsLocationCreated
    | [ "no-create"; "item" ] -> not (all |> List.exists _.IsItemCreated)
    | [ "no-create"; "character" ] -> not (all |> List.exists _.IsCharacterCreated)
    | [ "no-create"; "location" ] -> not (all |> List.exists _.IsLocationCreated)
    | [ "moved" ] -> all |> List.exists _.IsPartyMoved
    | [ "not-moved" ] -> not (all |> List.exists _.IsPartyMoved)
    | [ "damage"; who ] ->
        fromOps
        |> List.exists (function
            | Damaged(character, _, _, _, _) -> Id.character character = who
            | _ -> false)
    | [ "no-damage" ] -> not (fromOps |> List.exists _.IsDamaged)
    | [ "condition"; who; names ] -> givenCondition who names fromOps
    | [ "no-condition"; who; names ] -> not (givenCondition who names fromOps)
    | [ "no-op"; case ] -> not (asked |> List.exists (fun op -> caseName op = case))
    | [ "xp" ] -> all |> List.exists _.IsXpGained
    | [ "no-xp" ] -> not (all |> List.exists _.IsXpGained)
    | [ "pay"; who ] ->
        all
        |> List.exists (function
            | GoldChanged(character, gold) -> Id.character character = who && gold < 0
            | _ -> false)
    // What all the party's purses gained or lost by the ops (#605): "purse:-5", or a range "purse:-20:-15".
    | [ "purse"; exactly ] -> purse fromOps = int exactly
    | [ "purse"; least; most ] -> purse fromOps >= int least && purse fromOps <= int most
    // A thing of this name, or any thing of these people, ends with a hero; `not-got`: none does.
    | [ "got"; names ] -> not (gotOf names fromOps).IsEmpty
    | [ "not-got"; names ] -> (gotOf names fromOps).IsEmpty
    | [ "carried"; who ] ->
        let wanted = ids who

        all
        |> List.exists (function
            | ItemCreated { Holder = HeldBy character } -> wanted.Contains(Id.character character)
            | ItemTransferred(_, HeldBy character) -> wanted.Contains(Id.character character)
            | _ -> false)
    // #284: an item the ops took from its holder, to a place (or a thing in one) or for good; `kept`: no op touched it.
    | [ "lost"; item ] ->
        fromOps
        |> List.exists (function
            | ItemTransferred(_, HeldBy _) -> false
            | ItemTransferred(id, _)
            | ItemDestroyed(id, _) -> Id.item id = item
            | _ -> false)
    | [ "destroyed"; item ] ->
        fromOps
        |> List.exists (function
            | ItemDestroyed(id, _) -> Id.item id = item
            | _ -> false)
    | [ "kept"; item ] ->
        not (
            fromOps
            |> List.exists (function
                | ItemTransferred(id, _)
                | ItemDestroyed(id, _) -> Id.item id = item
                | _ -> false)
        )
    | [ "subdued"; who ] ->
        all
        |> List.exists (function
            | AttitudeChanged(character, attitude) -> Id.character character = who && attitude <> Hostile
            | ConditionAdded(character, condition, _) ->
                Id.character character = who
                && [ Frightened; Charmed; Restrained; Incapacitated; Unconscious ] |> List.contains condition
            | _ -> false)
    | [ "no-hostile-created" ] ->
        not (
            all
            |> List.exists (function
                | CharacterCreated character -> character.Attitude = Hostile
                | _ -> false)
        )
    | [ "hostile-created" ] ->
        all
        |> List.exists (function
            | CharacterCreated character -> character.Attitude = Hostile
            | _ -> false)
    | [ "quest" ] -> all |> List.exists _.IsQuestStarted
    | [ "quest-ended" ] ->
        all
        |> List.exists (function
            | QuestEnded(_, Completed _) -> true
            | _ -> false)
    | _ -> failwith $"unknown resolver label '{label}'"

/// The item's page as the pipeline makes it: the mechanics, the round on a mid-fight fixture, and the words and actions
/// the Resolver reads. A round's dice come from the item's first number as the story's seed (each fighter has a stream),
/// and its words are the orders as played (`Commands.roundSaid`), never the player's.
let playedItem (rng: Rng) (world: World) (item: Item) =
    let seed = item.Dice |> List.tryHead |> Option.defaultValue 1 |> uint64

    match Combat.playRoundWith None seed 4 world [] [] item.Actions with
    | None -> Mechanics.run rng world item.Actions, None, item.Input, item.Actions
    | Some play -> Pipeline.roundMechanics play, Some play, Commands.roundSaid world play.Orders, play.Orders

let run
    (verify: unit -> Threading.Tasks.Task<Result<unit, string>>)
    (engine: Shared.Engine)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    // Every item once per repeat, one at a time (one model), in the order of the set.
    TaskSeq.ofList
        [ for repeat in 1..repeats do
              for item in items -> repeat, item ]
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            // Stop with a clear error if LM Studio reloaded the model with other settings since the last item.
            do! ModelGuard.ensure verify $"before item (repeat {repeat}): {item.Input}"
            let world = worldOf item.Fixture
            let rng = Rng.fixedRolls item.Dice
            let mechanics, round, said, played = playedItem rng world item
            let stopwatch = Diagnostics.Stopwatch.StartNew()

            let! resolved =
                task {
                    try
                        return!
                            Resolve.resolveWith
                                round
                                None
                                None
                                None
                                None
                                None
                                false
                                None
                                None
                                None
                                engine
                                world
                                mechanics
                                (item.Told |> Option.map Fixtures.told |> Option.toList)
                                said
                                played
                                rng
                                ignore
                                CancellationToken.None
                    with error ->
                        return Error error.Message
                }

            let outcome =
                match resolved with
                | Ok step ->
                    let all = mechanics.Events @ step.Events
                    let asked = step.FirstOps @ step.Resolution.Ops

                    { Item = item
                      Repeat = repeat
                      Beat = step.Resolution.Beat
                      Ops = step.Resolution.Ops
                      FirstOps = step.FirstOps
                      SlipDropped = Nets.droppedAs "slipdropped" step.Dropped
                      Rejected = step.Rejected.Length
                      Results = item.Labels |> List.map (fun label -> label, score label all step.Events asked)
                      Seconds = stopwatch.Elapsed.TotalSeconds
                      MoveChecks = Some step.MoveChecks
                      MoveMade = Some step.MoveMade
                      Error = None }
                | Error error ->
                    { Item = item
                      Repeat = repeat
                      Beat = ""
                      Ops = []
                      FirstOps = []
                      SlipDropped = []
                      Rejected = 0
                      Results = item.Labels |> List.map (fun label -> label, false)
                      Seconds = stopwatch.Elapsed.TotalSeconds
                      MoveChecks = None
                      MoveMade = None
                      Error = Some error }

            for label, ok in outcome.Results do
                log (sprintf "%s r%d %-22s %s" (if ok then "ok  " else "MISS") repeat label item.Input)

            return outcome
        })
    |> TaskSeq.toListAsync

/// A saved Resolver run rescored with this build's code, no model (#133): each item's dice and actions are rolled
/// again (`Mechanics.run`) and the saved kept answer's ops applied as the pipeline applies them (`Resolve.attempt`,
/// so this build's drops and code results count), then the labels scored. The page time is not saved, so it is taken
/// as a few moments; the side questions' changes are already in the saved ops. Outcomes with an error are kept as
/// they were. Returns each outcome with its rescored results.
let rescore (outcomes: Outcome list) =
    outcomes
    |> List.map (fun outcome ->
        match outcome.Error with
        | Some _ -> outcome
        | None ->
            let item = outcome.Item
            let world = worldOf item.Fixture
            let rng = Rng.fixedRolls item.Dice
            let mechanics, round, said, played = playedItem rng world item

            let context: Decide.Context =
                { Rng = rng
                  AttackedThisPage = mechanics.Attacked
                  // As the pipeline decides an exploration page (#244).
                  Denials =
                    Some
                        { Denials.ofPage world mechanics.Played with
                            Said = item.Input }
                  MayStopFighting = Set.empty
                  RoundPage = round.IsSome
                  // As the pipeline decides a first page of a chapter: the encounter budget (#134) with its allowance.
                  Budget = Decide.Budget.OneOver Encounter.defaultTier }

            let answer: Resolution =
                { Beat = outcome.Beat
                  Time = Moments 6
                  Ops = outcome.Ops
                  Reply = None
                  Illustration = { Shot = ""; Mood = "" }
                  Summary = "" }

            let applied = Resolve.attempt context world mechanics [] played said answer
            let all = mechanics.Events @ applied.Events
            let asked = outcome.FirstOps @ applied.Resolution.Ops

            { outcome with
                Rejected = applied.Rejected.Length
                Results = item.Labels |> List.map (fun label -> label, score label all applied.Events asked) })

let summarise (outcomes: Outcome list) =
    let flat = outcomes |> List.collect _.Results
    let ratio results = Stats.ratio (results |> List.filter snd |> List.length) (List.length results)
    let kind (label: string) = label.Split(':')[0]

    {| Accuracy = ratio flat
       ByLabel = flat |> List.groupBy (fst >> kind) |> List.map (fun (kind, results) -> kind, ratio results)
       Errors = outcomes |> List.filter _.Error.IsSome |> List.length
       RejectedOps = outcomes |> List.sumBy _.Rejected
       MedianSeconds = Stats.median (outcomes |> List.map _.Seconds) |}
