// #383, part 2: the saved pages to play on from. A page counts when this build's rule would ask about a foe of the plan there
// (Dangers.question), and the build before would not: so it is the first such page of its story. One for each foe and opening
// page; not the stories read for the design (play-28b), nor the cheating runs. A seeded draw. No model. Build first.
// dotnet fsi select.fsx <first run stamp> <how many> <scenario folder>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core

let first, most, folder = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let openingOf (scenario: string) =
    Directory.GetFiles(Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "scenarios"), $"{scenario}.json", SearchOption.AllDirectories)
    |> Array.tryHead
    |> Option.map (fun file -> JsonDocument.Parse(File.ReadAllText file).RootElement.GetProperty("opening").GetString())

/// The first page after which this build asks about a foe of the plan, and the foe. The page's own plot step is left out,
/// as playing on takes it again: the foe was of the plan before it.
let firstPage (name: string) story =
    Saved.turns (name, story)
    |> Seq.tryPick (fun turn ->
        let pages = turn.Earlier @ [ { turn.Page with Plotted = None; Arced = None } ]
        let world = Evolve.ofPages pages

        match Dangers.question pages with
        | Some(Dangers.Threatens foe) when Dangers.isCast world foe.Id && world.Combat.IsNone ->
            Some(turn.Page.Number, foe.Name)
        | _ -> None)

let found =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName run

          if String.CompareOrdinal(name, first) >= 0 && not (name.Contains "play-28b") && not (name.Contains "hunt") then
              match (try RPGGen.Eval.StoryJudge.readStories run with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok stories ->
                  for story in stories |> List.filter (fun story -> story.Pages.Length > 3) do
                      // A scenario that is not in this repo has no opening to play on under.
                      match firstPage name story, openingOf story.Scenario with
                      | Some(page, foe), Some opening ->
                          name, story.Scenario, story.Seed, page, foe, story.Pages.Head.Narration, opening
                      | _ -> () ]

printfn "stories with such a page %d" found.Length
let random = Random 383

let drawn =
    found
    |> List.groupBy (fun (_, _, _, _, foe, opening, _) -> foe, opening)
    |> List.map (fun (_, these) -> List.head these)
    |> List.map (fun one -> random.Next(), one)
    |> List.sortBy fst
    |> List.map snd

printfn "of different foes and openings %d" drawn.Length
Directory.CreateDirectory folder |> ignore

for index, (run, scenario, seed, page, foe, _, opening) in drawn |> List.indexed do
    let isIn = index < most
    let goes = if isIn then $" -> plan-foe-{index + 1:D2}" else ""
    printfn "%s %s s%d p%d %s (%s)%s" run scenario seed page foe opening goes

    if isIn then
        let start = {| Page = page; Run = run; Scenario = scenario; Seed = seed |}
        let scenarioFile = {| from = start; opening = opening; persona = "cooperative"; turns = 8 |}

        File.WriteAllText(
            Path.Combine(folder, $"plan-foe-{index + 1:D2}.json"),
            JsonSerializer.Serialize(scenarioFile, JsonSerializerOptions(WriteIndented = true)) + "\n"
        )

File.WriteAllLines(
    Path.Combine(__SOURCE_DIRECTORY__, "foes.tsv"),
    [ for index, (_, _, _, page, foe, _, _) in List.indexed (List.truncate most drawn) ->
          $"plan-foe-{index + 1:D2}\t{page}\t{foe}" ]
)
