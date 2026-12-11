// #131 (a), offline: replay each saved turn page's first Resolver answer through this build's Mechanics.shapeMoves
// and Decide, and count the first-attempt rejections by kind (Metrics.rejectionKind) beside the stored ones.
// Approximate: the ops are applied to the world before the page, without the page's mechanics events or its time,
// with no dice (fixed rolls) and nobody attacked. Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/shape_replay.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let replay (folder: string) =
    let stories =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<Runner.SavedPage> line with
            | Ok saved -> saved
            | Error error -> failwith error)
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (snd >> List.map _.Page)

    let context: Decide.Ctx =
        { Rng = Rng.fixedRolls [ 10 ]
          AttackedThisPage = Set.empty
          MayStopFighting = Set.empty; Budget = Decide.Budget.Unchecked }

    // Per turn page: stored first rejections, replayed ones, and the ops code dropped.
    let rows =
        stories
        |> List.collect (fun pages ->
            let worlds =
                pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

            [ for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  if page.Round.IsNone then
                      let before, after = worlds[index - 1], worlds[index]
                      let ops = page.FirstOps |> Option.defaultValue page.Requested
                      let stored = page.FirstRejected |> Option.defaultValue page.Rejected
                      let shaped, dropped = Mechanics.shapeMoves before ops
                      let _, _, rejected = Decide.applyOps context before shaped
                      let kinds = List.map (Metrics.rejectionKind after)
                      yield kinds stored, kinds rejected, dropped.Length ])

    let count (pick: string list * string list * int -> string list) =
        rows |> List.collect pick |> List.countBy id |> Map.ofList

    let stored, replayed = count (fun (stored, _, _) -> stored), count (fun (_, replayed, _) -> replayed)
    let total (counts: Map<string, int>) = counts |> Map.toList |> List.sumBy snd
    let repairs (pick: string list * string list * int -> string list) = rows |> List.filter (pick >> List.isEmpty >> not) |> List.length

    printfn "%s: %d turn pages" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) rows.Length

    printfn
        "  first-attempt rejections: stored %d, replayed with (a) %d; pages that would repair: stored %d, replayed %d; moves dropped by code %d"
        (total stored)
        (total replayed)
        (repairs (fun (stored, _, _) -> stored))
        (repairs (fun (_, replayed, _) -> replayed))
        (rows |> List.sumBy (fun (_, _, dropped) -> dropped))

    printfn "  stored  replayed  kind"

    for kind in Set.union (stored.Keys |> Set.ofSeq) (replayed.Keys |> Set.ofSeq) |> Seq.sortByDescending (fun kind -> stored.TryFind kind |> Option.defaultValue 0) do
        printfn "  %6d  %8d  %s" (stored.TryFind kind |> Option.defaultValue 0) (replayed.TryFind kind |> Option.defaultValue 0) kind

for folder in fsi.CommandLineArgs |> Array.tail do
    replay folder
