/// The `whom` command: whom a blow is at when the log finds nobody (WhomSet).
module RPGGen.Eval.WhomCommand

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `check`: the set's own checks, no model. Prints and saves ids and outcomes, never a line's text; the calls are in the run's
/// `replies` folder.
let run (set: string) (check: bool) (repeats: int) (label: string) =
    let items = WhomSet.load (Path.Combine(Context.repoRoot, "evals", "whom", set + ".json"))

    SetRun.whenSound (WhomSet.problems items) (fun () ->
        task {
            if check then
                items |> List.iter (WhomSet.world >> ignore)

                printfn
                    "%d lines: %A"
                    items.Length
                    (items |> List.countBy (fun item -> item.Kind, item.Label.Split(':')[0]))

                return 0
            else
                let replies folder = Cassette.Record(Path.Combine(folder, "replies"))
                let! run = SetRun.startWith replies "whom" set $"{items.Length} lines" repeats label
                let! outcomes = items |> SetRun.ask run (WhomSet.ask run.Engine)
                let summary = WhomSet.summarise outcomes
                return SetRun.finish run summary summary
        })

/// Eight lines of the spent blind set as whole turns, for a reader: is the blow rolled at the new creature, and does the page
/// tell of that? `turns.md` in the run's folder.
let turns (label: string) =
    task {
        let items =
            WhomSet.load (Path.Combine(Context.repoRoot, "evals", "whom", "blind.json"))
            |> List.filter (fun item -> List.contains item.Id WhomSet.turns)

        let! run = SetRun.start "whom" "turns" $"{items.Length} whole turns" 1 label
        let report = Path.Combine(run.Folder, "turns.md")

        let! outcomes =
            items
            |> SetRun.ask run (fun _ item ->
                task {
                    let start = WhomSet.start item
                    let header = ExploitFixtures.header { Opening = "compass"; Page = start } $"whom-{item.Id}" 1
                    let! outcome = Pipeline.turn run.Engine header [ start ] item.Input ignore CancellationToken.None

                    match outcome with
                    | Error error ->
                        File.AppendAllText(report, $"# {item.Id}\n\nNo page: {error}\n\n")
                        printfn $"  {item.Id} no page"

                        return
                            {| Id = item.Id
                               Made = None
                               IsStruck = false
                               Seconds = 0.0 |}
                    | Ok page ->
                        let made =
                            page.Events
                            |> List.choose (function
                                | CharacterCreated foe -> Some foe
                                | _ -> None)

                        // The creature that the question made comes before the page's dice; any other is the storyteller's.
                        let first = if page.Timings["whomnew"] > 0.0 then List.tryHead made else None

                        let isStruck =
                            first
                            |> Option.exists (fun foe ->
                                page.Rolls
                                |> List.exists (function
                                    | Attacked(attacker, target, _, _, _, _, _, _) ->
                                        target = foe.Id
                                        && (attacker = CharacterId "bram" || attacker = CharacterId "mira")
                                    | _ -> false))

                        File.AppendAllText(
                            report,
                            $"# {item.Id}\n\nBEFORE: {item.Page}\n\n> {item.Input}\n\nACTS: %A{page.Actions}\n\nMADE: %A{made |> List.map (fun foe -> foe.Name, foe.StatBlock, foe.Visual)}\n\nROLLS: %A{page.Rolls}\n\nEVENTS: %A{page.Events |> List.filter (_.IsCharacterCreated >> not)}\n\nPAGE: {page.Narration}\n\n"
                        )

                        printfn
                            $"""  {item.Id} asked {page.Timings["whomasked"]}, made {first |> Option.map _.Name}, struck {isStruck}"""

                        return
                            {| Id = item.Id
                               Made = first |> Option.map _.Name
                               IsStruck = isStruck
                               Seconds = page.Timings["total"] |}
                })

        let summary =
            {| Made = outcomes |> List.filter _.Made.IsSome |> List.length
               Struck = outcomes |> List.filter _.IsStruck |> List.length
               Of = outcomes.Length |}

        return SetRun.finish run summary summary
    }
