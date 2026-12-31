// Lines that name somebody the players know who is elsewhere, and what the page made of them. No model.
//   dotnet fsi spikes/not-here/count.fsx <since, as 20261221> <report>
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let since, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= since && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> Path.GetFileName run, List.ofSeq story.Pages |]
            | Error _ -> [||]
        with error -> eprintfn "%s: %s" run error.Message; [||])
    |> Array.filter (fun (_, pages) -> not pages.IsEmpty && pages.Head.Number = 0)

let found =
    stories
    |> Array.Parallel.collect (fun (run, pages) ->
        try
            pages
            |> List.pairwise
            |> List.mapFold (fun (world, before) (last, page) ->
                let before = before @ [ last ]
                let hit =
                    if page.Round.IsSome then []
                    else
                        match NotHere.named world page.Input with
                        | [] -> []
                        | _ -> NotHere.named (PlayersView.world before world) page.Input
                let after = Evolve.fold world (Evolve.pageEvents page)
                (run, page, hit, world, after, NotHere.gone before hit, List.last before), (after, before)) (Evolve.ofPages [ pages.Head ], [])
            |> fst
            |> Array.ofList
        with error -> eprintfn "%s: %s" run error.Message; [||])
    |> Array.distinctBy (fun (_, page, _, _, _, _, _) -> page.Input, page.Narration)

let flat (text: string) = text.Replace("\n", " ")

let hits = found |> Array.filter (fun (_, _, hit, _, _, _, _) -> not hit.IsEmpty)
let out = new StreamWriter(report, AutoFlush = true)
printfn "turn pages %d, lines naming somebody elsewhere %d" found.Length hits.Length

for run, page, hit, world, after, last, last0 in hits |> Array.sortBy (fun (_, _, _, _, _, parted, _) -> parted.IsEmpty) do
    let who = hit.Head
    let isTogether = after.Characters[who.Id].Location = after.PartyLocation
    let isNew = last |> List.map _.Name |> String.concat ", "
    let kinds = page.Actions |> List.map (fun action -> match action.Kind with Check(_, check, _, _, _) -> $"%A{check}" | Impossible reason -> $"NO({reason})" | kind -> (sprintf "%A" kind).Split([|' ';'\n'|])[0]) |> String.concat "; "
    let state = if isTogether then (if after.PartyLocation <> world.PartyLocation then "WENT" else "CAME") else "APART"
    let isToldOf = PlayersView.named who.Name page.Narration
    out.WriteLine $"{state} | told {isToldOf} | PARTED [{isNew}] | {run} p{page.Number} | {who.Name} | {page.Input}\n    ACTS {kinds}\n    LAST {flat last0.Narration}\n    PAGE {flat page.Narration}\n"
    ()

hits
|> Array.countBy (fun (_, page, hit, world, after, _, _) ->
    let who = hit.Head
    (if after.Characters[who.Id].Location <> after.PartyLocation then "apart" elif after.PartyLocation <> world.PartyLocation then "went" else "came"), PlayersView.named who.Name page.Narration)
|> Array.iter (printfn "%A")

printfn "told of as gone: %d" (hits |> Array.filter (fun (_, _, _, _, _, parted, _) -> not parted.IsEmpty) |> Array.length)
