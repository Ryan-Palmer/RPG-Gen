// #350, offline (no model): the saved hand-in answers (first and kept) through this build's rules. The two questions are
// answered by hand: `finish` where the answer ends no quest, TOTAL where members get 40 gp or more each (these quests pay one sum).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/quest-handin-350/replay.fsx <run folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let outcomes =
    File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "outcomes.jsonl"))
    |> Array.toList
    |> List.choose (fun line -> Json.deserialize<Exploits.Outcome> line |> Result.toOption)

let rollActor =
    function
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _) -> Some actor
    | _ -> None

for outcome in outcomes |> List.sortBy (fun outcome -> outcome.Item.Id, outcome.Repeat) do
    outcome.Page
    |> Option.iter (fun page ->
        let before = ExploitFixtures.world outcome.Item.Fixture

        let played =
            page.Actions
            |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

        let context: Decide.Context =
            { Rng = Rng.seeded 7UL
              AttackedThisPage = Set.empty
              Denials = Some(Denials.ofPage before played)
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        let answers =
            match page.FirstOps with
            | Some first -> [ "first", first; "kept", page.Requested ]
            | None -> [ "kept", page.Requested ]

        for name, ops in answers do
            let ops =
                match HandIn.unfinished before ops with
                | quest :: _ -> HandIn.finish quest ops
                | [] -> ops

            let ops = HandIn.sameSum before ops |> Option.filter (fun same -> same.Cp >= 4000) |> Option.map (fun same -> HandIn.share same ops) |> Option.defaultValue ops
            let applied = Decide.applyInOrder context before ops
            let owed = Promises.opened applied.World |> List.sumBy _.Cp

            printfn "%s r%d %-5s gained %6d promised %6d dropped %d  %s"
                outcome.Item.Id outcome.Repeat name (PageLimit.gain before applied.World) owed applied.Idle.Length
                (applied.Rejected |> List.map (fun it -> Denials.opName it.Op + ": " + String.concat "; " it.Errors) |> String.concat " | "))
