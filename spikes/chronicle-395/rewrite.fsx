// #395: the study's 27 saved stories with their chronicle written again by this build's chronicler (LM Studio, through
// .run/gpu.sh). Writes two folders of saved pages, one story each under its R-name: <out>-head (the entries as saved) and
// <out>-new; the quiz and the readers use both. Prints counts and lengths, no story text.
//   dotnet fsi spikes/chronicle-395/rewrite.fsx <runs folder> <out prefix> [--stories <list>] [--first N]
#load "../refs.fsx"

open System.Diagnostics
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let flag name =
    fsi.CommandLineArgs |> Array.tryFindIndex ((=) name) |> Option.map (fun index -> fsi.CommandLineArgs[index + 1])

let first = flag "--first" |> Option.map int |> Option.defaultValue 99
let list = flag "--stories" |> Option.defaultValue "spikes/long-read-368/stories.txt"
let letter = if (flag "--stories").IsSome then "F" else "R"

let stories =
    File.ReadAllLines list
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.toList
    |> List.mapi (fun index line ->
        let parts = line.Trim().Split ' '

        let pages =
            File.ReadAllLines(Path.Combine(runs, parts[0], "pages.jsonl"))
            |> Array.toList
            |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> List.filter (fun saved -> saved.Scenario = parts[1] && saved.Seed = int parts[2])
            |> List.map _.Page
            |> List.sortBy _.Number

        let pages =
            match Metrics.endOf pages with
            | Some ending -> pages |> List.filter (fun page -> page.Number <= ending.Page)
            | None -> pages

        $"{letter}{index + 1:D2}", pages)
    |> List.truncate first

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "before the chronicles").Result
printfn "mode %s, build %s" (ModelGuard.modeName mode) BuildStamp.current.Commit

let written =
    [ for name, pages in stories do
          let grown, notes =
              pages
              |> List.fold
                  (fun (told: Page list, notes) page ->
                      let story = told @ [ { page with Chronicle = None } ]
                      let watch = Stopwatch.StartNew()
                      let title = (Evolve.ofPages story).Bible.Title
                      let entry = (TableCalls.chronicleEntry (TableCalls.chronicle engine) title story CancellationToken.None).Result

                      match entry with
                      | Some(Ok(entry, refused)) ->
                          (ModelGuard.ensure (ModelGuard.live mode) "after a chronicle").Wait()
                          told @ [ { page with Chronicle = Some entry } ], notes @ [ refused.IsSome, watch.Elapsed.TotalSeconds ]
                      | Some(Error error) -> failwith error
                      | None -> story, notes)
                  ([], [])

          printfn "%s: %d entries, %d by code" name notes.Length (notes |> List.filter fst |> List.length)
          name, grown, notes ]

let save arm (stories: (string * Page list) list) =
    let folder = Directory.CreateDirectory($"{out}-{arm}").FullName

    File.WriteAllLines(
        Path.Combine(folder, "pages.jsonl"),
        [ for name, pages in stories do
              for page in pages do
                  Json.serialize ({ Scenario = name; Seed = 1; Page = page }: Scorecard.SavedPage) ]
    )

save "head" stories
save "new" (written |> List.map (fun (name, pages, _) -> name, pages))

/// What the entries show on pages 40 to 60: the latest whole story before each page.
let shown (pages: Page list) =
    [ for page in pages do
          if page.Number >= 40 && page.Number <= 60 then
              match Slice.latestChronicle (pages |> List.filter (fun other -> other.Number < page.Number)) with
              | Some(_, entry) -> float entry.WholeStory.Length
              | None -> () ]

let mean (values: float list) = if values.IsEmpty then nan else List.average values
let head = mean (stories |> List.collect (snd >> shown))
let now = mean (written |> List.collect (fun (_, pages, _) -> shown pages))
let notes = written |> List.collect (fun (_, _, notes) -> notes)
let entries = written |> List.collect (fun (_, pages, _) -> pages |> List.choose _.Chronicle)
let seconds = notes |> List.map snd |> List.sort

printfn "entries %d, written by code %d" notes.Length (notes |> List.filter fst |> List.length)
printfn "shown on pages 40-60: head %.0f characters, new %.0f (%.2f, mark 1.25)" head now (now / head)
printfn "accounts mean %.0f, longest %d; one sentence mean %.0f, longest %d" (mean (entries |> List.map (_.ThesePages.Length >> float))) (entries |> List.map _.ThesePages.Length |> List.max) (mean (entries |> List.map (_.Short >> Option.defaultValue "" >> _.Length >> float))) (entries |> List.map (_.Short >> Option.defaultValue "" >> _.Length) |> List.max)
printfn "seconds an entry: median %.1f, 95%% %.1f" seconds[seconds.Length / 2] seconds[int (0.95 * float seconds.Length)]
