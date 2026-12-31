/// Every typed line of the saved pages that names a known place or is walked by code: where `PartyMove` goes with it, by the build
/// in the Eval's bin. Run it before and after a change, and compare the two files. No model.
///   dotnet fsi spikes/page-goes/lines.fsx <runs folder> <out.tsv: holds the lines, keep it in .run>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let clean (text: string) = text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')
let shown (place: LocationId option) = place |> Option.map Id.location |> Option.defaultValue "-"

let rowOf (turn: Saved.Turn) =
    let world, words = turn.Before, turn.Page.Input
    let isNamed =
        world.Locations.Values
        |> Seq.exists (fun place -> place.Id <> world.PartyLocation && words.Contains(StoryArc.bareName place.Name, StringComparison.OrdinalIgnoreCase))
    let walks = PartyMove.walkFor turn.Earlier world words
    let ends = if walks.IsSome then None else PartyMove.endsAt turn.Earlier world words
    if not isNamed && walks.IsNone && ends.IsNone then None
    else
        let after = (Evolve.fold world (Evolve.pageEvents turn.Page)).PartyLocation
        let log = if after = world.PartyLocation then "stayed" else Id.location after
        Some [ turn.Run; turn.Story; string turn.Page.Number; Id.location world.PartyLocation; shown walks; shown ends; log; clean words ]

let rows =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> [ "heldout"; "n0"; "going-blind"; "sheet-2" ] |> List.forall (run.Contains >> not))
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> Seq.choose (fun turn -> try rowOf turn with error -> Some [ turn.Run; turn.Story; string turn.Page.Number; error.Message ])
    |> Seq.map (String.concat "\t")
    |> Array.ofSeq

File.WriteAllLines(out, rows)
printfn "%d lines, %d walked, %d end" rows.Length (rows |> Array.filter (fun row -> row.Split('\t').Length > 5 && row.Split('\t')[4] <> "-") |> Array.length) (rows |> Array.filter (fun row -> row.Split('\t').Length > 5 && row.Split('\t')[5] <> "-") |> Array.length)
