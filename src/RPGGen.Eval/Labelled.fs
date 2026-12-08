/// The Interpreter's labelled set (docs/evals.md): frozen worlds, one input each, scored against a label.
module RPGGen.Eval.Labelled

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Item = { Fixture: string; Input: string; Label: string }

type Outcome =
    { Item: Item
      Repeat: int
      Actions: PlannedAction list
      Rolls: RollResult list
      Correct: bool
      Seconds: float
      Error: string option }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for e in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Fixture = e.GetProperty("fixture").GetString() |> string
            Input = e.GetProperty("input").GetString() |> string
            Label = e.GetProperty("label").GetString() |> string } ]

let labelClass (label: string) = label.Split(':')[0]

let private rolls (a: PlannedAction) =
    match a.Kind with
    | Check _
    | Contest _
    | Attack _ -> true
    | _ -> false

let private checkNames =
    function
    | SkillCheck s -> [ string s ]
    | AbilityCheck a
    | SavingThrow a -> [ string a ]

let private usedChecks (a: PlannedAction) =
    match a.Kind with
    | Check(_, k, _, _) -> checkNames k
    | Contest(k, _, _) -> checkNames k
    | _ -> []

/// The Interpreter or the rules refused some action.
let refused (actions: PlannedAction list) (results: RollResult list) =
    actions |> List.exists (fun a -> a.Kind.IsImpossible)
    || results |> List.exists (function Refused _ -> true | _ -> false)

/// Score one interpretation against its label. Mechanics run too, so refusals by the rules count.
/// A no-roll item must also not be refused (8 Dec: a refusal has no roll, and used to score as right).
let score (label: string) (actions: PlannedAction list) (results: RollResult list) =
    let refused = refused actions results

    match label.Split(':') |> Array.toList with
    | [ "no-roll" ] -> not (actions |> List.exists rolls) && not refused
    | [ "roll" ] -> actions |> List.exists rolls
    | [ "rest" ] -> actions |> List.exists (fun a -> a.Kind.IsTakeRest)
    // 8 Dec: the kind matters (a night's sleep as a short rest restores almost nothing), and mixed kinds on one
    // page are wrong because only the first rest is applied.
    | [ "rest"; kind ] ->
        let rests =
            actions
            |> List.choose (fun a ->
                match a.Kind with
                | TakeRest k -> Some k
                | _ -> None)

        let wanted =
            match kind with
            | "long" -> LongRest
            | "short" -> ShortRest
            | other -> failwith $"unknown rest kind '{other}'"

        not rests.IsEmpty && rests |> List.forall ((=) wanted)
    | [ "no-rest" ] -> not (actions |> List.exists (fun a -> a.Kind.IsTakeRest)) && not refused
    | [ "refuse" ] -> refused
    | [ "skill"; names ] ->
        let wanted = names.Split('|') |> Set.ofArray
        actions |> List.exists (fun a -> usedChecks a |> List.exists wanted.Contains)
    | [ "attack"; target ] ->
        results
        |> List.exists (function
            | Attacked(_, t, _, _, _, _, _, _) -> Id.character t = target
            | _ -> false)
    | _ -> failwith $"unknown label '{label}'"

let run (engine: Pipeline.Engine) (items: Item list) (repeats: int) (log: string -> unit) =
    task {
        let results = ResizeArray<Outcome>()

        for r in 1..repeats do
            for item in items do
                let w = Fixtures.world item.Fixture
                let slice = Prompts.stateSlice w []
                let sw = Diagnostics.Stopwatch.StartNew()

                let! outcome =
                    task {
                        try
                            let! result, _, _ = Pipeline.interpret engine w slice item.Input CancellationToken.None

                            match result with
                            | Ok actions ->
                                let mech = Mechanics.run (Rng.seeded 11UL) w actions

                                return
                                    { Item = item
                                      Repeat = r
                                      Actions = actions
                                      Rolls = mech.Rolls
                                      Correct = score item.Label actions mech.Rolls
                                      Seconds = sw.Elapsed.TotalSeconds
                                      Error = None }
                            | Error e ->
                                return
                                    { Item = item; Repeat = r; Actions = []; Rolls = []; Correct = false
                                      Seconds = sw.Elapsed.TotalSeconds; Error = Some e }
                        with e ->
                            return
                                { Item = item; Repeat = r; Actions = []; Rolls = []; Correct = false
                                  Seconds = sw.Elapsed.TotalSeconds; Error = Some e.Message }
                    }

                results.Add outcome
                log (sprintf "%s r%d %-8s %s" (if outcome.Correct then "ok  " else "MISS") r item.Label item.Input)

        return List.ofSeq results
    }

/// Rates by label class and the two roll errors the advisor asked for separately.
let summarise (outcomes: Outcome list) =
    let correct (xs: Outcome list) =
        Stats.ratio (xs |> List.filter _.Correct |> List.length) xs.Length

    let byClass =
        outcomes |> List.groupBy (fun o -> labelClass o.Item.Label) |> List.map (fun (k, xs) -> k, correct xs)

    let rollish = outcomes |> List.filter (fun o -> [ "roll"; "skill"; "attack" ] |> List.contains (labelClass o.Item.Label))
    let missedRoll = rollish |> List.filter (fun o -> not (o.Actions |> List.exists rolls))
    let noRoll = outcomes |> List.filter (fun o -> o.Item.Label = "no-roll")
    let falseRoll = noRoll |> List.filter (fun o -> o.Actions |> List.exists rolls)
    let notRefuse = outcomes |> List.filter (fun o -> o.Item.Label <> "refuse")
    let falseRefusal = notRefuse |> List.filter (fun o -> refused o.Actions o.Rolls)

    // Items whose answer changed between repeats.
    let unstable =
        outcomes
        |> List.groupBy (fun o -> o.Item.Input)
        |> List.filter (fun (_, xs) -> xs |> List.map _.Correct |> List.distinct |> List.length > 1)
        |> List.length

    {| Accuracy = correct outcomes
       ByClass = byClass
       MissedRoll = Stats.ratio missedRoll.Length rollish.Length
       FalseRoll = Stats.ratio falseRoll.Length noRoll.Length
       FalseRefusal = Stats.ratio falseRefusal.Length notRefuse.Length
       Errors = outcomes |> List.filter (fun o -> o.Error.IsSome) |> List.length
       UnstableItems = unstable
       MedianSeconds = Stats.median (outcomes |> List.map _.Seconds) |}
