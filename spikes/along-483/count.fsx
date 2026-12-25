/// #483 offline (no model): on the pages where the party moved, who that is not of the party moved with it, and what they
/// did at its next move.
/// Usage: dotnet fsi -I <folder with the built DLLs, full path> spikes/along-483/count.fsx <run folder>...
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let folders = fsi.CommandLineArgs |> Array.skip 1

type Move =
    { Story: string
      Page: Page
      Here: Set<CharacterId>
      With: Set<CharacterId>
      Names: Map<CharacterId, string> }

let movesOf (story: string) (pages: Page list) =
    pages
    |> List.scan (fun (world, _) page -> Evolve.fold world (Evolve.pageEvents page), Some(world, page)) (Evolve.empty, None)
    |> List.choose (fun (after, before) ->
        match before with
        | Some(before, page) when
            page.Number > 0
            && page.Events |> List.exists _.IsPartyMoved
            && before.PartyLocation <> after.PartyLocation
            ->
            let here =
                before.Characters.Values
                |> Seq.filter (fun who ->
                    who.Location = before.PartyLocation
                    && who.Life = Alive
                    && not (List.contains who.Id before.Party))
                |> Seq.map _.Id
                |> Set.ofSeq

            let along =
                here
                |> Set.filter (fun who ->
                    after.Characters[who].Location = after.PartyLocation && not (List.contains who after.Party))

            Some
                { Story = story
                  Page = page
                  Here = here
                  With = along
                  Names = before.Characters |> Map.map (fun _ who -> $"{who.Name} ({who.Attitude})") }
        | _ -> None)

let read (folder: string) =
    match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
    | Error _ ->
        eprintfn $"not read: {folder}"
        []
    | Ok stories ->
        stories
        |> List.map (fun (scenario, seed, pages) ->
            try
                movesOf $"{Path.GetFileName folder}/{scenario}-{seed}" pages
            with problem ->
                eprintfn $"{folder} {scenario}: {problem.Message}"
                [])

let stories = folders |> Array.Parallel.collect (read >> Array.ofList) |> List.ofArray
let all = List.concat stories
let next = stories |> List.collect List.pairwise |> List.collect (fun (one, two) -> [ for who in one.With -> one, two, who ])
let again, not' = next |> List.partition (fun (_, two, who) -> two.With.Contains who)
let still, elsewhere = not' |> List.partition (fun (_, two, who) -> two.Here.Contains who)
printfn $"stories {stories.Length}, moves {all.Length}, with somebody there {all |> List.filter (_.Here.IsEmpty >> not) |> List.length}"
printfn $"moves with somebody along {all |> List.filter (_.With.IsEmpty >> not) |> List.length}, people along {all |> List.sumBy _.With.Count} of {all |> List.sumBy _.Here.Count} there"
printfn $"at the next move: along again {again.Length}, left there {still.Length}, no longer there {elsewhere.Length}"

let words (page: Page) = $"  > {page.Input}\n  beat: {page.Beat}\n"
let some count list = list |> List.indexed |> List.filter (fun (index, _) -> index % (max 1 (List.length list / count)) = 0) |> List.map snd

for title, found in [ "ALONG AGAIN", again; "LEFT THERE", still ] do
    printfn $"\n==== {title}"
    for one, two, who in some 14 found do
        printfn $"-- {one.Story} p{one.Page.Number}, p{two.Page.Number}: {one.Names[who]}\n{words one.Page}{words two.Page}"
