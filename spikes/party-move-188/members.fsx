// #188 change 3, offline: how often the widened trigger (a party member's MoveCharacter to here, dropped by
// Mechanics.shapeMoves, now asks the party-move questions) would ask where the old one did not. No model.
// Resolver runs (outcomes.jsonl): each answer's first ops (saved before shapeMoves) against the item's frozen world
// after its dice: exact. Story runs (pages.jsonl): saved page ops are after shapeMoves, so a page counts when it dropped
// a move ("shapedropped" > 0), the party did not move and the question was not asked ("movecheck" absent): approximate on runs
// made with #182 wired (they record "movecheck"; a page in a fight is not excluded), an upper bound on older runs. Prints each newly asked line.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/party-move-188/members.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let read<'T> (file: string) =
    File.ReadAllLines file
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<'T> line with
        | Ok value -> value
        | Error error -> failwith error)

let short (text: string) =
    if text.Length > 200 then text.Substring(0, 200) + "..." else text

/// The old trigger (#182): the same question, but only a dropped MoveParty counts as a dropped move.
let oldAsks (world: World) (ops: Op list) =
    match PartyMove.question world ops with
    | None -> false
    | Some question ->
        let _, dropped = Mechanics.shapeMoves world ops
        not question.Created.IsEmpty || dropped |> List.exists (fun drop -> drop.Op.IsMoveParty)

for run in runs do
    let name = Path.GetFileName run
    let outcomes = Path.Combine(run, "outcomes.jsonl")

    if File.Exists outcomes then
        let answers =
            read<ResolverSet.Outcome> outcomes
            |> List.filter (fun outcome -> outcome.Error.IsNone)
            |> List.map (fun outcome ->
                let item = outcome.Item
                let world = Fixtures.world item.Fixture
                let mechanics = Mechanics.run (Rng.fixedRolls item.Dice) world item.Actions
                let world = mechanics.World
                outcome, (PartyMove.question world outcome.FirstOps).IsSome, oldAsks world outcome.FirstOps)

        let added = answers |> List.filter (fun (_, asks, asked) -> asks && not asked)

        printfn
            "%s: %d answers; old trigger asks %d, new %d (+%d)"
            name
            answers.Length
            (answers |> List.filter (fun (_, _, asked) -> asked) |> List.length)
            (answers |> List.filter (fun (_, asks, _) -> asks) |> List.length)
            added.Length

        for outcome, _, _ in added do
            printfn "  + r%d [%s] %s | %s" outcome.Repeat (String.concat " " outcome.Item.Labels) outcome.Item.Input (short outcome.Beat)
    else
        let pages =
            read<Runner.SavedPage> (Path.Combine(run, "pages.jsonl"))
            |> List.filter (fun saved -> saved.Page.Number > 0 && saved.Page.Round.IsNone)

        let timed key (page: Page) =
            page.Timings.TryFind key |> Option.defaultValue 0.0

        let wired = pages |> List.exists (fun saved -> saved.Page.Timings.ContainsKey "movecheck")

        let added =
            pages
            |> List.filter (fun saved ->
                let page = saved.Page

                timed "shapedropped" page > 0.0
                && timed "movecheck" page = 0.0
                && not (page.Events |> List.exists _.IsPartyMoved))

        printfn
            "%s: %d turn pages outside fights; %s %d (%s)"
            name
            pages.Length
            (if wired then "newly asked" else "newly asked at most")
            added.Length
            (if wired then "approximate" else "upper bound: run predates #182")

        for saved in added do
            printfn "  + %s s%d p%d | %s | %s" saved.Scenario saved.Seed saved.Page.Number saved.Page.Input (short saved.Page.Beat)
