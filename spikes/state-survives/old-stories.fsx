// Stories with pages of older builds: do they open, stand and take a page, and what is stepped over (no model)?
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/state-survives/old-stories.fsx <copy of a stories folder>
// Never on `stories/` itself: it writes a page into each story. Prints counts and the names of events and fields only.
// Runs of a blind set or of the mechanics sheet are not opened.
#load "../refs.fsx"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
open System.IO
open System.Text.Json.Nodes
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let copy = fsi.CommandLineArgs[1]
if Path.GetFullPath(copy).TrimEnd('\\', '/').EndsWith @"Repos\RPGGen\stories" then failwith "a copy only"

/// Opens the story, asks the world and the page's view of it, writes one more page and opens it again.
let tried (root: Store.StoriesRoot) (id: string) =
    let said = System.Collections.Concurrent.ConcurrentQueue<string>()
    let path = Path.Combine(Store.folder root id, "pages.jsonl")
    let before = File.ReadAllText path
    let clock = System.Diagnostics.Stopwatch.StartNew()
    let result =
        try
            Store.loadWith (Log.text >> said.Enqueue) root id
            |> Result.mapError (fun _ -> "closed")
            |> Result.bind (fun story ->
                let took = clock.ElapsedMilliseconds
                let faults =
                    story.Pages
                    |> List.fold (fun (world, found) page ->
                        let next = Evolve.fold world (Evolve.pageEvents page)
                        next, found @ Invariants.check world next) (Evolve.empty, [])
                    |> snd |> List.distinct
                RPGGen.Server.StoryView.ofStory story |> ignore
                let next = { List.last story.Pages with Number = story.Pages.Length; Events = [ TimeAdvanced 1 ]; Asides = None; Plotted = None; Arced = None; Counter = None }
                Store.append root id next
                |> Result.mapError (fun _ -> "takes no page")
                |> Result.bind (fun () ->
                    let after = File.ReadAllText path
                    match Store.loadWith ignore root id with
                    | Ok again when again.Pages.Length = story.Pages.Length + 1 && after.StartsWith before ->
                        Ok(took, story.Pages |> List.filter Store.isLost |> List.length, faults)
                    | _ -> Error "not the same after a page"))
        with error -> Error("threw: " + error.GetType().Name)
    result, said |> Seq.toList

let report (title: string) (results: (string * (Result<int64 * int * string list, string> * string list)) list) =
    let over = results |> List.filter (fun (_, (_, said)) -> said |> List.exists _.Contains("another build"))
    let ok = results |> List.choose (fun (_, (result, _)) -> Result.toOption result)
    printfn "%s: %d stories, %d open and take a page, %d with something stepped over, %d with a lost page, %d with a fault; slowest %d ms"
        title results.Length ok.Length over.Length
        (ok |> List.filter (fun (_, lost, _) -> lost > 0) |> List.length)
        (ok |> List.filter (fun (_, _, faults) -> not faults.IsEmpty) |> List.length)
        (if ok.IsEmpty then 0L else ok |> List.map (fun (took, _, _) -> took) |> List.max)
    results |> List.choose (fun (_, (result, _)) -> match result with Error why -> Some why | _ -> None) |> List.countBy id |> List.iter (printfn "  %A")
    let names =
        [ for _, (_, said) in results do
              for line in said do
                  let found = System.Text.RegularExpressions.Regex.Match(line, @"does not know \((.*)\);")
                  if found.Success then yield! found.Groups[1].Value.Split ", " |> Array.map (fun name -> System.Text.RegularExpressions.Regex.Replace(name, " x\d+$", "")) |> Array.distinct ]
    names |> List.countBy id |> List.sortByDescending snd |> List.iter (fun (name, lines) -> printfn "  %4d lines  %s" lines name)
    let shape (fault: string) = System.Text.RegularExpressions.Regex.Replace(fault, @"\b[A-Z][\w'’-]*(?: [A-Z][\w'’-]*)*|\d+", "_")
    ok |> List.collect (fun (_, _, faults) -> faults |> List.map shape |> List.distinct) |> List.countBy id |> List.iter (printfn "  fault %A")

let shelf = Store.StoriesRoot copy
report "the copy" [ for folder in Directory.GetDirectories copy |> Array.sort -> let id = Path.GetFileName folder in id, tried shelf id ]

// The saved eval runs: each story with a page that does not read, written out as a story of its own.
let isOpen (run: string) =
    let name = (Path.GetFileName run).ToLowerInvariant()
    not (name.Contains "blind" || name.Contains "sheet" || name.Contains "mechanics")

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> isOpen run && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort

// Every saved page that does not read, those of single turns too.
let unread =
    runs
    |> Array.collect (fun run -> File.ReadAllLines(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.choose (fun line ->
        match JsonNode.Parse line with
        | :? JsonObject as saved when saved.ContainsKey "Page" ->
            let page = saved["Page"].ToJsonString Json.options
            if (Json.deserialize<Page> page).IsOk then None else Some(OtherBuilds.read<Page> page)
        | _ -> None)
printfn "every saved page: %d do not read, %d of them do in part" unread.Length (unread |> Array.choose id |> Array.length)
unread |> Array.choose id |> Array.collect (snd >> List.distinct >> List.toArray) |> Array.countBy id |> Array.sortByDescending snd |> Array.iter (fun (name, pages) -> printfn "  %4d pages  %s" pages name)

let lines =
    runs
    |> Array.Parallel.collect (fun run ->
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.choose (fun line ->
            let isRead = (Json.deserialize<Scorecard.SavedPage> line).IsOk
            match JsonNode.Parse line with
            | :? JsonObject as saved when saved.ContainsKey "Scenario" && saved.ContainsKey "Page" ->
                let page = saved["Page"].AsObject()
                let number: int = page["Number"].GetValue<int>()
                Some((run, string saved["Scenario"], string saved["Seed"]), isRead, number, page.ToJsonString Json.options)
            | _ -> (if not isRead then None else None)))

let old =
    lines
    |> Array.groupBy (fun (key, _, _, _) -> key)
    |> Array.filter (fun (_, pages) -> pages |> Array.exists (fun (_, isRead, _, _) -> not isRead))

printfn "saved evals: %d lines do not read, in %d stories" (lines |> Array.filter (fun (_, isRead, _, _) -> not isRead) |> Array.length) old.Length
let made = Path.Combine(copy, "..", "old-evals")
if Directory.Exists made then Directory.Delete(made, true)
let root = Store.StoriesRoot made
report "the evals"
    [ for at, (_, pages) in Array.indexed old do
          let id = $"old-{at}"
          Store.create root { LogVersion = Store.currentLogVersion; Id = id; Title = id; Seed = 1UL; Created = System.DateTimeOffset.UnixEpoch; Parent = None; Style = None; Difficulty = None; Follows = None } |> ignore
          File.WriteAllText(Path.Combine(Store.folder root id, "pages.jsonl"), pages |> Array.sortBy (fun (_, _, number, _) -> number) |> Array.map (fun (_, _, _, page) -> page + "\n") |> String.concat "")
          id, tried root id ]
