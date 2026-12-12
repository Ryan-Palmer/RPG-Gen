// #182 redesign, offline: the turn pages of saved dev runs on which the party-move question (PartyMove.question,
// unchanged by the redesign) would be asked, as candidate items for the frozen move set: the party's place, the
// player's words, the Resolver's beat and the places its answer made. No model. Writes one JSON line per page (deduped
// on input and beat); labels are added by hand before the set is frozen.
// With --dropped: instead, pages the question is not asked on but whose answer had a move to here dropped by
// Mechanics.shapeMoves (timing "shapedropped"; in these runs a party member's MoveCharacter to here) and on which the
// party did not move: the no-place-made shape, for the question alone.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/party-move-182/harvest.fsx [--dropped] <out.jsonl> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let all = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let droppedOnly = all |> List.contains "--dropped"
let args = all |> List.filter ((<>) "--dropped")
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

                let moved = page.Events |> List.exists _.IsPartyMoved
                let dropped = (page.Timings.TryFind "shapedropped" |> Option.defaultValue 0.0) > 0.0

                (if droppedOnly then
                     match PartyMove.question world first with
                     | None when dropped && not moved -> Some({ Here = world.PartyLocation; Created = [] }: PartyMove.Question)
                     | _ -> None
                 else
                     PartyMove.question world first)
                |> Option.map (fun (question: PartyMove.Question) ->
                    let here =
                        world.Locations.TryFind question.Here
                        |> Option.map _.Name
                        |> Option.defaultValue (Id.location question.Here)

                    {| source = $"{name} {scenario} s{seed} p{page.Number}"
                       here = here
                       input = page.Input
                       beat = page.Beat
                       created = question.Created |> List.map snd
                       movedOnPage = moved |}))))
    |> List.distinctBy (fun item -> item.input, item.beat)

File.WriteAllLines(out, candidates |> List.map (fun item -> JsonSerializer.Serialize item))
printfn "%d candidates -> %s" candidates.Length out
