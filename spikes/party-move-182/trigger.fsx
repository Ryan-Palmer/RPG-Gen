// #182, offline: how often the party-move question (Core PartyMove.question) would be asked on saved runs, and what it
// would offer. No model. Story runs: each turn page's first answer (FirstOps, else Requested) against the world before
// the page. Resolver runs (outcomes.jsonl): each answer's first ops against the item's frozen world after its dice.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/party-move-182/trigger.fsx [--rows] <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList
let rows = args |> List.contains "--rows"
let runs = args |> List.filter ((<>) "--rows")

let offered (question: PartyMove.Question) =
    if question.Created.IsEmpty then
        "STAY/NEW"
    else
        "STAY/" + (question.Created |> List.map snd |> String.concat "/")

let read<'T> (file: string) =
    File.ReadAllLines file
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.toList
    |> List.map (fun line ->
        match Json.deserialize<'T> line with
        | Ok value -> value
        | Error error -> failwith error)

for run in runs do
    let name = Path.GetFileName run
    let outcomes = Path.Combine(run, "outcomes.jsonl")

    if File.Exists outcomes then
        let asked =
            read<ResolverSet.Outcome> outcomes
            |> List.map (fun outcome ->
                let item = outcome.Item
                let world = Fixtures.world item.Fixture
                let mechanics = Mechanics.run (Rng.fixedRolls item.Dice) world item.Actions
                item.Input, PartyMove.question mechanics.World outcome.FirstOps)

        printfn "%s: %d answers, asked on %d" name asked.Length (asked |> List.filter (snd >> Option.isSome) |> List.length)

        for input, questions in asked |> List.groupBy fst do
            let count = questions |> List.filter (snd >> Option.isSome) |> List.length

            if count > 0 then
                let shapes =
                    questions |> List.choose snd |> List.countBy offered |> List.map (fun (shape, n) -> $"{shape} x{n}")

                printfn "  %d/%d  %s  [%s]" count questions.Length input (String.concat "; " shapes)

        // A run made with #182 wired: every answer whose party move the question made, and the moved label's score.
        let read = read<ResolverSet.Outcome> outcomes

        let made =
            read |> List.filter (fun outcome -> outcome.MoveMade = Some true)

        if read |> List.exists _.MoveMade.IsSome then
            let onMoved =
                made |> List.filter (fun outcome -> outcome.Item.Labels |> List.contains "moved")

            printfn
                "  #182 wired: the question moved the party in %d answers (%d on a `moved` item, %d of them scored moved)"
                made.Length
                onMoved.Length
                (onMoved
                 |> List.filter (fun outcome -> outcome.Results |> List.contains ("moved", true))
                 |> List.length)

            for outcome in made do
                let checks =
                    outcome.MoveChecks
                    |> Option.defaultValue []
                    |> List.map (fun check -> String.concat "/" check.Words + " -> " + check.Choice)
                    |> String.concat "; "

                printfn "  MADE r%d %s [%s] | %s" outcome.Repeat outcome.Item.Input checks outcome.Beat
    else
        let saved = read<Runner.SavedPage> (Path.Combine(run, "pages.jsonl"))

        let pages =
            saved
            |> List.groupBy (fun page -> page.Scenario, page.Seed)
            |> List.collect (fun ((scenario, seed), story) ->
                let pages = story |> List.map _.Page
                let before = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                List.zip pages (List.truncate pages.Length before)
                |> List.filter (fun (page, _) -> page.Number > 0 && page.Round.IsNone)
                |> List.map (fun (page, world) ->
                    let first = page.FirstOps |> Option.defaultValue page.Requested
                    let moved = page.Events |> List.exists _.IsPartyMoved
                    scenario, seed, page, moved, PartyMove.question world first))

        let asked = pages |> List.filter (fun (_, _, _, _, question) -> question.IsSome)
        let shapeCount = asked |> List.countBy (fun (_, _, _, _, question) -> offered question.Value |> fun s -> if s = "STAY/NEW" then "STAY/NEW" else "created")

        printfn
            "%s: %d turn pages outside fights, asked on %d (%.1f%%) %A; of those the page moved anyway: %d"
            name
            pages.Length
            asked.Length
            (100.0 * float asked.Length / float (max 1 pages.Length))
            shapeCount
            (asked |> List.filter (fun (_, _, _, moved, _) -> moved) |> List.length)

        // Saved ops are after Mechanics.shapeMoves, so a dropped move to here is only a count ("shapedropped", which
        // also counts a member's MoveCharacter to here): an upper bound on the STAY/NEW questions.
        let dropped =
            pages
            |> List.filter (fun (_, _, page, moved, question) ->
                question.IsNone
                && not moved
                && (page.Timings.TryFind "shapedropped" |> Option.defaultValue 0.0) > 0.0)

        printfn "  pages with a dropped move to here, not asked above, party not moved: %d (at most this many STAY/NEW)" dropped.Length

        // A run made with #182 wired: what the question did (timings "movecheck", "movemade"), and every page it moved.
        let timed key (page: Page) = page.Timings.TryFind key |> Option.defaultValue 0.0
        let checkedPages = pages |> List.filter (fun (_, _, page, _, _) -> timed "movecheck" page > 0.0)

        if not checkedPages.IsEmpty then
            let seconds = checkedPages |> List.map (fun (_, _, page, _, _) -> timed "movecheck" page) |> List.sort
            let at (share: float) = seconds[min (seconds.Length - 1) (int (share * float seconds.Length))]
            let made = pages |> List.filter (fun (_, _, page, _, _) -> timed "movemade" page > 0.0)

            printfn
                "  #182 wired: asked on %d pages (%.1f%%), seconds p50 %.2f p95 %.2f; moved the party on %d:"
                checkedPages.Length
                (100.0 * float checkedPages.Length / float (max 1 pages.Length))
                (at 0.5)
                (at 0.95)
                made.Length

            for scenario, seed, page, _, _ in made do
                let place =
                    page.Events
                    |> List.tryPick (function
                        | LocationCreated location -> Some location.Name
                        | _ -> None)

                printfn "  MADE %s s%d p%d -> %A | %s | %s" scenario seed page.Number place page.Input page.Beat

        if rows then
            for scenario, seed, page, _, _ in dropped do
                let beat = if page.Beat.Length > 160 then page.Beat.Substring(0, 160) + "..." else page.Beat
                printfn "  dropped %s s%d p%d | %s | %s" scenario seed page.Number page.Input beat

        if rows then
            for scenario, seed, page, moved, question in asked do
                let beat = if page.Beat.Length > 160 then page.Beat.Substring(0, 160) + "..." else page.Beat
                printfn "  %s s%d p%d moved=%b %s | %s | %s" scenario seed page.Number moved (offered question.Value) page.Input beat
