// #474, mark 1, no model: on how many saved pages the repair for a thing never made would be asked, by the rules as built
// (`LetGo`, `BetweenHeroes`, `NeverMade`), on the first answer when it is saved.
//   dotnet fsi spikes/told-gift-474/fires.fsx <runs folder> <first day, yyyyMMdd>
// "Company" stands for "a person has a part in the page", which old pages do not save: it is the wider test.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Run: string
      Key: string
      Story: bool
      Before: World
      Page: Page }

let element (line: string) =
    try Some (JsonDocument.Parse line).RootElement with _ -> None

let text (name: string) (from: JsonElement) = string (from.GetProperty name)
let run (file: string) = Path.GetFileName(Path.GetDirectoryName file)
let unread = Collections.Concurrent.ConcurrentBag<string>()

let pageOf (file: string) (saved: JsonElement) =
    match saved.TryGetProperty "Page" with
    | true, page when page.ValueKind = JsonValueKind.Object && fst (page.TryGetProperty "Requested") ->
        match Json.deserialize<Page>(page.GetRawText()) with
        | Ok page -> Some page
        | Error _ -> unread.Add(run file); None
    | _ -> None

let singles (file: string) =
    File.ReadLines file
    |> Seq.choose element
    |> Seq.filter (fun saved -> saved.ValueKind = JsonValueKind.Object)
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Item" with
        | true, item when item.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") ->
            pageOf file saved
            |> Option.bind (fun page ->
                try
                    Some { Run = run file; Key = $"""{text "Id" item} r{text "Repeat" saved}"""; Story = false; Before = ExploitFixtures.world (text "Fixture" item); Page = page }
                with _ -> unread.Add(run file); None)
        | _ -> None)
    |> Seq.toArray

let stories (file: string) =
    File.ReadLines file
    |> Seq.choose element
    |> Seq.filter (fun saved -> fst (saved.TryGetProperty "Scenario"))
    |> Seq.choose (fun saved -> pageOf file saved |> Option.map (fun page -> $"""{text "Scenario" saved}/{text "Seed" saved}""", page))
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, story) ->
        story
        |> List.map snd
        |> List.sortBy _.Number
        |> List.mapFold
            (fun world page ->
                { Run = run file; Key = $"{key} p{page.Number}"; Story = true; Before = world; Page = page },
                Evolve.fold world (Evolve.pageEvents page))
            Evolve.empty
        |> fst)
    |> List.toArray

let root, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let files name =
    Directory.GetDirectories root
    |> Array.map (fun folder -> Path.Combine(folder, name))
    |> Array.filter (fun file -> File.Exists file && run file >= since)

let guarded read file = try read file with error -> unread.Add $"{run file}: {error.Message}"; [||]

let pages =
    Array.append (files "pages.jsonl" |> Array.Parallel.collect (guarded stories)) (files "outcomes.jsonl" |> Array.Parallel.collect (guarded singles))
    |> Array.filter (fun saved -> saved.Page.Number > 0 || not saved.Story)
    |> Array.distinctBy (fun saved -> saved.Page.Input, saved.Page.Beat, saved.Page.Narration)

let hints (saved: Saved) =
    let page, world = saved.Page, saved.Before
    let ops = page.FirstOps |> Option.defaultValue page.Requested
    let texts = page.Beat :: (page.Actions |> List.map _.Intent)
    let told, taken = LetGo.dropUntold world page.Input texts ops
    let told, handed = BetweenHeroes.dropUntold world page.Input texts told
    NeverMade.hints world told (taken @ handed)

for story in [ true; false ] do
    let some = pages |> Array.filter (fun saved -> saved.Story = story)
    let calm = some |> Array.filter (fun saved -> saved.Before.Combat.IsNone)
    let fires = calm |> Array.choose (fun saved -> match hints saved with [] -> None | found -> Some(saved, found))
    let company, alone = fires |> Array.partition (fun (saved, _) -> not (Asked.company saved.Before).IsEmpty)
    let repaired = company |> Array.filter (fun (saved, _) -> saved.Page.Repaired)
    printfn "%s: %d pages (%d outside a fight); a move dropped and nothing made %d, with company %d (%d of them had a repair already)" (if story then "STORIES" else "SINGLE LINES") some.Length calm.Length fires.Length company.Length repaired.Length
    for saved, found in company do
        printfn "  * %s %s | %s\n      %A\n      %s" saved.Run saved.Key saved.Page.Input (found |> List.map _.Op) saved.Page.Beat

printfn "not read: %A" (unread |> Seq.countBy id |> Seq.sortByDescending snd |> Seq.truncate 12 |> Seq.toList)
