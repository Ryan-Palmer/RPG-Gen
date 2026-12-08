/// The Resolver's labelled set (docs/evals.md): frozen worlds, fixed actions and forced dice, labels scored on
/// the ops the rules accepted (and, for `no-op:`, on everything the model asked for).
module RPGGen.Eval.ResolverSet

open System
open System.IO
open System.Text.Json
open System.Threading
open Microsoft.FSharp.Reflection
open RPGGen.Core
open RPGGen.Engine

type Item =
    { Fixture: string
      Input: string
      Actions: PlannedAction list
      Dice: int list
      Labels: string list }

type Outcome =
    { Item: Item
      Repeat: int
      Beat: string
      Ops: Op list
      FirstOps: Op list
      Rejected: int
      Results: (string * bool) list // label -> correct
      Seconds: float
      Error: string option }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for e in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let actions =
              match Json.deserialize<PlannedAction list> (e.GetProperty("actions").GetRawText()) with
              | Ok a -> a
              | Error err -> failwith $"resolver set actions: {err}"

          { Fixture = e.GetProperty("fixture").GetString() |> string
            Input = e.GetProperty("input").GetString() |> string
            Actions = actions
            Dice = [ for d in e.GetProperty("dice").EnumerateArray() -> d.GetInt32() ]
            Labels = [ for l in e.GetProperty("labels").EnumerateArray() -> l.GetString() |> string ] } ]

let private caseName (op: Op) =
    (fst (FSharpValue.GetUnionFields(op, typeof<Op>))).Name

let score (label: string) (all: Event list) (fromOps: Event list) (asked: Op list) =
    let ids (s: string) = s.Split('|') |> Set.ofArray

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
        fromOps |> List.exists (function Damaged(c, _, _, _, _) -> Id.character c = who | _ -> false)
    | [ "no-damage" ] -> not (fromOps |> List.exists _.IsDamaged)
    | [ "no-op"; case ] -> not (asked |> List.exists (fun op -> caseName op = case))
    | [ "xp" ] -> all |> List.exists _.IsXpGained
    | [ "no-xp" ] -> not (all |> List.exists _.IsXpGained)
    | [ "pay"; who ] -> all |> List.exists (function GoldChanged(c, cp) -> Id.character c = who && cp < 0 | _ -> false)
    | [ "carried"; who ] ->
        let wanted = ids who

        all
        |> List.exists (function
            | ItemCreated { Holder = HeldBy c } -> wanted.Contains(Id.character c)
            | ItemTransferred(_, HeldBy c) -> wanted.Contains(Id.character c)
            | _ -> false)
    | [ "subdued"; who ] ->
        all
        |> List.exists (function
            | AttitudeChanged(c, a) -> Id.character c = who && a <> Hostile
            | ConditionAdded(c, k, _) ->
                Id.character c = who && [ Frightened; Charmed; Restrained; Incapacitated; Unconscious ] |> List.contains k
            | _ -> false)
    | [ "quest" ] -> all |> List.exists _.IsQuestStarted
    | [ "quest-ended" ] ->
        all
        |> List.exists (function
            | QuestEnded(_, Completed _) -> true
            | _ -> false)
    | _ -> failwith $"unknown resolver label '{label}'"

let run (engine: Pipeline.Engine) (items: Item list) (repeats: int) (log: string -> unit) =
    task {
        let results = ResizeArray<Outcome>()

        for r in 1..repeats do
            for item in items do
                let w = Fixtures.world item.Fixture
                let rng = Rng.fixedRolls item.Dice
                let mech = Mechanics.run rng w item.Actions
                let sw = Diagnostics.Stopwatch.StartNew()

                let! result =
                    task {
                        try
                            return!
                                Pipeline.resolveStep engine w mech [] item.Input item.Actions rng ignore CancellationToken.None
                        with e ->
                            return Error e.Message
                    }

                let outcome =
                    match result with
                    | Ok res ->
                        let all = mech.Events @ res.Events
                        let asked = res.FirstOps @ res.Resolution.Ops

                        { Item = item
                          Repeat = r
                          Beat = res.Resolution.Beat
                          Ops = res.Resolution.Ops
                          FirstOps = res.FirstOps
                          Rejected = res.Rejected.Length
                          Results = item.Labels |> List.map (fun l -> l, score l all res.Events asked)
                          Seconds = sw.Elapsed.TotalSeconds
                          Error = None }
                    | Error e ->
                        { Item = item; Repeat = r; Beat = ""; Ops = []; FirstOps = []; Rejected = 0
                          Results = item.Labels |> List.map (fun l -> l, false)
                          Seconds = sw.Elapsed.TotalSeconds; Error = Some e }

                results.Add outcome

                for l, ok in outcome.Results do
                    log (sprintf "%s r%d %-22s %s" (if ok then "ok  " else "MISS") r l item.Input)

        return List.ofSeq results
    }

let summarise (outcomes: Outcome list) =
    let flat = outcomes |> List.collect (fun o -> o.Results |> List.map (fun (l, ok) -> l, ok))
    let ratio xs = Stats.ratio (xs |> List.filter snd |> List.length) (List.length xs)
    let kind (l: string) = l.Split(':')[0]

    {| Accuracy = ratio flat
       ByLabel = flat |> List.groupBy (fst >> kind) |> List.map (fun (k, xs) -> k, ratio xs)
       Errors = outcomes |> List.filter (fun o -> o.Error.IsSome) |> List.length
       RejectedOps = outcomes |> List.sumBy _.Rejected
       MedianSeconds = Stats.median (outcomes |> List.map _.Seconds) |}
