// #420 offline (no model): on each replayed page where the words say somebody hands Fenn a thing, whom could the reader name (`Asked.offered`),
// what do those people hold, and who has the ledger, the silver and the keys before and after the page?
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/told-gains-355/givers.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"

let finds =
    runs
    |> Seq.map (fun folder -> Path.Combine(folder, "finds.jsonl"))
    |> Seq.filter File.Exists
    |> Seq.collect (fun file -> Jsonl.read<Hunter.Find> file |> Result.defaultValue [])
    |> Seq.map (fun find -> find.Id, find)
    |> Map.ofSeq

let things (world: World) =
    world.Items.Values
    |> Seq.filter (fun item -> [ "ledger"; "silver"; "keys" ] |> List.exists (item.Name.ToLowerInvariant().Contains))
    |> Seq.map (fun item ->
        let holder = Denials.holderOf world Set.empty (Id.item item.Id) |> Option.map Id.character |> Option.defaultValue "the place"
        $"{item.Name} ({Promises.worth item} cp) with {holder}")
    |> String.concat "; "

for folder in runs |> Array.filter (fun folder -> folder.Contains "228-found" || folder.Contains "228-replay") do
    for play in Jsonl.read<Hunter.Replay> (Path.Combine(folder, "replays.jsonl")) |> Result.defaultValue [] do
        match finds.TryFind play.Find with
        | None -> ()
        | Some find ->
            let earlier = find.Before
            let start = earlier |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty
            let worlds = play.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) start

            for index, page in List.indexed play.Pages do
                if page.Input.Contains "hands Fenn" then
                    let before = worlds[index]
                    let seen = PlayersView.world (earlier @ List.truncate index play.Pages) before
                    let offered = Asked.offered seen page.Actions |> List.map _.Name |> String.concat ", "
                    let mark name = page.Timings.TryFind name |> Option.map string |> Option.defaultValue "-"
                    printfn "%s %s r%d p%d told=%s want-thing=%s\n  offered: %s\n  before: %s\n  after:  %s" ((Path.GetFileName folder).Substring(0, 23)) (play.Find.Substring(play.Find.Length - 3)) play.Repeat page.Number (mark "gifttold") (mark "askedthing") offered (things before) (things worlds[index + 1])
