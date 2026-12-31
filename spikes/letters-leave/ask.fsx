// The hand-over question as play asks it (`QuestTerms.leftOver`), on the saved pages where the mend asks it: both orders, three times. Gemma.
//   bash I:/Repos/RPGGen/.run/gpu.sh handover dotnet fsi spikes/letters-leave/ask.fsx <pages.jsonl>:<page> ...
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

for given in fsi.CommandLineArgs |> Array.skip 1 do
    let cut = given.LastIndexOf ':'
    let path, number = given.Substring(0, cut), int (given.Substring(cut + 1))
    let folder = DirectoryInfo(Path.GetDirectoryName path)

    match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
    | Error error -> printfn "%s: %A" given error
    | Ok story ->
        let earlier = List.take number story.Pages
        let page = story.Pages[number]
        let world = Evolve.ofPages earlier

        match
            List.distinct [ page.Requested; page.FirstOps |> Option.defaultValue page.Requested ]
            |> List.tryPick (QuestTerms.leftOver world page.Input)
        with
        | None -> printfn "p%d: not asked" number
        | Some held ->
            printfn "p%d: %s -> %s, quest %A" number held.Item.Name held.Giver.Name held.Quest.Status

            for time in 1..3 do
                let odds =
                    (Shared.askClosed
                        engine
                        "spike"
                        QuestionPrompts.goodsRule
                        QuestTerms.answers
                        Shared.everyOrder
                        (QuestionPrompts.goodsQuestion held (List.last earlier).Narration page.Input)
                        QuestionPrompts.goodsOrders
                        CancellationToken.None)
                        .Result
                    |> List.map fst

                let shares =
                    odds
                    |> List.map (Option.bind (Map.tryFind "HAND") >> Option.map (sprintf "%.3f") >> Option.defaultValue "none")
                    |> String.concat " "

                let said =
                    if QuestTerms.isHanded odds then "HAND, the thing goes"
                    elif QuestTerms.isKept odds then "KEEP"
                    else "unsure"

                printfn "  time %d: HAND %s: %s" time shares said
