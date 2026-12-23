// #325, offline and read-only (no model): applies the first answers of saved story runs again with the build in
// `.run/replay-325` and writes one line per page: what was refused, dropped, accepted, and the events. Run it once per
// build (head, then new) and compare with compare.mjs. The world the answer met is the pages before it plus the page's own
// events up to its first clock event (a rest page has none, so it is left out); dice are seeded, the same for each build.
// Usage: dotnet fsi replay.fsx <out.jsonl> [<first run stamp>] [<last run stamp>]   (copy a build to .run/replay-325 first)
#r "../../.run/replay-325/RPGGen.Core.dll"
#r "../../.run/replay-325/RPGGen.Engine.dll"
#r "../../.run/replay-325/FSharp.SystemTextJson.dll"
#r "../../.run/replay-325/RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let argument index fallback =
    fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue fallback

let since, until = argument 2 "20261220-150000", argument 3 "20261223-124000"
let runs = "I:/Repos/RPGGen/evals/runs"

// The dropped ops, on a build that has them.
let dropped (attempt: Resolve.Attempt) =
    match typeof<Resolve.Attempt>.GetProperty "IdleDropped" |> Option.ofObj with
    | Some property -> property.GetValue attempt :?> Op list
    | None -> []

let hash (world: World) =
    Json.serialize world
    |> System.Text.Encoding.UTF8.GetBytes
    |> System.Security.Cryptography.SHA256.HashData
    |> System.Convert.ToHexString

let isClock (event: Event) =
    match event with
    | TimeAdvanced _
    | SecondsPassed _ -> true
    | _ -> false

let replayed (pages: Page list) index =
    let page = pages[index]
    let earlier = List.take index pages
    let before = Evolve.ofPages earlier

    page.Events
    |> List.tryFindIndex isClock
    |> Option.map (fun clock ->
        let mechanics: Mechanics.Outcome =
            { World = Evolve.fold before (List.take clock page.Events)
              Rolls = page.Rolls
              Events = List.take clock page.Events
              Attacked = Set.empty
              Rested = false
              Played = page.Actions |> List.map (fun action -> action, page.Rolls) }

        let context: Decide.Context =
            { Rng = Rng.seeded 325UL
              AttackedThisPage = Set.empty
              Denials =
                if page.Round.IsSome then None else Some(Denials.ofPage before mechanics.Played)
              MayStopFighting = Set.empty
              RoundPage = page.Round.IsSome
              Budget = Decide.budgetFor Encounter.defaultTier earlier }

        let ops = page.FirstOps |> Option.defaultValue page.Requested

        let raw: Resolution =
            { Beat = page.Beat
              Time = Moments 6
              Ops = ops
              Illustration = page.Shot |> Option.defaultValue { Shot = ""; Mood = "" }
              Summary = page.Summary }

        let attempt = Resolve.attempt context before mechanics page.Input raw

        {| Refused = attempt.Rejected
           Dropped = dropped attempt
           Accepted = attempt.Accepted |> List.map fst
           Events = attempt.Events
           World = hash attempt.World
           Saved = page.FirstRejected |> Option.defaultValue page.Rejected
           Repaired = page.Repaired |})

let out = new StreamWriter(argument 1 "replay.jsonl")

for run in Directory.GetDirectories runs |> Array.sort do
    let name = Path.GetFileName run |> string

    if name >= since && name < until && File.Exists(Path.Combine(run, "pages.jsonl")) then
        // Some folders hold another shape of pages.jsonl (no Scenario), or another build's pages.
        let saved =
            File.ReadLines(Path.Combine(run, "pages.jsonl"))
            |> Seq.filter (fun line -> line.Trim() <> "")
            |> Seq.map Json.deserialize<Scorecard.SavedPage>
            |> Seq.choose (function
                | Ok page -> Some page
                | Error _ ->
                    out.WriteLine(Json.serialize {| Run = name; Unread = true |})
                    None)
            |> Seq.toList

        for (scenario, seed), story in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
            let pages = story |> List.map _.Page |> List.sortBy _.Number

            for index in 1 .. pages.Length - 1 do
                match replayed pages index with
                | Some page ->
                    out.WriteLine(
                        Json.serialize
                            {| Run = name
                               Scenario = scenario
                               Seed = seed
                               Number = pages[index].Number
                               Page = page |}
                    )
                | None -> out.WriteLine(Json.serialize {| Run = name; Rest = true; Repaired = pages[index].Repaired |})

out.Dispose()
