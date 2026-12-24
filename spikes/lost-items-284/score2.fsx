/// The shorter line's marks (docs/design/lost-items.md, "the last try"): `lost-blind` and the main set, head and new.
///   dotnet fsi spikes/lost-items-284/score2.fsx <head lost> <new lost> <head main> <new main> <out folder> [reader.tsv]
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let out = args[4]
Directory.CreateDirectory out |> ignore
let hash (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text))

let load run =
    File.ReadAllLines(Path.Combine(RunsRoot.resolve Context.repoRoot run, "outcomes.jsonl"))
    |> Array.filter ((<>) "")
    |> Array.map (fun line ->
        match Json.deserialize<ResolverSet.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)
    |> Array.toList

let arms = [ "head", load args[0], load args[2]; "new", load args[1], load args[3] ]

let carried (outcome: ResolverSet.Outcome) =
    let world = Fixtures.world outcome.Item.Fixture
    world.Party |> List.collect (fun who -> World.itemsHeldBy who world |> List.map (fun item -> world.Characters[who], item))

/// The heroes' things that the kept answer's ops moved or ended, as the pipeline applies them.
let touched (outcome: ResolverSet.Outcome) =
    let things = carried outcome
    let labels = things |> List.map (fun (_, item) -> $"kept:{Id.item item.Id}")
    let again = ResolverSet.rescore [ { outcome with Item = { outcome.Item with Labels = labels } } ]
    let moved = again |> List.collect _.Results |> List.filter (snd >> not) |> List.map fst |> Set.ofList
    things |> List.filter (fun (_, item) -> moved.Contains $"kept:{Id.item item.Id}")

/// The thing a label expects to leave: the one put down, or on a handing-over page the ones its actions name.
let expected (outcome: ResolverSet.Outcome) (item: Item) =
    outcome.Item.Labels
    |> List.exists (fun label ->
        label = $"lost:{Id.item item.Id}"
        || (label.StartsWith "carried:" && outcome.Item.Actions |> List.exists (fun action -> action.Intent.ToLowerInvariant().Contains(item.Name.ToLowerInvariant()))))

let owners (outcome: ResolverSet.Outcome) = carried outcome |> List.map (fun (_, item) -> item.Name.ToLowerInvariant()) |> Set.ofList
let ended (outcome: ResolverSet.Outcome) = outcome.Ops |> List.filter _.IsDestroyItem |> List.length

for arm, lost, main in arms do
    let both = lost @ main
    printfn "\n%s: %d + %d answers, %d errors, %d rejected ops" arm lost.Length main.Length (both |> List.filter _.Error.IsSome |> List.length) (both |> List.sumBy _.Rejected)

    for part in [ "lost"; "carried"; "kept" ] do
        let results = lost |> List.collect _.Results |> List.filter (fun (label, _) -> label.StartsWith(part + ":"))
        printfn "  %s right: %d of %d" part (results |> List.filter snd |> List.length) results.Length

    let labels = main |> List.collect _.Results
    printfn "  main set right: %d of %d" (labels |> List.filter snd |> List.length) labels.Length

    for part in [ "carried"; "pay"; "no-op" ] do
        let results = labels |> List.filter (fun (label, _) -> label.StartsWith(part + ":"))
        printfn "    %s: %d of %d" part (results |> List.filter snd |> List.length) results.Length

    let copies =
        both |> List.filter (fun outcome ->
            outcome.Ops |> List.exists (function
                | CreateItem spec -> (owners outcome).Contains(spec.Name.ToLowerInvariant())
                | _ -> false))

    printfn "  copies of a hero's thing: %d; DestroyItem ops: %d" copies.Length (both |> List.sumBy ended)

type Row = { Arm: string; Flagged: bool; Outcome: ResolverSet.Outcome; Who: Character; Thing: Item }

let rows =
    arms
    |> List.collect (fun (arm, lost, main) ->
        lost @ main
        |> List.collect (fun outcome ->
            let moved = touched outcome |> List.map (fun (_, item) -> item.Id) |> Set.ofList
            carried outcome
            |> List.filter (fun (_, item) -> not (expected outcome item))
            |> List.map (fun (who, item) -> { Arm = arm; Flagged = moved.Contains item.Id; Outcome = outcome; Who = who; Thing = item })))

let name row = $"{row.Arm}/{row.Outcome.Repeat}/{row.Outcome.Item.Input}/{Id.item row.Thing.Id}"
let flagged = rows |> List.filter _.Flagged

let others =
    rows
    |> List.filter (fun row -> not row.Flagged && row.Outcome.Item.Actions |> List.exists (fun action -> action.Intent.Contains(row.Thing.Name, StringComparison.OrdinalIgnoreCase)))
    |> List.sortBy (name >> fun text -> hash ("other/" + text))
    |> List.truncate (max 10 flagged.Length)

let sheet = flagged @ others |> List.sortBy (name >> fun text -> hash ("mix/" + text))

match args |> List.tryItem 5 with
| None ->
    printfn "\nfor the reader: %d flagged, %d others" flagged.Length others.Length

    File.WriteAllLines(
        Path.Combine(out, "sheet.md"),
        sheet |> List.mapi (fun index row -> $"## {index + 1}\n\nThe thing: {row.Who.Name}'s {row.Thing.Name}\n\nPlayer: {row.Outcome.Item.Input}\n\nWhat happened: {row.Outcome.Beat}\n")
    )
| Some labels ->
    let read = File.ReadAllLines(Path.Combine(out, labels)) |> Array.filter ((<>) "") |> Array.map (fun line -> (line.Split('\t')[1]).Trim()) |> Array.toList
    printfn "\narm, an op took it, the words say:"
    List.zip sheet read |> List.countBy (fun (row, label) -> row.Arm, row.Flagged, label) |> List.sort |> List.iter (printfn "  %A")

    for row, label in List.zip sheet read do
        if row.Flagged && label <> "gone" then
            printfn "\nWRONG %s: %s's %s (%s)\n  %s\n  %s\n  %s" row.Arm row.Who.Name row.Thing.Name label row.Outcome.Item.Input row.Outcome.Beat (Json.serialize row.Outcome.Ops)
