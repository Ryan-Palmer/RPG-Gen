// #182 redesign, offline: the turn pages of saved dev runs on which the party-move question (PartyMove.question,
// unchanged by the redesign) would be asked, as candidate items for the frozen move set: the party's place, the
// player's words, the Resolver's beat and the places its answer made. No model. Writes one JSON line per page (deduped
// on input and beat); labels are added by hand before the set is frozen.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/party-move-182/harvest.fsx <out.jsonl> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let out, runs = List.head args, List.tail args

let read<'T> (file: string) =
    File.ReadAllLines file
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<'T> line with
        | Ok value -> value
        | Error error -> failwith error)

let candidates =
    runs
    |> List.collect (fun run ->
        let name = Path.GetFileName run

        read<Runner.SavedPage> (Path.Combine(run, "pages.jsonl"))
        |> List.groupBy (fun page -> page.Scenario, page.Seed)
        |> List.collect (fun ((scenario, seed), story) ->
            let pages = story |> List.map _.Page
            let before = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

            List.zip pages (List.truncate pages.Length before)
            |> List.filter (fun (page, _) -> page.Number > 0 && page.Round.IsNone)
            |> List.choose (fun (page, world) ->
                let first = page.FirstOps |> Option.defaultValue page.Requested

                PartyMove.question world first
                |> Option.map (fun question ->
                    let here =
                        world.Locations.TryFind question.Here
                        |> Option.map _.Name
                        |> Option.defaultValue (Id.location question.Here)

                    {| source = $"{name} {scenario} s{seed} p{page.Number}"
                       here = here
                       input = page.Input
                       beat = page.Beat
                       created = question.Created |> List.map snd
                       movedOnPage = page.Events |> List.exists _.IsPartyMoved |}))))
    |> List.distinctBy (fun item -> item.input, item.beat)

File.WriteAllLines(out, candidates |> List.map (fun item -> JsonSerializer.Serialize item))
printfn "%d candidates -> %s" candidates.Length out
