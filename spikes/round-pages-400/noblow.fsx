// #400: every turn on a round page in which someone rolled no attack, for one blind reader who says whether the page tells a
// blow by them (no model). Usage:
//   dotnet fsi spikes/round-pages-400/noblow.fsx <head run> <new run>[,<new run>] <out folder>
// Only the fights that both arms hold are taken. The files hold stories' text, so they stay out of the repo.
#load "turns.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Turns

let args = fsi.CommandLineArgs |> Array.toList |> List.tail

let storiesOf arm (runs: string) =
    runs.Split ','
    |> Array.toList
    |> List.collect (fun run ->
        match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
        | Ok set -> set |> List.map (fun (scenario, _, pages) -> arm, scenario, pages)
        | Error error -> failwithf "%A" error)

match args with
| [ head; fresh; out ] ->
    Directory.CreateDirectory out |> ignore
    let heads, news = storiesOf "head" head, storiesOf "new" fresh
    let names stories = stories |> List.map (fun (_, scenario, _) -> scenario) |> Set.ofList
    let both = Set.intersect (names heads) (names news)
    let random = Random 400

    let pages =
        heads @ news
        |> List.filter (fun (_, scenario, _) -> both.Contains scenario)
        |> List.collect (fun (arm, scenario, pages) -> played pages |> List.map (fun one -> arm, scenario, one, turns one))
        |> List.filter (fun (_, _, _, found) -> not found.IsEmpty)
        |> List.sortBy (fun _ -> random.Next())

    let key =
        pages
        |> List.mapi (fun index (arm, scenario, (_, page, _), found) ->
            let number = $"p{index + 1:D3}"

            let text =
                [ $"=== {number}"
                  yield! found |> List.mapi (fun at turn -> $"TURN {number}.{at + 1} {turn.Told}")
                  "THE PAGE:"
                  page.Narration
                  "" ]
                |> String.concat "\n"

            text, found |> List.mapi (fun at turn -> $"{number}.{at + 1}\t{arm}\t{scenario}\t{page.Number}\t{Id.character turn.Who}\t{turn.Kind}"))

    File.WriteAllText(Path.Combine(out, "pages.txt"), key |> List.map fst |> String.concat "\n")
    File.WriteAllLines(Path.Combine(out, "..", Path.GetFileName out + "-key.tsv"), key |> List.collect snd)

    for (arm, kind), found in pages |> List.collect (fun (arm, _, _, found) -> found |> List.map (fun turn -> arm, turn.Kind)) |> List.groupBy id |> List.sort do
        printfn "%s\t%s\t%d" arm kind found.Length
| _ -> printfn "usage: noblow.fsx <head run> <new runs> <out folder>"
