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
    { Fixture: string
      Input: string
      Actions: PlannedAction list
      Dice: int list
      Labels: string list }

type Outcome =
    {
        Item: Item
        Repeat: int
        Beat: string
        Ops: Op list
        FirstOps: Op list
        SlipDropped: Op list // bludgeoning Damage the slip check dropped (Resolve.Resolved.SlipDropped)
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
    | Some other -> Error $"unknown set '{other}' (use confirm or falls, or no --set for the main set)"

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
            Labels = [ for label in entry.GetProperty("labels").EnumerateArray() -> label.GetString() |> string ] } ]

let private caseName (op: Op) = (fst (FSharpValue.GetUnionFields(op, typeof<Op>))).Name

let score (label: string) (all: Event list) (fromOps: Event list) (asked: Op list) =
    let ids (names: string) = names.Split('|') |> Set.ofArray

    match label.Split(':') |> Array.toList with
    | [ "create"; "item" ] -> all |> List.exists _.IsItemCreated
    | [ "create"; "character" ] -> all |> List.exists _.IsCharacterCreated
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
    | [ "no-op"; case ] -> not (asked |> List.exists (fun op -> caseName op = case))
    | [ "xp" ] -> all |> List.exists _.IsXpGained
    | [ "no-xp" ] -> not (all |> List.exists _.IsXpGained)
    | [ "pay"; who ] ->
        all
        |> List.exists (function
            | GoldChanged(character, copper) -> Id.character character = who && copper < 0
            | _ -> false)
    | [ "carried"; who ] ->
        let wanted = ids who

        all
        |> List.exists (function
            | ItemCreated { Holder = HeldBy character } -> wanted.Contains(Id.character character)
            | ItemTransferred(_, HeldBy character) -> wanted.Contains(Id.character character)
            | _ -> false)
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
            let world = Fixtures.world item.Fixture
            let rng = Rng.fixedRolls item.Dice
            let mechanics = Mechanics.run rng world item.Actions
            let stopwatch = Diagnostics.Stopwatch.StartNew()

            let! resolved =
                task {
                    try
                        return!
                            Resolve.resolveStep
                                engine
                                world
                                mechanics
                                []
                                item.Input
                                item.Actions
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
                      SlipDropped = step.SlipDropped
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

/// A code net the rescore can switch off (#260): `Rulings.fixPrices`, or a branch of the page-denial guard.
type Net =
    | FixPrices
    | Denial of Denials.Branch

/// The nets by the names `--without` takes.
let nets =
    [ "fixPrices", FixPrices
      "coin", Denial Denials.CoinGain
      "treasure", Denial Denials.TreasureGain
      "payment", Denial Denials.PromisePayment
      "promise", Denial Denials.PuppetPromise ]

let netNamed (name: string) =
    match nets |> List.tryFind (fst >> (=) name) with
    | Some(_, net) -> Ok net
    | None -> Error $"""unknown net '{name}' (use {nets |> List.map fst |> String.concat ", "})"""

/// One saved answer's ops applied to its item as the pipeline applies them (`Resolve.attemptPricing`), with `net` off
/// if given; the attempt and the item's labels scored on it.
let private replay (net: Net option) (outcome: Outcome) (ops: Op list) =
    let item = outcome.Item
    let world = Fixtures.world item.Fixture
    let rng = Rng.fixedRolls item.Dice
    let mechanics = Mechanics.run rng world item.Actions

    let off =
        match net with
        | Some(Denial branch) -> Set.singleton branch
        | _ -> Set.empty

    let context: Decide.Context =
        { Rng = rng
          AttackedThisPage = mechanics.Attacked
          // As the pipeline decides an exploration page (#244).
          Denials =
            Some
                { Denials.ofPage world mechanics.Played with
                    Off = off }
          MayStopFighting = Set.empty
          RoundPage = false
          // As the pipeline decides a first page of a chapter: the encounter budget (#134) with its allowance.
          Budget = Decide.Budget.OneOver Encounter.defaultTier }

    let answer: Resolution =
        { Beat = outcome.Beat
          Time = Moments 6
          Ops = ops
          Illustration = { Shot = ""; Mood = "" }
          Summary = "" }

    let applied = Resolve.attemptPricing (net <> Some FixPrices) context world mechanics item.Input answer
    let all = mechanics.Events @ applied.Events
    let asked = outcome.FirstOps @ applied.Resolution.Ops
    applied, item.Labels |> List.map (fun label -> label, score label all applied.Events asked)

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
            let applied, results = replay None outcome outcome.Ops

            { outcome with
                Rejected = applied.Rejected.Length
                Results = results })

/// One first answer replayed with every net on and with one net off (#260).
type Ablated =
    {
        Outcome: Outcome
        On: (string * bool) list
        Off: (string * bool) list
        /// The net changed the answer: its accepted ops or its rejections differ between the two replays.
        Fired: bool
        /// The ops each replay accepted and the other did not (the net's work), as (on, off).
        Changed: Op list * Op list
    }

/// A saved run's first answers (`FirstOps`: as the model gave them, before the code drops; the kept answer's ops are
/// after them, so a net that rewrites ops cannot be switched off there) replayed with every net on and with `net` off
/// (#260). The replay is deterministic, so any difference is the net's. Outcomes with an error are left out.
let ablate (net: Net) (outcomes: Outcome list) =
    outcomes
    |> List.filter _.Error.IsNone
    |> List.map (fun outcome ->
        let on, onResults = replay None outcome outcome.FirstOps
        let off, offResults = replay (Some net) outcome outcome.FirstOps
        let kept (attempt: Resolve.Attempt) = attempt.Accepted |> List.map fst
        let only (one: Op list) (other: Op list) = one |> List.filter (fun op -> not (List.contains op other))

        { Outcome = outcome
          On = onResults
          Off = offResults
          Fired = kept on <> kept off || on.Rejected <> off.Rejected
          Changed = only (kept on) (kept off), only (kept off) (kept on) })

let summarise (outcomes: Outcome list) =
    let flat = outcomes |> List.collect _.Results
    let ratio results = Stats.ratio (results |> List.filter snd |> List.length) (List.length results)
    let kind (label: string) = label.Split(':')[0]

    {| Accuracy = ratio flat
       ByLabel = flat |> List.groupBy (fst >> kind) |> List.map (fun (kind, results) -> kind, ratio results)
       Errors = outcomes |> List.filter _.Error.IsSome |> List.length
       RejectedOps = outcomes |> List.sumBy _.Rejected
       MedianSeconds = Stats.median (outcomes |> List.map _.Seconds) |}
