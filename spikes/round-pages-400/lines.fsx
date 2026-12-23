// #400: the lines code writes for saved rounds, played again by this build from their saved orders (no model). Usage:
//   dotnet fsi spikes/round-pages-400/lines.fsx <runs folder> <from yyyymmdd> <out file>
// Each round page gets the player's words, the lines, and the losses. The output holds stories' text, so it stays out of
// the repo.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let folder, from, out = args[0], args[1], args[2]

let roundOf (scenario: string) (before: World) (last: Page option) (page: Page) =
    let party = page.Actions |> List.filter (fun action -> List.contains action.Actor before.Party)
    let defaulted = page.Defaulted |> Option.defaultValue []
    let orders = party |> List.filter (fun action -> not (List.contains action.Actor defaulted))
    let seed = uint64 (abs (hash scenario))

    let lastRound =
        match before.Combat, last with
        | Some _, Some last when last.Round.IsSome -> last.Actions
        | _ -> []

    let foes =
        if before.Combat.IsSome then [] else Combat.partyAttacks seed page.Number before orders |> Combat.startingFoes before

    Combat.playRoundWith None seed page.Number before foes lastRound orders

let pagesOf (scenario: string, seed: int, pages: Page list) =
    pages
    |> List.fold
        (fun (world: World, last: Page option, told) (page: Page) ->
            let after = Evolve.fold world (Evolve.pageEvents page)

            let told =
                if page.Round.IsNone then
                    told
                else
                    match roundOf scenario world last page with
                    | None -> told
                    | Some play ->
                        let lines = RoundBeat.lines world play.Outcome |> List.map (fun line -> "- " + line)

                        let losses =
                            Losses.ofRound world play.Outcome.World play.Fight play.Outcome.Events
                            |> List.map (fun (who, loss) -> $"{who.Name} {loss}")
                            |> String.concat ", "

                        let block = [ $"## {scenario} {seed} page {page.Number}: {page.Input}"; yield! lines; $"LOSSES: {losses}"; "" ]
                        block :: told

            after, Some page, told)
        (Evolve.empty, None, [])
    |> fun (_, _, told) -> List.rev told

let blocks =
    Directory.GetDirectories folder
    |> Array.filter (fun path ->
        let name = Path.GetFileName path
        name.Length > 8 && System.String.CompareOrdinal(name.Substring(0, 8), from) >= 0 && File.Exists(Path.Combine(path, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun path ->
        match Images.readSet (Path.Combine(path, "pages.jsonl")) with
        | Ok set -> set |> List.collect (fun story -> try pagesOf story with error -> [ [ $"## FAILED {path}: {error.Message}" ] ]) |> List.toArray
        | Error _ -> [||])

File.WriteAllLines(out, blocks |> Seq.collect id)
printfn "%d rounds" blocks.Length
