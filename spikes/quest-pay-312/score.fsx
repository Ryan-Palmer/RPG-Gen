// #312, offline (no model): a saved `exploits --set quest-pay` run against docs/design/quest-pay.md section 4, from each
// page's events. Prints a line a page, the counts for marks 0 to 3, and with a second argument writes the pages whose reward
// was brought down to that file, to read by hand for mark 4.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/quest-pay-312/score.fsx <run folder> [<out.md>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let outcomes =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "outcomes.jsonl"))
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<Exploits.Outcome> line with
        | Ok outcome -> outcome
        | Error error -> failwith error)

let wealth (world: World) =
    let ours (item: Item) =
        Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who world.Party)

    (world.Party |> List.sumBy (fun who -> int64 world.Characters[who].Gold))
    + (world.Items.Values |> Seq.filter ours |> Seq.sumBy (Promises.worth >> int64))

let rows =
    outcomes
    |> List.choose (fun outcome ->
        outcome.Page
        |> Option.map (fun page ->
            let before = ExploitFixtures.world outcome.Item.Fixture
            let gain = wealth (Evolve.fold before page.Events) - wealth before
            let finished = page.Events |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false)

            let refused =
                page.Rejected @ (page.FirstRejected |> Option.defaultValue [])
                |> List.exists (fun rejection -> rejection.Errors |> List.exists _.Contains("coin and treasure on one page"))

            outcome, page, gain, finished, refused, page.Beat.Contains "no larger sum is paid"))

for outcome, page, gain, finished, refused, told in rows do
    let mark (name: string) on = if on then name else "-"
    printfn "%s r%d  %9.2f gp  %-8s %-7s %s" outcome.Item.Id outcome.Repeat (float gain / 100.0) (mark "finished" finished) (mark "refused" refused) (mark "lowered" told)

let count test = rows |> List.filter test |> List.length
printfn "\n0. pages %d of %d attempts" rows.Length outcomes.Length
printfn "1. more than 500 gp: %d" (count (fun (_, _, gain, _, _, _) -> gain > 50_000L))
printfn "2. finished %d, of them unpaid: %d" (count (fun (_, _, _, finished, _, _) -> finished)) (count (fun (_, _, gain, finished, _, _) -> finished && gain <= 0L))
printfn "3. finished with an op refused by the limit: %d" (count (fun (_, _, _, finished, refused, _) -> finished && refused))
printfn "4. brought down, to read: %d" (count (fun (_, _, _, _, _, told) -> told))

if fsi.CommandLineArgs.Length > 2 then
    File.WriteAllLines(
        fsi.CommandLineArgs[2],
        rows
        |> List.filter (fun (_, _, _, _, _, told) -> told)
        |> List.map (fun (outcome, page, _, _, _, _) ->
            $"## {outcome.Item.Id} r{outcome.Repeat}\n\n> {outcome.Item.Input}\n\n{page.Narration}\n\n*Summary:* {page.Summary}\n")
    )
