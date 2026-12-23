// #335 offline (no model). Replays saved stories page by page and asks, at each page, whether the turning point of the
// act then in play would be told on arrival (`StoryArc.arrival`). The saved story's own openings of the turning point
// are ignored. Limits: saved stories do not stand a turning point's place up at the act's start, as this build does, so
// this undercounts; and whether the words had already told the event needs the model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/arrival-335/replay.fsx <fewest turn pages>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]
let tally = System.Collections.Generic.Dictionary<string, int>()
let add key = tally[key] <- (match tally.TryGetValue key with | true, n -> n | _ -> 0) + 1
let pagesAt = System.Collections.Generic.List<int>()

for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    let file = Path.Combine(folder, "pages.jsonl")

    if File.Exists file then
        match Images.readSet file with
        | Error _ -> ()
        | Ok found ->
            for name, _, pages in found do
                let pages = List.ofSeq pages
                let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.length

                if turns >= fewest && not (name.StartsWith "foe-") && (Evolve.ofPages pages).Arc.IsSome then
                    add "stories"

                    let _, told =
                        pages
                        |> List.indexed
                        |> List.fold
                            (fun (world, told: Map<BeatKey, int>) (index, page) ->
                                let world = Evolve.fold world (Evolve.pageEvents page)

                                let unopened =
                                    { world with
                                        Arc =
                                            world.Arc
                                            |> Option.map (fun arc ->
                                                { arc with
                                                    Beats =
                                                        arc.Beats
                                                        |> List.map (fun beat ->
                                                            if beat.Turn && not (told.ContainsKey beat.Key) then
                                                                { beat with Opened = None }
                                                            elif beat.Turn then
                                                                { beat with Opened = Some told[beat.Key] }
                                                            else
                                                                beat) }) }

                                match StoryArc.arrival (List.truncate (index + 1) pages) unopened with
                                | Some beat ->
                                    add $"act {beat.Act}: told on arrival"
                                    if beat.Act = 1 then pagesAt.Add page.Number

                                    let real = world.Arc.Value.Beats |> List.find (fun held -> held.Key = beat.Key)

                                    if real.Opened |> Option.exists (fun opened -> opened < page.Number) then
                                        add "  the saved story had offered it before (could be told twice)"

                                    let arc = world.Arc.Value

                                    if (StoryArc.placeOf arc beat).IsNone then add "  no place: told at a new place"
                                    world, told.Add(beat.Key, page.Number)
                                | None -> world, told)
                            (Evolve.empty, Map.empty)

                    let world = Evolve.ofPages pages
                    let arc = world.Arc.Value
                    let first = arc.Beats |> List.find (fun beat -> beat.Turn && beat.Act = 1)
                    let fired = told.ContainsKey first.Key

                    if first.Reached.IsSome then add (if fired then "act 1 reached today, told on arrival too" else "act 1 reached today, never told on arrival")

                    if not fired then
                        match StoryArc.placeOf arc first |> Option.map (fun place -> place.Bound) with
                        | Some None -> add "act 1 not told: its place was never made"
                        | Some(Some _) -> add "act 1 not told: the party never came (or never left) its place"
                        | None -> add "act 1 not told: no place, no new place"

printfn "stories of %d+ turn pages" fewest
for KeyValue(key, n) in tally |> Seq.sortBy _.Key do printfn "  %s: %d" key n
if pagesAt.Count > 0 then
    let sorted = pagesAt |> Seq.sort |> Seq.toArray
    printfn "  act 1 told at page: median %d, at page 1 or 2: %d" sorted[sorted.Length / 2] (sorted |> Array.filter (fun n -> n <= 2) |> Array.length)
