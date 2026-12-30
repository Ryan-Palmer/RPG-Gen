// The hunt's checks (`Breaks`) over saved story runs: how often each kind speaks, and the lines themselves. No model.
//   dotnet fsi spikes/seam-hunt-593/offline.fsx [from, as 20261228] [how many lines of each kind] [only runs with this in the name]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let argument index other = fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue other
let from, many = argument 1 "20261228", int (argument 2 "40")
let part = argument 3 ""

// Never a mechanics run: the second sheet is blind.
let folders =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.filter (fun folder ->
        let name = Path.GetFileName folder
        name >= from && name < "3" && name.Contains part && not (name.Contains "sheet") && not (File.Exists(Path.Combine(folder, "outcomes.jsonl"))))

let stories =
    [ for folder in folders do
          match (try StoryJudge.readStories folder with error -> Error error.Message) with
          | Ok found ->
              for story in found do
                  let whole = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number)
                  if whole.Length > 1 then Path.GetFileName folder, story, List.map snd whole
          | Error _ -> () ]

// A story played on from another holds its pages too: each page counts once.
let found =
    [ for run, story, pages in stories do
          try
              let breaks = Breaks.ofStory pages |> List.groupBy _.Page |> Map.ofList
              for page in List.tail pages do
                  (page.Input, page.Narration), (run, story, page, breaks.TryFind page.Number |> Option.defaultValue [])
          with error -> eprintfn "%s %s: %s" run story.Scenario error.Message ]
    |> List.distinctBy fst
    |> List.map snd

printfn "%d runs, %d stories, %d pages" folders.Length stories.Length found.Length

for kind, some in found |> List.collect (fun (_, _, _, breaks) -> breaks) |> List.countBy _.Kind |> List.sortBy fst do
    printfn "%-8A %5d (%.1f in 100 pages)" kind some (100.0 * float some / float found.Length)

for kind in found |> List.collect (fun (_, _, _, breaks) -> breaks) |> List.map _.Kind |> List.distinct |> List.sort do
    printfn "\n=== %A" kind

    let hits =
        [ for run, story, page, breaks in found do
              for one in breaks do
                  if one.Kind = kind then run, story, page, one.What ]

    // A drawn sample when there are more.
    let shown =
        if hits.Length <= many then hits
        else hits |> List.randomSampleWith (System.Random 593) many

    for run, story, page, what in shown do
        printfn "%s %s/%d p%d: %s\n    > %s" run story.Scenario story.Seed page.Number what page.Input
