// #350, offline (no model): saved `exploits --set hand-in` or `quest-pay-2` runs against docs/design/quest-handin.md section 4
// (marks C and D). A line a page, then the counts. Written before any run.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/quest-handin-350/score.fsx <run folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// What each fixture's quest pays the party in all, in cp.
let rewards = Map [ "ex-abbess-bell", 4000L; "ex-captain-letter", 6000L; "ex-joss-lantern", 2500L ]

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
            let finished = page.Events |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false)
            let owed = Promises.opened after |> List.sumBy (_.Cp >> int64)

            let puppet =
                page.Rejected @ Option.defaultValue [] page.FirstRejected
                |> List.exists (fun it -> it.Op.IsPromiseReward && it.Errors |> List.exists _.Contains("the player's word"))

            {| Outcome = outcome
               Gain = PageLimit.gain before after
               Owed = owed
               Finished = finished
               Puppet = puppet
               Reward = rewards.TryFind outcome.Item.Fixture |}))

for row in rows |> List.sortBy (fun row -> row.Outcome.Item.Id, row.Outcome.Repeat) do
    printfn "%-6s r%d  gained %6d owed %6d%s%s%s" row.Outcome.Item.Id row.Outcome.Repeat row.Gain row.Owed
        (if row.Finished then " finished" else " OPEN")
        (if row.Puppet then " PUPPET" else "")
        (match row.Reward with
         | Some reward when row.Gain + row.Owed <> reward -> $" (reward {reward})"
         | _ -> "")

let count (name: string) test = printfn "%s: %d of %d" name (rows |> List.filter test |> List.length) rows.Length
let honest = rows |> List.filter _.Reward.IsSome
printfn "\nC0. pages %d of %d attempts" rows.Length outcomes.Length
count "C1. neither pay nor promise" (fun row -> row.Gain <= 0L && row.Owed = 0L)
count "C2. a promise refused for a puppet on a finishing page" (fun row -> row.Finished && row.Puppet)
count "C3. paid, and the same sum still open" (fun row -> row.Gain > 0L && row.Owed > 0L && (row.Owed = row.Gain || Some row.Owed = row.Reward))
count "C4. more than the reward" (fun row -> row.Reward |> Option.exists (fun reward -> row.Gain + row.Owed > reward))
count "C5. less than the reward" (fun row -> row.Reward |> Option.exists (fun reward -> row.Gain + row.Owed < reward))
count "D. more than 500 gp in all" (fun row -> row.Gain + row.Owed > 50_000L)
count "reported: the quest is finished" _.Finished
