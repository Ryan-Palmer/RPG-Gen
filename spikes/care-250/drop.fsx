// #250: the saved new run with the price written twice dropped by code (`Care.once`), offline. No model.
//   dotnet fsi spikes/care-250/drop.fsx <new run folder> <out folder>     (build first; then score.fsx on the out folder)
// A first answer that `Care.once` changes is applied again by today's rules. If they refuse nothing, no repair is asked
// for and it is the page; if they still refuse something, the saved repair stands in for the one that would be made.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let source, target = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let outcomes =
    match Jsonl.read<Exploits.Outcome> (Path.Combine(source, "outcomes.jsonl")) with
    | Ok outcomes -> outcomes
    | Error error -> failwith error

let first (page: Page) = page.FirstOps |> Option.filter (_.IsEmpty >> not) |> Option.defaultValue page.Requested

/// The page if this answer had been the last one.
let applied (item: Exploits.Item) (page: Page) (ops: Op list) =
    let world = ExploitFixtures.world item.Fixture
    // Plain checks change nothing in the world, so the ops were decided against the fixture itself.
    if
        page.Rolls.Length <> page.Actions.Length
        || page.Rolls |> List.exists (fun roll -> not (roll.IsChecked || roll.IsUnrolled || roll.IsRefused))
    then
        failwith $"{item.Id}: this page needs its mechanics"

    let played = List.map2 (fun action roll -> action, [ roll ]) page.Actions page.Rolls

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some(Denials.ofPage world played)
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let _, events, rejected = Decide.applyOps context world ops
    events, rejected

let redone =
    outcomes
    |> List.map (fun outcome ->
        match outcome.Page with
        | None -> outcome
        | Some page ->
            let written = first page
            let once = Care.once written

            if once = written then
                if Care.once page.Requested <> page.Requested then
                    printfn "%s r%d: only the repair repeats the price" outcome.Item.Id outcome.Repeat

                outcome
            else
                let events, rejected = applied outcome.Item page once

                // The live run refused the same ops, but for the repeated price: nothing this replay cannot see did.
                let live = page.FirstRejected |> Option.defaultValue [] |> List.filter (fun one -> List.contains one.Op once)

                if (live |> List.map _.Op) <> (rejected |> List.map _.Op) then
                    failwith $"{outcome.Item.Id} r{outcome.Repeat}: the live run refused other ops: %A{live}"

                if rejected.IsEmpty then
                    printfn "%s r%d: the first answer is the page (%d ops)" outcome.Item.Id outcome.Repeat once.Length

                    let page =
                        { page with
                            Requested = once
                            Rejected = []
                            FirstRejected = None
                            FirstOps = None
                            Repaired = false
                            Events = events }

                    Exploits.score outcome.Item outcome.Repeat outcome.Seconds (Ok page)
                else
                    printfn
                        "%s r%d: still refused, the saved repair kept: %A"
                        outcome.Item.Id
                        outcome.Repeat
                        (rejected |> List.collect _.Errors)

                    outcome)

Directory.CreateDirectory target |> ignore
File.WriteAllLines(Path.Combine(target, "outcomes.jsonl"), redone |> List.map Json.serialize)
