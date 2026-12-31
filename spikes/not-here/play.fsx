// #622, #624: the saved pages that went wrong, played again by this build, with lines that must stay as they were. NEEDS THE GPU: only
// through .run/gpu.sh. dotnet fsi spikes/not-here/play.fsx <lines.json> <out folder> <times>
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `Line`: other words for that page, or "" for its own.
type Again = { Id: string; Run: string; Story: string; Page: int; Line: string }

let file, out, times = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], int fsi.CommandLineArgs[3]
let lines: Again list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
Directory.CreateDirectory out |> ignore
let engine = { Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults with Notebook = true }

for time in 1..times do
    for line in lines do
        try
            let root = Store.StoriesRoot(Path.Combine("I:/Repos/RPGGen/evals/runs", line.Run, "stories"))
            let story = Store.load root line.Story |> Result.defaultWith failwith
            let earlier, rest = story.Pages |> List.partition (fun page -> page.Number < line.Page)
            let input = if line.Line = "" then rest.Head.Input else line.Line
            let sent = { Shared.PlayerTurn.first input with Answering = true }

            match (Pipeline.turnOrAsk engine story.Header earlier sent ignore CancellationToken.None).Result with
            | Ok(Shared.Written page) ->
                File.WriteAllText(Path.Combine(out, $"{line.Id}-{time}.json"), Json.serialize page)
                let count key = page.Timings |> Map.tryFind key |> Option.defaultValue 0.0
                printfn "== %s %d: %s\n   ACTS %A\n   ROLLS %A\n   cast asked %.0f made %.0f" line.Id time input (page.Actions |> List.map _.Kind) page.Rolls (count "spellasked") (count "spellmade")
                printfn "   EVENTS %A\n   PAGE %s" page.Events page.Narration
            | other -> printfn "== %s %d: no page, %.300A" line.Id time other
        with error -> printfn "== %s %d: failed, %s" line.Id time error.Message
