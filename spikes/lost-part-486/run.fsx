// Asks the step about the cases, as play does (PartStep's own calls): dotnet fsi run.fsx b|c <label>. Needs Gemma (eval mode).
// Writes .run/lost-part/<label>/<case>.json (the story's secrets are in it: never committed) and prints counts only.
#load "cases.fsx"
open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open Cases

let set, label = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let cases = if set = "b" then saved () else planted ()
let folder = Path.Combine(__SOURCE_DIRECTORY__, "../../.run/lost-part", label)
Directory.CreateDirectory folder |> ignore
let live = (RPGGen.Eval.ModelGuard.detect "before the run").GetAwaiter().GetResult()
let commit = Process.Start(ProcessStartInfo("git", "rev-parse HEAD", RedirectStandardOutput = true, UseShellExecute = false, WorkingDirectory = __SOURCE_DIRECTORY__)).StandardOutput.ReadToEnd().Trim()
File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (RPGGen.Eval.ModelGuard.recorded live))
File.WriteAllText(Path.Combine(folder, "commit.txt"), commit)
printfn "build %s" commit
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults
let real = PartStep.calls engine
let writer = ArcStep.writer engine
let watch = Stopwatch.StartNew()

for case in cases do
    let answers, drafts = Collections.Concurrent.ConcurrentQueue(), Collections.Concurrent.ConcurrentQueue()
    let noted: PartStep.Calls =
        { Choose = fun question words ct -> task {
            let! odds = real.Choose question words ct
            answers.Enqueue(question, odds)
            return odds }
          Write = fun prompt ct -> task {
            let! draft = real.Write prompt ct
            drafts.Enqueue(prompt, draft)
            return draft } }
    let started = watch.Elapsed
    let events, problem = (PartStep.step noted writer case.Pages CancellationToken.None).GetAwaiter().GetResult()
    let made = events |> List.tryPick (function PartMoved(_, _, _, beat, cast) -> beat |> Option.map (fun beat -> beat, cast) | _ -> None)
    let beat, _, gone = (LostPart.wanted case.Pages).Value
    let list = LostPart.carriers case.Pages beat
    let json = Text.Json.JsonSerializer.Serialize({| Id = case.Id; Seldom = case.Seldom; Creature = case.Creature; Old = beat; Gone = gone; Carriers = list; Answers = List.ofSeq answers; Drafts = List.ofSeq drafts; Events = events; Problem = problem |}, Json.options)
    File.WriteAllText(Path.Combine(folder, $"{case.Id}.json"), json)
    let kind = if list.IsEmpty then "no list" elif made.IsSome then "kept" elif drafts.IsEmpty then "none chosen" else "refused"
    printfn "%s %s, drafts %d, %.1f s" case.Id kind drafts.Count (watch.Elapsed - started).TotalSeconds
printfn "%d cases, %.0f s" cases.Length watch.Elapsed.TotalSeconds
