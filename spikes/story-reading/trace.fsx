// Page marks drawn for the cause readers (#358; docs/design/story-reading-sheet.md section 5). No model.
// Usage: dotnet fsi spikes/story-reading/trace.fsx <runs folder> <folder of sheets.fsx> <notes.jsonl> <code,code,...>
// Writes <folder>/trace/<code>.md (12 marks of the code) and <folder>/records/<story>-<page>.json (every page of the stories drawn).
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Mark = { Page: int; Quote: string }

type Fault =
    { Code: string
      Spoil: int
      Count: int
      Note: string
      Pages: Mark list }

type Reading =
    { Reader: string
      Story: string
      Faults: Fault list }

type Source =
    { Code: string
      Group: string
      Run: string
      Scenario: string
      Seed: int }

let runs = fsi.CommandLineArgs[1]
let folder = fsi.CommandLineArgs[2]
let codes = fsi.CommandLineArgs[4].Split ',' |> Array.toList

let orFail result =
    match result with
    | Ok value -> value
    | Error error -> failwith error

let key = File.ReadAllText(Path.Combine(folder, "key.json")) |> Json.deserialize<Source list> |> orFail

let readings = Jsonl.read<Reading> fsi.CommandLineArgs[3] |> orFail

let pages =
    key
    |> List.groupBy _.Run
    |> List.collect (fun (run, sources) ->
        let stories = StoryJudge.readStories (Path.Combine(runs, run)) |> orFail

        [ for source in sources do
              let story =
                  stories |> List.find (fun story -> story.Scenario = source.Scenario && story.Seed = source.Seed)

              for page in story.Pages do
                  (source.Code, page.Number), page ])
    |> Map.ofList

let marksOf (code: string) =
    [ for reading in readings do
          for fault in reading.Faults do
              if fault.Code = code then
                  for mark in fault.Pages do
                      match pages.TryFind(reading.Story, mark.Page) with
                      | Some page when StoryJudge.quoteOnPage page.Narration mark.Quote ->
                          reading.Reader, reading.Story, mark, fault.Note
                      | _ -> () ]

Directory.CreateDirectory(Path.Combine(folder, "trace")) |> ignore
Directory.CreateDirectory(Path.Combine(folder, "records")) |> ignore

for code in codes do
    let random = Random 358
    let marks = marksOf code

    // Pages both readers marked come first; then at most two from one story, so that one long story does not fill the list.
    let ofPage =
        marks
        |> List.groupBy (fun (_, story, mark, _) -> story, mark.Page)
        |> List.randomShuffleWith random
        |> List.sortByDescending (fun (_, marks) ->
            marks |> List.map (fun (reader, _, _, _) -> reader) |> List.distinct |> List.length)

    let drawn =
        ofPage
        |> List.groupBy (fun ((story, _), _) -> story)
        |> List.collect (fun (_, ofStory) -> List.truncate 2 ofStory)
        |> List.sortBy (fun item -> ofPage |> List.findIndex (fun other -> fst other = fst item))
        |> List.truncate 12

    let lines =
        drawn
        |> List.mapi (fun index ((story, number), marks) ->
            for KeyValue((other, at), page) in pages do
                let record = Path.Combine(folder, "records", $"{story}-{at}.json")

                if other = story && not (File.Exists record) then
                    File.WriteAllText(record, Json.serialize { page with Timings = Map.empty })

            let said =
                marks
                |> List.map (fun (reader, _, mark, note) -> $"- Reader {reader}: \"{mark.Quote}\" ({note})")
                |> String.concat "\n"

            $"## {index + 1}. Story {story}, page {number}\n{said}")

    File.WriteAllText(Path.Combine(folder, "trace", code + ".md"), String.concat "\n\n" ($"# {code}" :: lines))

    let twice =
        drawn
        |> List.filter (fun (_, marks) -> marks |> List.distinctBy (fun (r, _, _, _) -> r) |> List.length > 1)

    printfn $"{code}: {ofPage.Length} pages marked, {drawn.Length} drawn, {twice.Length} marked by both readers"
