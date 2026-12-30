// What the player's own terms (`QuestTerms`) and the march (`TimeTold`) would change in saved play. No model.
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
                (world, page), Some(Evolve.fold world (Evolve.pageEvents page))) None
            |> fst
            |> Array.ofList
        with _ -> [||])

printfn "turn pages %d" turns.Length

for world, (page: Page) in turns do
    if page.Round.IsNone then
        let won = page.Rolls |> List.exists (function Checked(who, _, _, _, true) -> List.contains who world.Party | _ -> false)
        let after, _ = QuestTerms.apply world page.Input won false page.Requested
        if after <> page.Requested then printfn "TERMS | %s | %A -> %A" page.Input (List.except after page.Requested) (List.except page.Requested after)

        if world.Combat.IsNone && page.Rolls |> List.forall (_.IsUnrolled >> not) then
            let written = page.Events |> List.sumBy (function TimeAdvanced minutes -> minutes | _ -> 0)
            match TimeTold.marchOf world page.Input page.Requested with
            | Some march when march <> written -> printfn "MARCH | %d -> %d | %s" written march page.Input
            | _ -> ()

        if page.Requested |> List.exists _.IsStartQuest && page.Requested |> List.exists _.IsAwardXp then
            printfn "JOBXP | %s" page.Input

        let unpaid = WorkForPay.unpaid world page.Input page.Requested
        if unpaid <> page.Requested then printfn "WORK | %s | %A" page.Input (List.except unpaid page.Requested)

        let plain = QuestTerms.handingIn world page.Input page.Actions
        if plain <> page.Actions then
            printfn "HANDIN | won %b | %s | %A" won page.Input (List.except plain page.Actions |> List.map _.Intent)

        let refused = page.Rejected |> List.map _.Op
        for op in page.Requested do
            match op with
            | Heal(who, reason, _) when not (List.contains op refused) ->
                let byHealer =
                    World.present world
                    |> List.exists (fun person ->
                        not (List.contains person.Id world.Party)
                        && Cues.namesSomeone person.Name (Id.character person.Id) page.Input)
                let tended = FirstAid.isTended world.Party [ for action in page.Actions -> action, page.Rolls ]
                let isRefused = (FirstAid.refusal tended (List.contains who world.Party) byHealer page.Input reason).IsSome
                printfn "HEAL | refused %b | tended %b | %s | %s" isRefused tended reason page.Input
            | _ -> ()
