// #223 (docs/design/sequel-books.md §9, "The magic rule"): a sequel's plan with and without the world's rule of magic in the
// planning requests, after eight saved books. Each arm is the app's own: the questions, the picks, the places and the
// spine with its checks; no act in detail and no page. The books are closed by hand. Writes evals/runs/<stamp>-<label>/:
// blind.txt (for the reader), key.txt (which plan is which, and what code picked), settings.json. Model: Gemma.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/sequel-books-223/plans.fsx <label, or dry> <run folder>/<scenario>/<seed> ...
#load "../refs.fsx"

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let label, stories =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | label :: stories when not stories.IsEmpty -> label, stories
    | _ -> failwith "usage: plans.fsx <label, or dry> <run folder>/<scenario>/<seed> ..."

let wanted (result: Result<'T, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let bookOf (story: string) =
    let parts = story.Replace('\\', '/').Split '/'
    let scenario, seed = parts[parts.Length - 2], int parts[parts.Length - 1]
    let folder = String.Join("/", Array.take (parts.Length - 2) parts)

    let _, _, pages =
        Images.readSet (Path.Combine(folder, "pages.jsonl"))
        |> wanted
        |> List.find (fun (name, number, _) -> name = scenario && number = seed)

    let last = List.last pages
    let closing = Some(Option.defaultValue [] last.Arced @ [ BookClosed last.Number ])
    let closed = List.take (pages.Length - 1) pages @ [ { last with Arced = closing } ]
    Sequel.ofBook (Evolve.ofPages closed).Bible.Title closed |> wanted

/// The request as it was before: the rule of magic after the tone.
let withMagic (sequel: Sequel.Sequel) =
    let bible = sequel.World.Bible

    { sequel with
        World =
            { sequel.World with
                Bible =
                    { bible with
                        Tone = $"{bible.Tone}. Magic: {bible.Magic}" } } }

let story (throughline: string) (ending: string) (situation: string) (acts: Act list) =
    [ $"Throughline: {throughline}"
      $"Ending question: {ending}"
      $"Opening situation: {situation}"
      for act in acts do
          $"Act {act.Number}: {act.Question} Front: {act.Front.Name}. Wants: {act.Front.Wants}" ]

let ofArc (arc: Arc) =
    [ yield! story arc.Throughline arc.Ending arc.Opening.Situation arc.Acts
      yield! arc.Beats |> List.map (fun beat -> $"Key event: {beat.What}")
      yield! arc.Cast |> List.map (fun entry -> $"Cast: {entry.Name}. {entry.Role}") ]

let books = stories |> List.map (fun story -> story, bookOf story)

if label = "dry" then
    for name, sequel in books do
        let picks = Sequel.pick 1UL [] sequel
        let world = (Sequel.startingAt (Sequel.wayside sequel) sequel).World
        let line (world: World) = (ArcPrompts.sequelAbout picks world).Split('\n')[0]
        printfn "%s\n  without: %s\n  with:    %s" name (line world) (line (withMagic (Sequel.startingAt (Sequel.wayside sequel) sequel)).World)
else
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded mode))
    let write (file: string) (lines: string list) = File.AppendAllLines(Path.Combine(folder, file), lines)
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let writer = ArcStep.writer (Shared.create http Llm.defaults)
    let said = ConcurrentQueue<string>()

    use listener =
        new ActivityListener(
            ShouldListenTo = (fun source -> source.Name = Telemetry.sourceName),
            Sample = SampleActivity<ActivityContext>(fun _ -> ActivitySamplingResult.AllDataAndRecorded),
            ActivityStopped =
                Action<Activity>(fun activity ->
                    for tag in [ "rpggen.old_threats"; "rpggen.picks"; "rpggen.place_problem" ] do
                        match activity.GetTagItem tag with
                        | null -> ()
                        | value -> said.Enqueue $"    {tag}: {value}")
        )

    ActivitySource.AddActivityListener listener

    // The shape alone: act 1's beats are not asked for.
    let shapeOnly =
        { writer with
            Detail = fun _ _ -> Task.FromResult(Error "not asked for") }

    let plan (seed: uint64) (carried: Sequel.Sequel) =
        task {
            let! picks, sequel = ArcStep.beginSequel shapeOnly seed carried CancellationToken.None
            let held = ArcStep.holding picks sequel shapeOnly
            let about = ArcPrompts.sequelAbout picks sequel.World
            let start = sequel.World.PartyLocation
            let! drafted = ArcStep.draftWith (Some about) held sequel.World [] start 0 CancellationToken.None

            return
                drafted
                |> Result.map (fun (events, _) -> (Evolve.fold sequel.World events).Arc.Value |> ofArc)
        }

    for index, (name, carried) in List.indexed books do
        let number = index + 1
        (ModelGuard.ensure (ModelGuard.live mode) $"before {name}").GetAwaiter().GetResult()
        let random = Random(2230 + number)
        let seed = uint64 (random.NextInt64())
        let bible = carried.World.Bible

        write
            "blind.txt"
            [ $"######## BOOK {number}: THE FIRST BOOK"
              $"The world: {bible.Genre}. Magic: {bible.Magic}. Never: {bible.Limits}."
              yield! story carried.Finished.Throughline carried.Finished.Ending carried.Finished.Opening.Situation carried.Finished.Acts
              "" ]

        let arms = [ "without", carried; "with", withMagic carried ]

        for place, (arm, sequel) in List.indexed (if random.Next 2 = 0 then arms else List.rev arms) do
            said.Clear()
            let clock = Stopwatch.StartNew()
            let plan = (plan seed sequel).GetAwaiter().GetResult()
            write "key.txt" [ $"{number}.{place + 1} {arm} {name} %.1f{clock.Elapsed.TotalSeconds} s"; yield! said ]

            match plan with
            | Ok lines -> write "blind.txt" [ $"---- PLAN {number}.{place + 1}"; yield! lines; "" ]
            | Error problem ->
                write "blind.txt" [ $"---- PLAN {number}.{place + 1}"; "(no plan)"; "" ]
                write "key.txt" [ $"    NO PLAN: {problem}" ]

        printfn "%d done %s" number (DateTime.Now.ToString "HH:mm:ss")

    printfn "written: %s" folder
