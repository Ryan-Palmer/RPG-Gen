// How stories saved by older builds read in this one, and what tonight's state does in them (no model, nothing written).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/state-survives/saves.fsx
// Prints ids and counts only. Runs of a blind set or of the mechanics sheet are not opened.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let isOpen (run: string) =
    let name = (Path.GetFileName run).ToLowerInvariant()
    not (name.Contains "blind" || name.Contains "sheet" || name.Contains "mechanics")

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> isOpen run && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.sort

let lines = runs |> Array.Parallel.collect (fun run -> File.ReadAllLines(Path.Combine(run, "pages.jsonl")) |> Array.map (fun line -> run, line))
let read = lines |> Array.Parallel.map (fun (run, line) -> run, Json.deserialize<Scorecard.SavedPage> line)
printfn "%d runs, %d pages, %d do not read" runs.Length lines.Length (read |> Array.filter (snd >> _.IsError) |> Array.length)

let stories =
    read
    |> Array.choose (fun (run, saved) -> saved |> Result.toOption |> Option.map (fun saved -> run, saved))
    |> Array.groupBy (fun (run, saved) -> run, saved.Scenario, saved.Seed)
    |> Array.map (fun ((run, scenario, seed), saved) ->
        $"{Path.GetFileName run} {scenario}/{seed}", saved |> Array.map (snd >> _.Page) |> Array.sortBy _.Number |> Array.toList)
    |> Array.filter (fun (_, pages) -> pages |> List.mapi (fun at page -> page.Number = at) |> List.forall id)
    |> Array.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)

printfn "%d stories" stories.Length

let kinds =
    stories
    |> Array.Parallel.collect (fun (_, pages) ->
        pages
        |> List.collect Evolve.pageEvents
        |> List.choose (function
            | WaitSet _ -> Some "WaitSet"
            | BoundSet _ -> Some "BoundSet"
            | PartJudged _ -> Some "PartJudged"
            | WayShut _ -> Some "WayShut"
            | WayOpened _ -> Some "WayOpened"
            | PromisePaid _ -> Some "PromisePaid"
            | TookUp _ -> Some "TookUp"
            | CompanionJoined _ -> Some "CompanionJoined"
            | CompanionLeft _ -> Some "CompanionLeft"
            | RegionOpened _ -> Some "RegionOpened"
            | ArcEdited(HandBeat _, _) -> Some "HandBeat"
            | WayFound(_, words, _) when words.Contains World.farRoad -> Some "WayFound over the far road"
            | ShopSet _ -> Some "ShopSet"
            | _ -> None)
        |> List.distinct
        |> List.toArray)
    |> Array.countBy id

printfn "stories with: %A" kinds

let faults =
    stories
    |> Array.Parallel.collect (fun (name, pages) ->
        let step (world: World, found: string list) (page: Page) =
            let next = Evolve.fold world (Evolve.pageEvents page)
            let wasTold = pages |> List.truncate (page.Number + 1) |> List.collect Evolve.pageEvents |> List.exists _.IsWaitSet
            let away = next.Characters.Values |> Seq.exists (World.isAway next)
            let fresh =
                [ yield! Invariants.check world next
                  if away && not wasTold then "away, and nobody was told to wait" ]
            next, found @ fresh
        try
            pages |> List.fold step (Evolve.empty, []) |> snd |> List.distinct |> List.map (fun fault -> name, fault) |> List.toArray
        with error -> [| name, "threw: " + error.Message |])

printfn "stories with a fault: %d" (faults |> Array.distinctBy fst |> Array.length)
let shape (fault: string) = System.Text.RegularExpressions.Regex.Replace(fault, @"\b[A-Z][\w'’-]*(?: [A-Z][\w'’-]*)*|\d+", "_")
faults |> Array.countBy (snd >> shape) |> Array.sortByDescending snd |> Array.truncate 25 |> Array.iter (printfn "  %A")
faults |> Array.filter (fun (_, fault) -> fault.StartsWith "threw" || fault.Contains "waiting" || fault.StartsWith "away" || fault.Contains "prisoner") |> Array.truncate 10 |> Array.iter (fst >> printfn "  at %s")

// ---------- The next book, as if each had closed there ----------

let books =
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
                    let started = Sequel.startingAt (Sequel.wayside sequel) sequel
                    let next = Evolve.fold Evolve.empty started.Setup
                    let back = next.Locations[next.PartyLocation].Exits.Head.To
                    let home = Evolve.fold next (Escorted.moves [] next back)
                    let picks = Sequel.pick 3UL [] started
                    [| "", "books"
                       if next <> started.World then name, "fold is not the world"
                       for fault in Invariants.check Evolve.empty next do name, "invariant: " + shape fault
                       for fault in Invariants.check next home do name, "walked back, invariant: " + shape fault
                       if not world.Waiting.IsEmpty then name, "somebody waits at the end"
                       if not world.Bound.IsEmpty then name, "a prisoner at the end"
                       if world.Regions.Length > 1 then name, "more than one land"
                       if home.Regions.Length > 0 && home.Land.IsNone then name, "home again in no land"
                       match picks.Thread with
                       | Some(Sequel.Person(who, _)) when next.Characters[who].Joined.IsSome -> name, "the one who comes back is a companion"
                       | _ -> ()
                       if world.Promises |> List.exists (fun promise -> promise.Open && (world.PaidHere.TryFind promise.Id |> Option.exists ((<) 0))) then name, "a promise half paid at the end" |]
        with error -> [| name, "threw: " + error.Message |])

printfn "next books"
books |> Array.countBy snd |> Array.sortByDescending snd |> Array.iter (printfn "  %A")
books |> Array.filter (fun (_, fault) -> fault.StartsWith "fold" || fault.StartsWith "threw" || fault.StartsWith "the one" || fault.StartsWith "a prisoner") |> Array.truncate 12 |> Array.iter (printfn "  %A")

printfn "why pages do not read"
read
|> Array.choose (fun (run, saved) -> match saved with Error error -> Some((Path.GetFileName run).Substring(0, 8), (error.Split '\n')[0]) | Ok _ -> None)
|> Array.map (fun (day, error) -> day, System.Text.RegularExpressions.Regex.Replace(error, @"(Path|LineNumber|BytePositionInLine)[^|]*\|?", ""))
|> Array.countBy id |> Array.sortByDescending snd |> Array.truncate 15 |> Array.iter (printfn "  %A")
