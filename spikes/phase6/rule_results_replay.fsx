// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/phase6/rule_results_replay.fsx <story run folder> [...]
#load "../refs.fsx"
// #133 offline replay: each saved turn page (not a round page) of a story run, its mechanics re-rolled from the page
// seed and its final ops applied with this build's Pipeline.attempt; counts what the new rules add or drop.

open System.IO
open RPGGen.Core
open RPGGen.Engine

let xpIn (events: Event list) =
    events
    |> List.sumBy (function
        | XpGained(_, amount) -> amount
        | _ -> 0)

let replay (folder: string) =
    let saved =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<RPGGen.Eval.Runner.SavedPage> line with
            | Ok page -> page
            | Error error -> failwith error)

    let stories = saved |> List.groupBy (fun line -> line.Scenario, line.Seed)

    let perPage =
        [ for (scenario, seed), lines in stories do
              let pages = lines |> List.map _.Page

              for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  if page.Round.IsNone then
                      let before = Evolve.ofPages (List.take index pages)
                      let rng = Rng.forPage (uint64 seed) page.Number
                      let mechanics = Mechanics.run rng before page.Actions
                      let sameRolls = mechanics.Rolls = page.Rolls

                      let context: Decide.Ctx =
                          { Rng = rng
                            AttackedThisPage = mechanics.Attacked
                            MayStopFighting = Set.empty }

                      let answer: Resolution =
                          { Beat = page.Beat
                            Time = Moments 6
                            Ops = page.Requested
                            Illustration = { Shot = ""; Mood = "" }
                            Summary = page.Summary }

                      let applied = Pipeline.attempt context before mechanics page.Input answer
                      let savedXp = xpIn page.Events
                      let newXp = xpIn (mechanics.Events @ applied.Events)

                      let ruled =
                          mechanics.Events
                          |> List.filter (function
                              | ConditionAdded(_, (Prone | Grappled), _) -> true
                              | ItemDestroyed(_, reason) -> reason = Rulings.drunkReason
                              | _ -> false)

                      yield scenario, seed, page.Number, sameRolls, savedXp, newXp, ruled, applied.RuleDropped @ applied.PriceFixed ]

    let total select = perPage |> List.sumBy select
    let name = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

    printfn
        "%s: turn pages %d (rolls reproduced %d); XP saved %d -> replayed %d; code conditions/potions %d; ops dropped by rule or prices fixed %d"
        name
        perPage.Length
        (perPage |> List.filter (fun (_, _, _, same, _, _, _, _) -> same) |> List.length)
        (total (fun (_, _, _, _, xp, _, _, _) -> xp))
        (total (fun (_, _, _, _, _, xp, _, _) -> xp))
        (total (fun (_, _, _, _, _, _, ruled, _) -> ruled.Length))
        (total (fun (_, _, _, _, _, _, _, dropped) -> dropped.Length))

    for scenario, seed, number, same, savedXp, newXp, ruled, dropped in perPage do
        if savedXp <> newXp || not ruled.IsEmpty || not dropped.IsEmpty then
            printfn
                "  %s s%d p%d rolls %s XP %d -> %d; code %A; dropped %A"
                scenario
                seed
                number
                (if same then "same" else "DIFFER")
                savedXp
                newXp
                ruled
                dropped

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    try
        replay folder
    with error ->
        printfn "%s: %s" folder error.Message
