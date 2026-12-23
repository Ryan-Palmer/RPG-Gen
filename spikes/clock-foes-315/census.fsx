// #315 offline (no model): where the plotter wrote its own clocks (never the arc's fronts) in the saved eval stories,
// and how many of them filled.
// Usage: dotnet fsi spikes/clock-foes-315/census.fsx <first run stamp, e.g. 20261217> <out.tsv>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let since = fsi.CommandLineArgs[1]
let runs = "I:/Repos/RPGGen/evals/runs"

type Draft = { Story: string; Page: int; Of: int; HasArc: bool; Clock: ProgressClock; Filled: bool; Fought: bool }

let read (story: string) (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let final = List.last worlds
    let isFront (world: World) (clock: ProgressClock) =
        world.Arc |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Front.Name = clock.Name))

    List.zip pages worlds
    |> List.mapFold (fun (seen: int) (page, world) ->
        let clocks = world.Notebook.Clocks
        let fresh = clocks |> List.skip (min seen clocks.Length) |> List.indexed
        [ for offset, clock in fresh do
              if not (isFront final clock || isFront world clock) then
                  let last = List.tryItem (seen + offset) final.Notebook.Clocks |> Option.defaultValue clock
                  { Story = story; Page = page.Number; Of = pages.Length; HasArc = world.Arc.IsSome
                    Clock = clock; Filled = last.Filled >= last.Steps.Length
                    Fought = pages |> List.exists (fun later -> later.Number > page.Number && later.Round.IsSome) } ],
        max seen clocks.Length) 0
    |> fst
    |> List.concat

let drafts =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        String.CompareOrdinal(Path.GetFileName folder, since) >= 0
        && File.Exists(Path.Combine(folder, "pages.jsonl"))
        && not (folder.Contains "-223-" || folder.Contains "crashed"))
    |> Array.Parallel.collect (fun folder ->
        match (try Images.readSet (Path.Combine(folder, "pages.jsonl")) with _ -> Error "x") with
        | Error _ -> [||]
        | Ok set ->
            [| for name, seed, pages in set do
                   if not pages.IsEmpty then
                       yield read $"{Path.GetFileName folder}/{name}-s{seed}" pages |])

let all = drafts |> List.ofArray |> List.concat
printfn "%d stories, %d with an own clock, %d own clocks, %d filled" drafts.Length (drafts |> Array.filter (List.isEmpty >> not) |> Array.length) all.Length (all |> List.filter _.Filled |> List.length)
for (arc, first), group in all |> List.groupBy (fun d -> d.HasArc, d.Page = 0) do
    printfn "arc=%b at the opening=%b: %d drafts, %d filled" arc first group.Length (group |> List.filter _.Filled |> List.length)
File.WriteAllLines(fsi.CommandLineArgs[2], [ for d in all -> String.Join("\t", [ d.Story; string d.Page; string d.Of; string d.HasArc; string d.Filled; (d.Clock.Owner |> Option.map Id.character |> Option.defaultValue ""); d.Clock.Name; String.concat " / " d.Clock.Steps ]) ])
