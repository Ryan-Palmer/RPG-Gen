// docs/design/aim.md section 4: the closed question and, on a clear yes, the line, for each of the 36 cuts, through the
// plot step's own calls. LM Studio with Gemma. From the repository root, after dotnet build RPGGen.slnx:
// dotnet fsi spikes/aim-469/run.fsx
#load "../refs.fsx"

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
let private calls = PlotStep.plotter (Shared.create http Llm.defaults)

let private cuts =
    [ for file in [ "set.tsv"; "set-later.tsv" ] do
          for line in File.ReadAllLines(Path.Combine(here, file)) do
              match line.Split '\t' with
              | [| card; run; scenario; seed; page |] -> {| Card = int card; Run = run; Scenario = scenario; Seed = seed; Page = int page |}
              | _ -> () ]

let private out = Path.Combine(here, "..", "..", ".run", "aim", "out.jsonl")
Directory.CreateDirectory(Path.GetDirectoryName out) |> ignore
File.WriteAllText(out, "")

for cut in cuts do
    let pages =
        match Images.readSet (Path.Combine(runs, cut.Run, "pages.jsonl")) with
        | Error error -> failwith error
        | Ok found ->
            found
            |> List.ofSeq
            |> List.pick (fun (scenario, seed, pages) ->
                if scenario = cut.Scenario && string seed = cut.Seed then Some(List.ofSeq pages) else None)
            |> List.filter (fun page -> page.Number <= cut.Page)

    let watch = Stopwatch.StartNew()

    let odds =
        (calls.Odds "aimcheck" AimPrompts.rule (AimPrompts.question pages None) CancellationToken.None).Result

    let due = Notebook.yes odds

    let written =
        if due then
            Some((calls.Aim.Value (AimPrompts.write pages None) CancellationToken.None).Result)
        else
            None

    let kept, why =
        match written with
        | None -> None, None
        | Some(Error error) -> None, Some $"failed: {error}"
        | Some(Ok line) ->
            match HeroAim.accept (PlayersView.seen pages "" (Evolve.ofPages pages)) line with
            | Ok line -> Some line, None
            | Error why -> None, Some $"refused ({why}): {line}"

    let row =
        {| Card = cut.Card
           Odds = [ for held in odds -> held |> Option.map (fun found -> found["YES"]) |> Option.toNullable ]
           Asked = due
           Line = Option.toObj kept
           Why = Option.toObj why
           Seconds = watch.Elapsed.TotalSeconds |}

    let text = JsonSerializer.Serialize row
    File.AppendAllText(out, text + "\n")
    printfn "%s" text
