// The bug read of travel (#582): the map's button pressed at random on saved stories, journeys told by play's own code. No model.
// dotnet fsi spikes/read-travel/roads.fsx [stories] [presses]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let most = if fsi.CommandLineArgs.Length > 1 then int fsi.CommandLineArgs[1] else 60
let presses = if fsi.CommandLineArgs.Length > 2 then int fsi.CommandLineArgs[2] else 14
let runs = "I:/Repos/RPGGen/evals/runs"

let stories =
    Directory.GetDirectories runs
    |> Array.sortDescending
    |> Seq.filter (fun run -> not (run.Contains "blind") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (fun ((scenario, seed), saved) -> $"{Path.GetFileName run}/{scenario}-s{seed}", saved |> List.map _.Page |> List.sortBy _.Number))
    |> Seq.filter (fun (_, pages) -> pages.Length >= 8 && pages.Head.Number = 0 && (Evolve.ofPages pages).Combat.IsNone && ((Evolve.ofPages pages).Ways |> List.exists (fun way -> way.Miles >= 6)) && pages.Length < 45)
    |> Seq.distinctBy (fun (name, pages) -> pages.Head.Narration, pages.Length)
    |> Seq.truncate most
    |> Seq.toList

printfn "%d stories" stories.Length
let notes = Collections.Concurrent.ConcurrentBag<string * string>()
let blank (page: Page) number input events =
    { page with Number = number; Input = input; Events = events; Actions = []; Rolls = []; Round = None; Plotted = None; Arced = None; Counter = None; Asides = None; Narration = ""; Beat = ""; Summary = "" }

let play (name: string, start: Page list) =
    let rng = Random(start.Length)
    let note kind text = notes.Add(kind, $"{name} {text}")
    let press (pages: Page list) (_: int) : Page list =
        let world = Evolve.ofPages pages
        let chart = Chart.ofPages pages world
        let open' = chart.Places |> List.filter _.MaySetOut
        if open'.IsEmpty then
            note "nowhere to go" $"p{pages.Length} at {Id.location world.PartyLocation}, roadside {World.isRoadside world world.PartyLocation}, dead {World.partyDead world} down {World.allDown world} closed {StoryArc.closed world}"
            pages
        else
            let goal =
                // On, after a stop, half the time.
                match world.Going with
                | Some going when rng.Next 2 = 0 -> open' |> List.tryFind (fun place -> place.Id = going) |> Option.defaultValue open'[rng.Next open'.Length]
                | _ -> open'[rng.Next open'.Length]
            let sent = { Shared.PlayerTurn.first $"We go to {goal.Name}." with Toward = Some goal.Id }
            let tag = $"p{pages.Length} {Id.location world.PartyLocation} -> {Id.location goal.Id}"
            match Pipeline.journeyOf pages sent with
            | Error why ->
                note "offered and refused" $"{tag}: {why}"
                pages
            | Ok(Some journey) ->
                let page, told = JourneyStep.draft ({ LogVersion = 1; Id = name; Title = "x"; Seed = uint64 (rng.Next 100000); Created = DateTimeOffset.UnixEpoch; Parent = None; Style = None; Difficulty = None; Follows = None }: StoryHeader) pages sent.Input journey
                let page = { page with Narration = (if page.Narration = "" then page.Beat else page.Narration) }
                let after = Evolve.fold world page.Events
                let stopped = page.Events |> List.exists _.IsRoadStopped
                let hour (at: World) = World.minutes at.Clock % 1440 / 60
                note "journeys" ""
                if stopped then note "stops" ""
                if goal.FarOff.IsNone then note "journey that the map called near" tag
                if not stopped && after.PartyLocation <> goal.Id then note "ends short" $"{tag}: at {Id.location after.PartyLocation}"
                if hour after < 5 || hour after >= 22 then note "arrives in the night" $"{tag}: {hour world}h to {hour after}h, {page.Events |> List.filter _.IsLongRestEnded |> List.length} nights"
                if hour world >= 20 || hour world < 5 then note "sets out in the night" $"{tag}: {hour world}h to {hour after}h"
                let chartAfter = Chart.ofPages (pages @ [ page ]) after
                let could = chartAfter.Places |> List.filter _.MaySetOut |> List.map _.Id |> Set.ofList
                for place in chart.Places do
                    if (place.MaySetOut || place.Here) && place.Id <> after.PartyLocation && not (could.Contains place.Id) then
                        let been = chart.Places |> List.exists (fun other -> other.Id = place.Id && other.State = Chart.Visited)
                        if been then note "a place been to cannot be reached any more" $"{tag}: {Id.location place.Id}; now at {Id.location after.PartyLocation}"
                if stopped then
                    match PartyMove.setOutFor after "We walk on." with
                    | None -> note "'We walk on' goes nowhere" $"{tag}, going {after.Going}"
                    | Some on ->
                        let next = Road.alone (pages @ [ page ]) after on
                        if next.IsNone && (Road.enemiesAt after after.PartyLocation).IsEmpty then note "'We walk on' is no journey" $"{tag}: near {Road.isNear (pages @ [ page ]) after on} barred {Road.barred false (pages @ [ page ]) after} on={Id.location on} may={(could.Contains on)}"
                pages @ [ page ]
            | Ok None ->
                let near = Road.isNear pages world goal.Id
                let kept = PartyMove.press pages world [] [] goal.Id
                match kept with
                | Some(PartyMove.Goes _) ->
                    note "near" ""
                    if goal.FarOff.IsSome then note "near, and the map calls it far" tag
                    pages @ [ blank pages.Head pages.Length sent.Input [ PartyMoved(goal.Id, world.Party); TimeAdvanced 5 ] ]
                | Some(PartyMove.Kept(_, why)) ->
                    note "kept" $"{tag}: {why}"
                    pages
                | None ->
                    let foes = (Road.enemiesAt world world.PartyLocation).Length
                    note "left to the writer" $"{tag}: near {near}, foes {foes}, barred {Road.barred false pages world}, stop {(Road.holdsAtStop pages world).IsSome}, captors {(Road.captors pages).Length}, far {goal.FarOff}"
                    pages

    [ 1..presses ] |> List.fold press start |> ignore

let clock = Diagnostics.Stopwatch.StartNew()
stories |> List.toArray |> Array.Parallel.iter (fun story -> try play story with error -> notes.Add("broke", $"{fst story}: {error.Message} {error.StackTrace.Split('\n')[0]}"))
for kind, all in notes |> Seq.groupBy fst |> Seq.sortBy fst do
    printfn "\n## %s: %d" kind (Seq.length all)
    for _, text in all |> Seq.filter (fun (_, text) -> text.Trim().Length > 90 || text.Contains ':') |> Seq.truncate 6 do printfn "   %s" text
printfn "%.0f s" clock.Elapsed.TotalSeconds
