// docs/design/event-at-place.md section 7: down set2.json, the two questions on each page, and the arrival call where
// both let it through, until 30 calls are made. LM Studio with Gemma. From the repository root, after
// dotnet build RPGGen.slnx: dotnet fsi spikes/event-469/run2.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private here = __SOURCE_DIRECTORY__
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults
let private calls = PlotStep.plotter engine
let private out = Path.Combine(here, "out2.jsonl")

// The run's threshold for "the page has them there" and "the page tells it already".
let private threshold = 0.9

let private yes (question: string list -> string) =
    let odds =
        (calls.Odds "eventcheck" ArcPrompts.pageRule question CancellationToken.None).Result

    Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds, odds

let private shares (odds: Map<string, float> option list) =
    [ for held in odds -> held |> Option.map (fun found -> found["YES"]) |> Option.toNullable ]

let private pagesOf (run: string) (scenario: string) (seed: string) (number: int) =
    match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok found ->
        found
        |> List.ofSeq
        |> List.pick (fun (name, storySeed, pages) ->
            if name = scenario && string storySeed = seed then Some(List.ofSeq pages) else None)
        |> List.filter (fun page -> page.Number <= number)

let private write (prompt: string) =
    Llm.stream engine.Narrator prompt CancellationToken.None
    |> TaskSeq.fold
        (fun (parts: string) item ->
            match item with
            | Llm.Delta(delta, _) -> parts + delta
            | _ -> parts)
        ""
    |> fun task -> task.Result

let private cards =
    [ for card in JsonDocument.Parse(File.ReadAllText(Path.Combine(here, "set2.json"))).RootElement.EnumerateArray() ->
          card.Clone() ]

let rec private ask (made: int) (left: JsonElement list) =
    match left with
    | card :: rest when made < 30 ->
        let text (name: string) = card.GetProperty(name).GetString()
        let pages = pagesOf (text "Run") (text "Scenario") (text "Seed") (card.GetProperty("Page").GetInt32())
        let page = List.last pages
        let watch = Stopwatch.StartNew()
        let there, thereOdds = yes (ArcPrompts.thereQuestion (text "Place") page.Input page.Narration)
        let told, toldOdds = yes (ArcPrompts.toldQuestion (text "What") page.Input page.Narration)
        let asked = watch.Elapsed.TotalSeconds
        let called = there && not told

        let paragraph =
            if called then
                let seen = PlayersView.seen pages "" (Evolve.ofPages pages)

                let prompt =
                    ArcPrompts.arrivalUser
                        (Slice.narratorsState false seen pages)
                        page.Narration
                        (text "Place")
                        (text "What")
                        (Option.ofObj (text "Next"))

                (write prompt).Trim()
            else
                null

        let row =
            {| Card = card.GetProperty("Card").GetInt32()
               There = shares thereOdds
               Told = shares toldOdds
               Called = called
               Paragraph = paragraph
               Asked = asked
               Seconds = watch.Elapsed.TotalSeconds |}

        File.AppendAllText(out, JsonSerializer.Serialize row + "\n")
        printfn "%d there %b told %b %.1fs" row.Card there told row.Seconds
        ask (if called then made + 1 else made) rest
    | _ -> printfn "%d calls made" made

File.WriteAllText(out, "")
ask 0 cards
