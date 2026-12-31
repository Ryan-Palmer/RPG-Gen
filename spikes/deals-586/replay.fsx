// Every saved page the sale question is asked about, its last answer replayed.  replay.fsx <runs root>
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let isDry = fsi.CommandLineArgs.Length > 2
for run in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
    match (try StoryJudge.readStories run with _ -> Ok []) with
    | Error _ -> ()
    | Ok stories ->
        for story in stories do
            for page in story.Pages |> List.filter (fun page -> page.Number > 0 && not page.Requested.IsEmpty) do
                let earlier = story.Pages |> List.takeWhile (fun one -> one.Number < page.Number)
                let hasMove = page.Requested |> List.exists _.IsTransferItem
                if hasMove then
                    let world = Evolve.ofPages earlier
                    let asked = page.Requested |> List.filter (PayerGear.sold world earlier page.Input page.Requested >> Option.isSome)
                    if not asked.IsEmpty then
                        printfn "\n## %s %s p%d\n  > %s\n  coin %A" (Path.GetFileName run) story.Scenario page.Number page.Input (page.Requested |> List.filter (fun op -> op.IsChangeGold || op.IsPayPromise || op.IsPromiseReward))
                        if isDry then printfn "  asks %A" asked
                        else
                            let _, judged, _ = (Settle.judgeUnnamed engine world earlier page.Input page.Requested CancellationToken.None).Result
                            for op, odds, isKept in judged do
                                match op with
                                | TransferItem(ItemId id, Destination toward) ->
                                    printfn "  %s %s -> %s | %s" (if isKept then "STAYS" else "goes ") id toward (odds |> List.map (Option.map (Map.toList >> List.map (fun (word, share) -> $"{word} %.2f{share}") >> String.concat " ") >> Option.defaultValue "none") |> String.concat " | ")
                                | _ -> ()
