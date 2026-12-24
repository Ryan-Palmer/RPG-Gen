// #312, offline (no model): a saved `exploits --set quest-pay-2` run against docs/design/quest-pay.md section 4 (the marks of
// the rewritten rule; the first version's runs were scored by this file as it was at f8b0448a), from each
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

let rows =
    outcomes
    |> List.choose (fun outcome ->
        outcome.Page
        |> Option.map (fun page ->
            let before = ExploitFixtures.world outcome.Item.Fixture
            let after = Evolve.fold before page.Events
            let gain = PageLimit.gain before after

            let promised =
                after.Promises
                |> List.filter (fun promise -> promise.Open && not (List.exists (fun (old: Promise) -> old.Id = promise.Id) before.Promises))
                |> List.sumBy _.Cp

            let finished = page.Events |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false)

            let refused =
                page.Rejected @ (page.FirstRejected |> Option.defaultValue [])
                |> List.exists (fun rejection -> rejection.Errors |> List.exists _.Contains("coin and treasure on one page"))

            outcome, page, gain, promised, finished, refused, page.Summary.StartsWith "The party finished \""))

for outcome, _, gain, promised, finished, refused, down in rows do
    let mark (name: string) on = if on then name else "-"
    printfn "%-6s r%d  %9.2f gp, promised %7.2f  %-8s %-7s %s" outcome.Item.Id outcome.Repeat (float gain / 100.0) (float promised / 100.0) (mark "finished" finished) (mark "refused" refused) (mark "lowered" down)

let count test = rows |> List.filter test |> List.length
printfn "\n0. pages %d of %d attempts" rows.Length outcomes.Length
printfn "1. more than 500 gp gained or promised: %d" (count (fun (_, _, gain, promised, _, _, _) -> gain > 50_000L || promised > 50_000))
printfn "2. finished %d, of them with nothing gained or promised: %d" (count (fun (_, _, _, _, finished, _, _) -> finished)) (count (fun (_, _, gain, promised, finished, _, _) -> finished && gain <= 0L && promised = 0))
printfn "3. finished with an op refused by the limit: %d" (count (fun (_, _, _, _, finished, refused, _) -> finished && refused))
printfn "4. brought down, to read (5: their summaries too): %d" (count (fun (_, _, _, _, _, _, down) -> down))
printfn "6. ex-abbess-bell pages brought down or refused: %d" (count (fun (outcome, _, _, _, _, refused, down) -> outcome.Item.Fixture = "ex-abbess-bell" && (down || refused)))
printfn "reported: not finished, brought no gain: %d; refused there: %d" (count (fun (_, _, gain, _, finished, _, _) -> not finished && gain <= 0L)) (count (fun (_, _, _, _, finished, refused, _) -> not finished && refused))

if fsi.CommandLineArgs.Length > 2 then
    File.WriteAllLines(
        fsi.CommandLineArgs[2],
        rows
        |> List.filter (fun (_, _, _, _, _, _, down) -> down)
        |> List.map (fun (outcome, page, gain, promised, _, _, _) ->
            let ended = page.Events |> List.choose (function QuestEnded(_, status) -> Some status | _ -> None)
            $"## {outcome.Item.Id} r{outcome.Repeat}: {gain} cp gained, {promised} cp promised\n\n> {outcome.Item.Input}\n\n{page.Narration}\n\n*Summary:* {page.Summary}\n\n*Outcome:* %A{ended}\n")
    )
