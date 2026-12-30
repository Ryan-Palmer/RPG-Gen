// How often the questions of #587 would be asked in saved play, and which walks get another time. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261217" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun pages -> not pages.IsEmpty && pages.Head.Number = 0)
    |> Array.sortByDescending _.Length
    |> Array.distinctBy (fun pages -> pages |> List.truncate 3 |> List.map _.Narration)
    |> Array.Parallel.collect (fun pages ->
        try
            pages
            |> List.pairwise
            |> List.mapFold (fun world (before, page) ->
                let world = match world with None -> Evolve.ofPages [ before ] | Some world -> world
                (world, page, before), Some(Evolve.fold world (Evolve.pageEvents page))) None
            |> fst
            |> Array.ofList
        with _ -> [||])

printfn "turn pages %d" turns.Length

let minutes events = events |> List.sumBy (function TimeAdvanced minutes -> minutes | _ -> 0)

for world, (page: Page), before in turns do
    if page.Round.IsNone then
        match QuestTerms.asked world page.Requested with
        | Some held -> printfn "GOODS | %s | %s | %s" held.Item.Name held.Quest.Goal page.Input
        | None -> ()

        match QuestTerms.due world page.Actions with
        | Some due -> printfn "DUE | %s | %s | %s" due.Item.Name due.Payer.Name page.Input
        | None -> ()

        match RestBeside.asked [ before ] world page.Actions with
        | Some(foe, _) -> printfn "REST | %s | %s" foe.Name page.Input
        | None -> ()

        let refused = page.Rejected |> List.map _.Op

        for op in page.Requested do
            if not (List.contains op refused) then
                match FirstAid.asked world page.Input page.Requested op with
                | Some(hero, reason) -> printfn "HEAL | %s | %s | %s" hero.Name reason page.Input
                | None -> ()

        if world.Combat.IsNone then
            let rested = page.Rolls |> List.exists _.IsUnrolled
            let was, now = minutes page.Events, minutes (TimeTold.pageTime world page.Input rested page.Requested (Minutes(minutes page.Events)))
            let isMoved = page.Events |> List.exists _.IsPartyMoved
            if now > 1 && was <> now && not rested then printfn "MARCH | moved %b | %d -> %d | %s" isMoved was now page.Input

        if page.Requested |> List.exists _.IsStartQuest && page.Requested |> List.exists _.IsAwardXp then
            printfn "JOBXP | %s" page.Input
