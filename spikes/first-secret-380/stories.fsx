// Needs the build of 2090e37ea: the change itself is out (docs/design/first-secret.md).
// #380 step 2, offline: saved stories to play on. Each is cut at the first page after the one that earned a truth, where
// the truth still waits both for this build and for v2, and this build has somebody to name for it.
//   dotnet fsi spikes/first-secret-380/stories.fsx <runs folder> <first run stamp> <out.jsonl>    (after building src/RPGGen.Eval)
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

type Row =
    { Run: string
      Scenario: string
      Seed: int
      Page: int
      Lead: string
      Text: string
      Names: string list
      /// The clues the players found: what the asking lines are about.
      Clues: string list
      What: string
      Needs: string list
      Input: string list
      Pages: string list
      Here: string list
      Fight: bool }

let ofStory run scenario seed (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

    List.zip pages worlds
    |> List.pairwise
    |> List.tryPick (fun ((_, before), (page, world)) ->
        let inOld truth = world.Lore |> List.exists (Copies.givesAway world truth)
        let was = StoryArc.untold before

        StoryArc.untold world
        |> List.filter (fun truth -> List.contains truth was && not (inOld truth) && (StoryArc.earnedTruth world truth).Contains "It has to do with")
        |> List.tryHead
        |> Option.bind (fun truth ->
            world.Arc
            |> Option.bind (fun arc ->
                arc.Beats
                |> List.tryFind (fun beat -> beat.Lead = truth)
                |> Option.map (fun beat ->
                    let needed = beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc)
                    let shown = pages |> List.filter (fun other -> other.Number <= page.Number)
                    let text = StoryArc.earnedTruth world truth

                    { Run = run
                      Scenario = scenario
                      Seed = seed
                      Page = page.Number
                      Lead = truth
                      Text = text
                      Names = needed |> List.filter (fun entry -> StoryArc.canAct entry.Kind) |> List.map _.Name
                      Clues =
                        world.Notebook.Secrets
                        |> List.filter (fun secret -> secret.Truth = truth)
                        |> List.collect _.Clues
                        |> List.filter _.FoundOn.IsSome
                        |> List.map _.Text
                      What = beat.What
                      Needs = needed |> List.map (fun entry -> $"{entry.Name}: {entry.Role}")
                      Input = shown |> List.map _.Input
                      Pages = shown |> List.map _.Narration
                      Here = World.present world |> List.filter (fun one -> one.Life <> Dead) |> List.map _.Name
                      Fight = world.Combat.IsSome }))))

let saved folder =
    let file = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists file) then
        []
    else
        File.ReadLines file
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.choose (fun ((scenario, seed), pages) ->
            ofStory (string (Path.GetFileName folder)) scenario seed (pages |> List.map _.Page |> List.sortBy _.Number))

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> string (Path.GetFileName folder) >= since && string (Path.GetFileName folder) < "2027")
    |> Array.Parallel.collect (saved >> List.toArray)
    |> Array.toList
    |> List.distinctBy _.Lead

File.WriteAllLines(out, rows |> List.map Json.serialize)
printfn $"{rows.Length} stories"
