// #327: asks Gemma of each judged, rolled plan whether it holds together (docs/design/world-first.md section 16). Two wordings,
// each in both orders. It does not know the readers' verdicts; check-score.fsx does.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/world-first-327/check-ask.fsx <runs folder> <dry | run>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Draft = { World: string; Repeat: int; Arm: string; Arc: Arc option }
type Answer = { Run: string; World: string; Repeat: int; Wording: string; No: float option }

let runs = fsi.CommandLineArgs[1]

let plans =
    [ for run in [ "20261223-185618-327-run1"; "20261224-002334-327-tune/judged"; "20261224-183022-327-places-gate" ] do
          for line in File.ReadAllLines(Path.Combine(runs, run, "drafts.jsonl")) do
              let draft = Json.deserialize<Draft> line |> Result.defaultWith failwith
              match draft.Arc with
              | Some arc when (draft.Arm = "S" || draft.Arm = "P") && not (draft.World.StartsWith "t-") -> run, draft, arc
              | _ -> () ]

/// What the readers saw of a plan (marks2.fsx), with its names.
let linesOf (arc: Arc) =
    let name (key: CastKey) =
        arc.Cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "nobody"
    [ $"Throughline: {arc.Throughline}"
      $"Ending question: {arc.Ending}"
      $"Opening: {arc.Opening.Situation}"
      for act in arc.Acts do
          let owner = act.Front.Owner |> Option.map name |> Option.defaultValue "nobody"
          $"Act {act.Number}: {act.Question} Danger: {act.Front.Name}, owned by {owner}. Wants: {act.Front.Wants}"
          for beat in arc.Beats |> List.filter (fun beat -> beat.Act = act.Number && beat.Turn) do
              $"  Turning point: {beat.What}"
      for entry in arc.Cast do
          let wants = entry.Wants |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""
          $"Cast: {entry.Name}: {entry.Role}{wants}" ]

let rule = "You check the plan of a story in three acts. Judge only the words given, strictly by the question."

/// The question, and what each answer means.
let wordings =
    [ "1-settles",
      ("Does the last act settle the trouble that the first act began?",
       Map
           [ "YES", "act 3 is about the same trouble as act 1, or about what came of it"
             "NO", "act 3 is about another danger, which the trouble of act 1 did not bring about" ])
      "2-one-story",
      ("Are the three acts one story?",
       Map
           [ "YES", "each act follows from the one before it, and the people and dangers belong together"
             "NO", "an act brings in a danger or a matter that has nothing to do with the others, or something contradicts itself" ]) ]

let question (arc: Arc) (asked: string, meanings: Map<string, string>) (order: string list) =
    [ yield "THE PLAN:"
      yield! linesOf arc
      yield ""
      yield asked
      yield! order |> List.map (fun word -> $"{word}: {meanings[word]}")
      yield $"""Answer with one word: {String.Join(", ", order)}.""" ]
    |> String.concat "\n"

AnswerWords.check [ "YES"; "NO" ]
printfn $"{plans.Length} plans, {plans.Length * wordings.Length * 2} calls"

if fsi.CommandLineArgs[2] = "dry" then
    let _, _, arc = plans |> List.last
    for _, wording in wordings do printfn "\n%s" (question arc wording [ "YES"; "NO" ])
else
    let live = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let folder = Path.Combine(runs, RunsRoot.runId "327-check")
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded live))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let clock = Diagnostics.Stopwatch.StartNew()
    for index, (run, draft, arc) in List.indexed plans do
        if index % 24 = 0 then (ModelGuard.ensure (ModelGuard.live live) $"before plan {index}").GetAwaiter().GetResult()
        for key, wording in wordings do
            let shares =
                [ for order in [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ] do
                      let odds, _ = (Llm.firstWordOdds http Llm.defaults "plancheck" rule (question arc wording order) order CancellationToken.None).GetAwaiter().GetResult()
                      odds
                      |> Option.bind (fun odds ->
                          let share word = odds |> Map.tryFind word |> Option.defaultValue 0.0
                          let both = share "YES" + share "NO"
                          if both > 0.0 then Some(share "NO" / both) else None) ]
            let no = if List.forall Option.isSome shares then Some(shares |> List.choose id |> List.average) else None
            File.AppendAllText(Path.Combine(folder, "answers.jsonl"), Json.serialize { Run = run; World = draft.World; Repeat = draft.Repeat; Wording = key; No = no } + "\n")
    printfn $"written: {folder}, {clock.Elapsed.TotalSeconds:F0} s"
