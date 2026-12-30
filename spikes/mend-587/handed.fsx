// Each saved page that hands a quest's own thing to somebody whom its goal names (`QuestPaid.goods`): the player's words. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261212" && File.Exists(Path.Combine(run, "pages.jsonl")))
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
                (world, page), Some(Evolve.fold world (Evolve.pageEvents page))) None
            |> fst
            |> Array.ofList
        with _ -> [||])

printfn "turn pages %d" turns.Length

let open' (world: World) =
    world.Quests.Values |> Seq.filter (fun quest -> quest.Status = Active && not (World.isJob world quest.Id)) |> List.ofSeq

for world, (page: Page) in turns do
    for quest in open' world do
        let goods = QuestPaid.goods world quest |> List.map _.Id
        for op in page.Requested do
            match op with
            | TransferItem(item, Destination toward) when List.contains item goods ->
                let who = world.Characters.TryFind(CharacterId toward)
                let isParty = who |> Option.exists (fun one -> List.contains one.Id world.Party)
                if not isParty then printfn "HANDED | %s -> %s | named %b | %s | %s" (Id.item item) toward (who |> Option.exists (QuestPaid.names quest)) quest.Goal page.Input
            | _ -> ()

        // A roll for the handing in itself: the goods are here, and so is the one whom the goal names.
        if not goods.IsEmpty && World.present world |> List.exists (fun one -> not (List.contains one.Id world.Party) && QuestPaid.names quest one) then
            let checks =
                page.Actions |> List.choose (fun action ->
                    match action.Kind with
                    | Check _ | Contest _ -> Some $"{action.Intent}"
                    | _ -> None)
            if not checks.IsEmpty then printfn "ROLLED | %s | %A" page.Input checks
