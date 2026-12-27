// docs/design/event-given-once.md, read after the marks: the asked-for question (TruthStep.ask) on the 20 lines alone,
// with no actions and no answer, so not what the run itself got. Was mark G6: after a given page and its plot step (saved by run.fsx under
// .run/event-given/), the next turn with a line that asks for the lead (lines.json, by a writer who reads no prompt). The
// page names the next place, by its words. LM Studio with Gemma. dotnet fsi spikes/event-given-469/lead.fsx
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

let private here = __SOURCE_DIRECTORY__
let private runs = "I:/Repos/RPGGen/evals/runs"
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

let private engine =
    { Shared.create http Llm.defaults with
        Notebook = true }

let private cards =
    [ for item in JsonDocument.Parse(File.ReadAllText(Path.Combine(here, "set.json"))).RootElement.EnumerateArray() ->
          item.Clone() ]

let private rows =
    [ for line in File.ReadAllLines(Path.Combine(here, "out.jsonl")) do
          let row = JsonDocument.Parse(line).RootElement
          row.GetProperty("Card").GetInt32(), row.Clone() ]
    |> dict

// The place's name: what code added to the lead, else the cast name of the beat's place.
let private placeOf (world: World) (lead: string) =
    let arc = world.Arc.Value

    arc.Beats
    |> List.tryFind (fun beat -> lead.StartsWith(beat.Lead, StringComparison.Ordinal))
    |> Option.bind (fun beat ->
        beat.Needs
        |> List.tryPick (fun key ->
            StoryArc.tryCast key arc
            |> Option.filter (fun entry -> entry.Kind = CastPlace)
            |> Option.map _.Name))

let private names (page: string) (place: string) =
    let bare = if place.StartsWith "The " then place.Substring 4 else place
    page.Contains(bare, StringComparison.OrdinalIgnoreCase)


for line in File.ReadAllLines(Path.Combine(here, "lead.jsonl")) do
    let row = JsonDocument.Parse(line).RootElement
    let card = row.GetProperty("Card").GetInt32()
    let source = cards[card - 1]
    let text (name: string) = source.GetProperty(name).GetString()
    let number = source.GetProperty("Page").GetInt32()

    let all =
        match Images.readSet (Path.Combine(runs, text "Run", "pages.jsonl")) with
        | Error error -> failwithf "%A" error
        | Ok found ->
            found
            |> List.ofSeq
            |> List.pick (fun (scenario, seed, pages) ->
                if scenario = text "Scenario" && string seed = text "Seed" then Some(List.ofSeq pages) else None)

    let given =
        JsonSerializer.Deserialize<Page>(File.ReadAllText(Path.Combine(here, $"../../.run/event-given/{card}.json")), Json.options)

    let pages = (all |> List.filter (fun page -> page.Number <= number)) @ [ given ]
    let world = Evolve.ofPages pages
    let line =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(here, "lines.json"))).RootElement.EnumerateArray()
        |> Seq.find (fun item -> item.GetProperty("Card").GetInt32() = card)

    let said = line.GetProperty("Line").GetString()

    let asked, _ =
        (TruthStep.ask (Shared.askSecretOdds engine) world pages None [] said CancellationToken.None).Result

    printfn "%d named %b asked %b" card (row.GetProperty("Named").GetBoolean()) asked.IsSome
