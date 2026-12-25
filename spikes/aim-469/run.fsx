// docs/design/aim.md section 4: the closed question and, on a clear yes, the line, page by page up to each cut, through the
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
    [ // With `gate` after the script's name, the gate's cuts (section 6).
      let files =
          if Array.contains "gate" (Environment.GetCommandLineArgs()) then
              [ "set-gate.tsv" ]
          else
              [ "set.tsv"; "set-later.tsv" ]

      for file in files do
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

    // As play asks: after each page, until a line is kept. `asked` and `refused` count over those pages.
    let rec upTo (number: int) (asked: int) (refused: string list) =
        if number > cut.Page then
            None, None, asked, refused
        else
            let held = pages |> List.filter (fun page -> page.Number <= number)

            // Never after a round page, as in the plot step.
            if (List.last held).Round.IsSome then
                upTo (number + 1) asked refused
            else
                let odds =
                    (calls.Odds "aimcheck" AimPrompts.rule (AimPrompts.question held None) CancellationToken.None).Result

                if not (Notebook.yes odds) then
                    upTo (number + 1) asked refused
                else
                    match (calls.Aim.Value (AimPrompts.write held None) CancellationToken.None).Result with
                    | Error error -> upTo (number + 1) (asked + 1) (refused @ [ $"failed: {error}" ])
                    | Ok line ->
                        match HeroAim.accept (PlayersView.seen held "" (Evolve.ofPages held)) line with
                        | Ok line -> Some line, Some number, asked + 1, refused
                        | Error why -> upTo (number + 1) (asked + 1) (refused @ [ $"refused ({why}): {line}" ])

    let kept, keptOn, asked, refused = upTo 0 0 []

    let row =
        {| Card = cut.Card
           Line = Option.toObj kept
           Page = Option.toNullable keptOn
           Asked = asked
           Refused = refused
           Seconds = watch.Elapsed.TotalSeconds |}

    let text = JsonSerializer.Serialize row
    File.AppendAllText(out, text + "\n")
    printfn "%s" text
