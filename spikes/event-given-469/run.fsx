// docs/design/event-given-once.md: down set.json the arrival's questions, then the next line as a real turn without and
// with the ready state, until 30 turns were given the event. Each given page then gets the plot step, which earns the
// lead; the page with it is saved under .run/event-given/ for lead.fsx. LM Studio with Gemma. From the repository root,
// after dotnet build RPGGen.slnx: dotnet fsi spikes/event-given-469/run.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private here = __SOURCE_DIRECTORY__
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

let private engine =
    { Shared.create http Llm.defaults with
        Notebook = true }

let private ct = CancellationToken.None

let private odds (agent: string) (rule: string) (question: string list -> string) =
    (Shared.yesNoOdds engine agent rule question ct).Result

let private shares (found: Map<string, float> option list) =
    [ for held in found -> held |> Option.map (fun map -> map["YES"]) |> Option.toNullable ]

let private read (file: string) =
    [ for item in JsonDocument.Parse(File.ReadAllText(Path.Combine(here, file))).RootElement.EnumerateArray() ->
          item.Clone() ]

// To go on where a job's time ran out: dotnet fsi run.fsx <next card> <turns given so far>. out.jsonl is added to.
let private from, had =
    match fsi.CommandLineArgs with
    | [| _; card; given |] -> int card, int given
    | _ -> 1, 0

// The turns.
let private calls: ArcStep.Calls =
    { Ask = fun agent rule question -> Threading.Tasks.Task.FromResult(Notebook.yes (odds agent rule question))
      Sure =
        fun agent rule question ->
            Threading.Tasks.Task.FromResult(Odds.allAtLeast 0.9 [ "YES"; "NO" ] "YES" (odds agent rule question))
      SureNot =
        fun agent rule question ->
            Threading.Tasks.Task.FromResult(Odds.allAtLeast 0.9 [ "YES"; "NO" ] "NO" (odds agent rule question))
      Writer = ArcStep.writer engine }

let private out = Path.Combine(here, "out.jsonl")

if from = 1 then
    File.WriteAllText(out, "")

let private play (header: StoryHeader) (pages: Page list) (line: string) =
    let watch = Stopwatch.StartNew()

    match (Pipeline.turn engine header pages line ignore ct).Result with
    | Ok page -> Ok(page, watch.Elapsed.TotalSeconds)
    | Error error -> Error $"%A{error}"

// Each job stops itself inside ten minutes and says where to go on from.
let private clock = Stopwatch.StartNew()

let rec private go (card: int) (given: int) (left: JsonElement list) =
    match left with
    | _ :: _ when given < 30 && clock.Elapsed.TotalSeconds > 500.0 -> printfn "RESUME %d %d" card given
    | item :: rest when given < 30 ->
        let text (name: string) = item.GetProperty(name).GetString()
        let number = item.GetProperty("Page").GetInt32()

        let all =
            match Images.readSet (Path.Combine(runs, text "Run", "pages.jsonl")) with
            | Error error -> failwithf "%A" error
            | Ok found ->
                found
                |> List.ofSeq
                |> List.pick (fun (scenario, seed, pages) ->
                    if scenario = text "Scenario" && string seed = text "Seed" then Some(List.ofSeq pages) else None)

        let story =
            Store.load
                (Store.StoriesRoot(Path.Combine(runs, text "Run", "stories")))
                $"""{text "Scenario"}-s{text "Seed"}"""

        let pages = all |> List.filter (fun page -> page.Number <= number)
        let line = (all |> List.find (fun page -> page.Number = number + 1)).Input
        let last = List.last pages

        match story with
        | Error error ->
            printfn "%d: no story: %A" card error
            go (card + 1) given rest
        | Ok story ->
            let asked = (ArcStep.arrival calls (Evolve.ofPages pages) last).Result

            match asked with
            | [ BeatDue _ ] ->
                let ready =
                    List.take (pages.Length - 1) pages
                    @ [ { last with
                            Arced = Some((last.Arced |> Option.defaultValue []) @ asked) } ]

                let beat = (StoryArc.dueOn (Evolve.ofPages ready) number).Value
                let place = (Evolve.ofPages ready).Locations[(Evolve.ofPages ready).PartyLocation].Name

                match play story.Header ready line with
                | Error error ->
                    File.AppendAllText(out, JsonSerializer.Serialize {| Card = card; Failed = error |} + "\n")
                    printfn "%d: FAILED %s" card error
                    go (card + 1) given rest
                | Ok(page, seconds) when page.Events |> List.exists _.IsBeatGiven ->
                    let head = play story.Header pages line

                    let stepped = (PlotStep.plotStep (PlotStep.plotter engine) (ready @ [ page ]) ct).Result

                    let plotted =
                        { page with
                            Plotted = stepped.Notebook
                            Arced = Some stepped.Arc }

                    let folder = Path.Combine(here, "../../.run/event-given")
                    Directory.CreateDirectory folder |> ignore

                    File.WriteAllText(
                        Path.Combine(folder, $"{card}.json"),
                        JsonSerializer.Serialize(plotted, Json.options)
                    )

                    // The beat whose lead the party now has, and its place.
                    let world = Evolve.ofPages (ready @ [ page ])
                    let next = StoryArc.nextFrom world beat

                    let lead =
                        next
                        |> Option.filter (fun other ->
                            (Notebook.waiting (Evolve.ofPages (ready @ [ plotted ]))) |> List.contains other.Lead)

                    let row =
                        {| Card = card
                           Line = line
                           Before = last.Narration
                           Place = place
                           What = beat.What
                           Lead = lead |> Option.map (fun other -> StoryArc.withPlace world other.Lead) |> Option.toObj
                           Company =
                            [ for person in Asked.company (PlayersView.world (ready @ [ page ]) world) -> person.Name ]
                           Beat = page.Beat
                           Summary = page.Summary
                           PlotProblem = stepped.Problem |> Option.toObj
                           New = page.Narration
                           NewSeconds = seconds
                           Head =
                            match head with
                            | Ok(page, _) -> page.Narration
                            | Error error -> $"FAILED {error}"
                           HeadSeconds =
                            match head with
                            | Ok(_, seconds) -> seconds
                            | Error _ -> 0.0 |}

                    File.AppendAllText(out, JsonSerializer.Serialize row + "\n")
                    printfn "%d: given %.1fs" card seconds
                    go (card + 1) (given + 1) rest
                | Ok _ ->
                    printfn "%d: due, waits" card
                    go (card + 1) given rest
            | [] ->
                printfn "%d: not there" card
                go (card + 1) given rest
            | _ ->
                printfn "%d: told already" card
                go (card + 1) given rest
    | _ -> printfn "%d turns given the event, %d places walked" given (card - 1)

go from had (read "set.json" |> List.skip (from - 1))
