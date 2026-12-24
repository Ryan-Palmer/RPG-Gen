// #400, section 6: the call that tells a sentence again, asked of the told blows a blind reader called true on saved pages
// (Gemma; one call each). The page is not played: only the call, the swap and its refusals are looked at.
//   dotnet fsi spikes/round-pages-400/mendprobe.fsx <key.tsv> <sheet.tsv> <out file>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "turns.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ key; sheet; out ] ->
    let answers = File.ReadAllLines sheet |> Array.map _.Split('\t') |> Array.map (fun row -> row[0], row[1]) |> Map.ofArray
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
    let engine = Shared.create http Llm.defaults

    let pageOf (run: string) scenario seed number =
        Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl"))
        |> Result.defaultValue []
        |> List.pick (fun (name, its, pages) ->
            if name = scenario && string its = seed then
                let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                let index = pages |> List.findIndex (fun (page: Page) -> string page.Number = number)
                Some(worlds[index], pages[index], worlds[index + 1])
            else
                None)

    let ask (prompt: string) =
        Llm.stream engine.Narrator prompt CancellationToken.None
        |> TaskSeq.toListAsync
        |> _.GetAwaiter().GetResult()
        |> List.choose (function
            | Llm.Delta(text, _) -> Some text
            | _ -> None)
        |> String.concat ""

    /// That person's line, from their saved orders and dice.
    let lineOf (before: World) (page: Page) who =
        let own =
            page.Rolls
            |> List.filter (function
                | Checked(_, SavingThrow _, _, _, _) -> false
                | Checked(actor, _, _, _, _)
                | Contested(actor, _, _, _, _)
                | Refused(actor, _)
                | Skipped(actor, _)
                | Closed(actor, _, _)
                | Unrolled actor -> actor = who
                | _ -> false)

        let acts: RoundAct list =
            match page.Actions |> List.filter (fun act -> act.Actor = who) with
            | [] -> [ { Order = None; Rolls = own; Events = [] } ]
            | orders -> orders |> List.mapi (fun index order -> { Order = Some order; Rolls = (if index = 0 then own else []); Events = [] })

        RoundBeat.lineOf
            before
            { World = before
              Rolls = own
              Events = []
              Fallbacks = []
              Added = []
              Demanded = []
              Opening = []
              Turns = [ { Who = who; Acts = acts } ]
              Ending = { Order = None; Rolls = []; Events = [] } }
            who

    let clock = Diagnostics.Stopwatch.StartNew()

    let told =
        File.ReadAllLines key
        |> Array.toList
        |> List.map _.Split('\t')
        |> List.filter (fun row -> row[1] = "True" && answers[row[0]] = "yes")
        |> List.map (fun row ->
            let before, page, after = pageOf row[2] row[3] row[4] row[5]

            let round: Mending.Round =
                { Before = before
                  After = after
                  Fight = before.Combat |> Option.orElse after.Combat |> Option.get
                  Rolls = page.Rolls
                  Actions = page.Actions
                  Events = page.Events }

            match Mending.fault round page.Narration with
            | Some(Ok fault) ->
                let line = lineOf before page fault.Blow.Who
                let fresh = ask (RoundBeat.mendUser page.Narration fault.Sentence (Slice.name before fault.Blow.Who) line)

                let verdict =
                    match Mending.swap round line page.Narration fault fresh with
                    | Ok _ -> "swapped"
                    | Error why -> $"refused: {why}"

                verdict, $"{row[0]} {verdict}\n  line: {line}\n  old: {fault.Sentence}\n  new: {fresh}\n"
            | other -> "no sentence", $"{row[0]} %A{other}\n")

    File.WriteAllLines(out, told |> List.map snd)
    told |> List.countBy fst |> List.iter (printfn "%A")
    printfn "%.1f s for %d" clock.Elapsed.TotalSeconds told.Length
| _ -> printfn "usage: mendprobe.fsx <key.tsv> <sheet.tsv> <out file>"
