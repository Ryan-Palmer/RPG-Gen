// docs/design/aim.md section 4: the 24 cuts, drawn before any run. No model. From the repository root:
// dotnet build RPGGen.slnx, then: dotnet fsi spikes/aim-469/draw.fsx
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          // Not this count's own runs, which other marks read.
          if (name.StartsWith "20261224" || name.StartsWith "20261225") && File.Exists file then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for scenario, seed, pages in found do
                      let pages = List.ofSeq pages

                      // A whole story from page 0 as the app plays one: it has a plan, and it does not open in a fight.
                      if
                          pages.Length > 12
                          && pages.Head.Number = 0
                          && (scenario.StartsWith "compass"
                              || scenario.StartsWith "bell"
                              || scenario.StartsWith "greyhollow")
                          && (Evolve.ofPages pages).Arc.IsSome
                          && (Evolve.ofPages [ pages.Head ]).Combat.IsNone
                          && pages |> List.forall (fun page -> page.Number > 12 || page.Round.IsNone)
                      then
                          {| Run = name
                             Scenario = scenario
                             Seed = seed |} ]

let private rng = Random 469

let private shuffled items =
    items |> List.map (fun item -> rng.Next(), item) |> List.sortBy fst |> List.map snd

// One story of each scenario first, then a second of each, and so on.
let private spread =
    stories
    |> shuffled
    |> List.groupBy _.Scenario
    |> List.collect (fun (_, group) -> group |> List.mapi (fun turn story -> turn, story))
    |> List.sortBy fst
    |> List.map snd

printfn "%d stories, %d scenarios" stories.Length (stories |> List.distinctBy _.Scenario).Length

// Added before any model run: the first 24 held only 3 cuts where the heroes have an aim. Twelve later cuts.
let private used =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "set.tsv"))
    |> Array.map (fun line ->
        let cells = line.Split '\t'
        cells[1], cells[2], cells[3])
    |> Set.ofArray

let private cuts =
    spread
    |> List.filter (fun story -> not (used.Contains(story.Run, story.Scenario, string story.Seed)))
    |> List.truncate 12
    |> List.mapi (fun index story -> $"{index + 25}\t{story.Run}\t{story.Scenario}\t{story.Seed}\t12")

File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "set-later.tsv"), cuts)
cuts |> List.iter (printfn "%s")
