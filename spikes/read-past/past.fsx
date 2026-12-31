// What a saved story is after a tear-out, a fork and a next book (no model). Copies in a temporary folder only.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/read-past/past.fsx <temporary folder>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let scratch = fsi.CommandLineArgs[1]
let quiet: Log.Note -> unit = ignore
let wantOk what = function Ok value -> value | Error error -> failwithf "%s: %A" what error

// One telling of each: later runs replay the pages of earlier ones.
let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun run ->
        try
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.map (fun ((scenario, seed), saved) ->
                $"{Path.GetFileName run} {scenario}/{seed}", saved |> List.map _.Page |> List.sortBy _.Number)
            |> List.filter (fun (_, pages) ->
                pages.Length >= 8 && pages |> List.mapi (fun at page -> page.Number = at) |> List.forall id)
            |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)

printfn "%d stories, %d pages" stories.Length (stories |> Array.sumBy (snd >> List.length))

/// Store a page as the server does: the page alone, then its side lines.
let write root id (page: Page) =
    let bare = { page with Asides = None; Counter = None; Chronicle = None; Plotted = None; Arced = None; Image = None; Audio = None }
    Store.appendWith quiet root id bare |> wantOk "page"
    page.Chronicle |> Option.iter (Store.appendChronicle root id page.Number >> wantOk "chronicle")
    match page.Plotted with
    | Some notebook -> Store.appendPlot root id page.Number notebook (page.Arced |> Option.defaultValue []) |> wantOk "plot"
    | None -> ()
    page.Counter |> Option.defaultValue [] |> List.iter (Store.appendCounter root id page.Number >> wantOk "counter")
    page.Asides |> Option.defaultValue [] |> List.iter (Store.appendAside root id page.Number >> wantOk "aside")

let header id : StoryHeader =
    { LogVersion = Store.currentLogVersion; Id = id; Title = "Copy"; Seed = 7UL; Created = DateTimeOffset.UnixEpoch
      Parent = None; Style = None; Difficulty = Some StoryDifficulty.Gentle; Follows = None }

let every = stories |> Array.indexed |> Array.filter (fun (at, _) -> at % 6 = 0)

let torn =
    every
    |> Array.Parallel.collect (fun (at, (name, pages)) ->
        let root = Store.StoriesRoot(Path.Combine(scratch, $"torn-{at}"))
        let id = $"copy-{at}"
        try
            Store.create root (header id) |> wantOk "create"
            pages |> List.iter (write root id)
            let whole = Store.loadWith quiet root id |> wantOk "load"
            let bytes () = Directory.GetFiles(Store.folder root id, "*.jsonl") |> Array.map (fun path -> Path.GetFileName path, File.ReadAllText path) |> Array.filter (snd >> (<>) "")
            let before = bytes ()
            for _ in 1..5 do Store.tearOutWith quiet root id |> wantOk "tear"
            let less = Store.loadWith quiet root id |> wantOk "load torn"
            let kept = List.truncate (pages.Length - 5) whole.Pages
            pages |> List.skip kept.Length |> List.iter (write root id)
            let again = Store.loadWith quiet root id |> wantOk "load again"
            let fork = Store.fork root id (kept.Length - 1) 9UL DateTimeOffset.UnixEpoch |> wantOk "fork"
            let forked = Store.loadWith quiet root fork.Id |> wantOk "load fork"
            [| if less.Pages <> kept || less.World <> Evolve.ofPages kept then name, "torn is not the story before"
               if again.Pages <> whole.Pages || again.World <> whole.World then name, "played again is not the same"
               if before <> bytes () then name, "files differ"
               if forked.Pages <> kept || forked.World <> less.World then name, "fork is not the story before" |]
        with error -> [| name, error.Message |])

printfn "torn, played again and forked: %d stories, %d faults" every.Length torn.Length
torn |> Array.countBy snd |> Array.iter (printfn "  %A")

// The next book after each, as if it had closed there.
let next =
    stories
    |> Array.Parallel.collect (fun (name, pages) ->
        try
            let world = Evolve.ofPages pages
            if world.Combat.IsSome || world.Arc.IsNone then [||]
            else
            let last = List.last pages
            let closed = List.truncate (pages.Length - 1) pages @ [ { last with Arced = Some((last.Arced |> Option.defaultValue []) @ [ BookClosed last.Number ]) } ]
            match Sequel.ofBook "Copy" closed with
            | Error _ -> [||]
            | Ok sequel ->
                let sequel = Sequel.startingAt (Sequel.wayside sequel) sequel
                let next = sequel.World
                let missing = [
                    for who in next.Characters.Values do
                        match who.FightsWith with
                        | Some(OwnThing.Thing id) when not (next.Items.ContainsKey id) -> "own weapon left out"
                        | _ -> ()
                        if not (next.Locations.ContainsKey who.Location) then "place left out"
                    for promise in next.Promises do
                        if not (next.Characters.ContainsKey promise.From) then "promiser left out"
                        if promise.Item |> Option.exists (next.Items.ContainsKey >> not) then "promised thing left out" ]
                [| "", "books"
                   if Evolve.fold Evolve.empty sequel.Setup <> next then name, "fold is not the world"
                   for fault in Invariants.check Evolve.empty next do name, "invariant: " + fault
                   for fault in missing do name, fault |]
        with error -> [| name, error.Message |])

printfn "next books"
next |> Array.countBy (fun (_, fault) -> fault) |> Array.sortByDescending snd |> Array.truncate 40 |> Array.iter (printfn "  %A")
next |> Array.filter (fun (name, _) -> name <> "") |> Array.truncate 15 |> Array.iter (printfn "  %A")
