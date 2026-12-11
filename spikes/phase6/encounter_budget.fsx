// #134, offline: how often saved stories brought on Hostile creatures over the SRD High encounter budget, and what
// the soft cap (one over-budget foe a chapter, up to 1.5 times the budget; Ryan, 10 Dec) would let through. Uses this build's Encounter (the rule's own
// functions) over the stored events, and replays each turn page's first Resolver answer through Decide with the
// budget on. Approximate: the replay applies the ops to the world before the page, without the page's mechanics
// events, time or dice; later pages are as stored (a refused foe's repair would change them). Usage, after
// `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/phase6/encounter_budget.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Arrival =
    { Story: string
      Page: int
      Chapter: int
      Name: string
      Block: string
      Xp: int
      Budget: int
      Spent: int
      WithinCeiling: bool
      Turned: bool }

let isBudget (rejection: Rejection) =
    rejection.Errors |> List.exists _.StartsWith("over the encounter budget")

let measure (folder: string) =
    let stories =
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line ->
            match Json.deserialize<Runner.SavedPage> line with
            | Ok saved -> saved
            | Error error -> failwith error)
        |> List.groupBy (fun saved -> $"{saved.Scenario} s{saved.Seed}")
        |> List.map (fun (story, saved) -> story, saved |> List.map _.Page |> List.sortBy _.Number)

    let perStory (story: string, pages: Page list) =
        let befores =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.take pages.Length

        let chapters = Chapters.ofPages pages

        let chapterOf (number: int) =
            chapters |> List.filter (fun chapter -> chapter.First <= number) |> List.last |> _.Number

        let arrivals =
            List.zip pages befores
            |> List.filter (fun (page, _) -> page.Number > 0)
            |> List.collect (fun (page, before) ->
                Encounter.overBudgetArrivals High before page
                |> List.map (fun (character, broke) ->
                    { Story = story
                      Page = page.Number
                      Chapter = chapterOf page.Number
                      Name = character.Name
                      Block = defaultArg character.StatBlock "commoner"
                      Xp = Encounter.xp character
                      Budget = broke.Budget
                      Spent = broke.Spent
                      WithinCeiling = broke.WithinCeiling
                      Turned = before.Characters.ContainsKey character.Id }))

        // First attempts replayed with the budget on: Strict everywhere (a hard cap), and the soft cap, whose
        // allowance is spent by the replay itself, chapter by chapter.
        let replay =
            List.zip pages befores
            |> List.filter (fun (page, _) -> page.Number > 0 && page.Round.IsNone)
            |> List.fold
                (fun (used: Set<int>, hard, soft) (page, before) ->
                    let ops = page.FirstOps |> Option.defaultValue page.Requested
                    let chapter = chapterOf page.Number

                    let context budget : Decide.Ctx =
                        { Rng = Rng.fixedRolls [ 10 ]
                          AttackedThisPage = Set.empty
                          MayStopFighting = Set.empty
                          Budget = budget }

                    let _, _, strict = Decide.applyOps (context (Decide.Budget.Strict High)) before ops

                    let budget =
                        if used.Contains chapter then
                            Decide.Budget.Strict High
                        else
                            Decide.Budget.OneOver High

                    let _, events, softRejected = Decide.applyOps (context budget) before ops

                    let spent =
                        { page with
                            Events = events
                            Asides = None
                            Requested = ops
                            Rejected = softRejected }
                        |> Encounter.overBudgetArrivals High before
                        |> List.isEmpty
                        |> not

                    (if spent then used.Add chapter else used),
                    hard + (strict |> List.filter isBudget |> List.length),
                    soft + (softRejected |> List.filter isBudget |> List.length))
                (Set.empty, 0, 0)
            |> fun (_, hard, soft) -> hard, soft

        arrivals, replay, pages |> List.filter (fun page -> page.Number > 0) |> List.length

    let results = stories |> List.map perStory
    let arrivals = results |> List.collect (fun (arrivals, _, _) -> arrivals)
    let turnPages = results |> List.sumBy (fun (_, _, pages) -> pages)
    let hard = results |> List.sumBy (fun (_, (hard, _), _) -> hard)
    let soft = results |> List.sumBy (fun (_, (_, soft), _) -> soft)

    // Stored arrivals under the soft cap: the first within the ceiling in each story's chapter is allowed; the rest,
    // and any over the ceiling, are refused.
    let allowed =
        arrivals
        |> List.filter _.WithinCeiling
        |> List.groupBy (fun arrival -> arrival.Story, arrival.Chapter)
        |> List.length

    printfn "%s: %d stories, %d pages after the opening" (Path.GetFileName(Path.TrimEndingDirectorySeparator folder)) stories.Length turnPages

    printfn
        "  stored Hostile arrivals over budget: %d (created %d, turned %d) in %d stories; %d within the 1.5x ceiling; soft cap lets %d through, refuses %d"
        arrivals.Length
        (arrivals |> List.filter (_.Turned >> not) |> List.length)
        (arrivals |> List.filter _.Turned |> List.length)
        (arrivals |> List.map _.Story |> List.distinct |> List.length)
        (arrivals |> List.filter _.WithinCeiling |> List.length)
        allowed
        (arrivals.Length - allowed)

    printfn "  first attempts replayed: budget refusals with a hard cap %d, with the soft cap %d" hard soft

    for arrival in arrivals do
        printfn
            "    %-22s p%-2d ch%d %-24s %-15s %4d XP (budget %d, %d there)%s%s"
            arrival.Story
            arrival.Page
            arrival.Chapter
            arrival.Name
            arrival.Block
            arrival.Xp
            arrival.Budget
            arrival.Spent
            (if arrival.WithinCeiling then "" else " over-ceiling")
            (if arrival.Turned then " turned" else "")

for folder in fsi.CommandLineArgs |> Array.tail do
    measure folder
