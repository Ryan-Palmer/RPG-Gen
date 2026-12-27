#r "../../.run/told498/bin/RPGGen.Core.dll"
#r "../../.run/told498/bin/RPGGen.Engine.dll"
#r "../../.run/told498/bin/RPGGen.Eval.dll"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// #498: builds that are v2 or landed, since people speak on the page (#379). Failed arms are left out.
let chosen =
    [ "20261224-131412-379-dev-a-new"; "20261224-132458-379-dev-b-new"
      "20261224-222109-481-night-1"; "20261224-222922-481-night-2"; "20261224-223655-481-night-3"; "20261224-224535-481-night-4"
      "20261225-000030-339-head-a"; "20261225-010943-339-head-b"
      "20261225-000235-393-play-long-new"; "20261225-002617-393-play-dev-new"; "20261225-005015-393-d6-head"; "20261225-005648-393-d6-new"
      "20261225-034614-339b-head-s2"; "20261225-035938-339b-head-s3"; "20261225-040813-339b-head-s4"
      "20261225-050106-380-head-s1"; "20261225-052211-380-head-s2"; "20261225-054350-380-head-s3"
      "20261225-064808-end288-compass-1"; "20261225-072710-end288-bell-1"; "20261225-075208-end288-greyhollow-1"
      "20261225-083800-end288-compass-2"; "20261225-094312-end288-bell-2"; "20261225-102807-end288-greyhollow-2"
      "20261225-092909-511-stories-head"; "20261225-111252-511-stories2-head" ]
type Story = { Key: string; Run: string; Scenario: string; Pages: Page list }
let stories =
    chosen
    |> List.collect (fun run ->
        File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (fun ((scenario, _), saved) -> run, scenario, saved |> List.map _.Page |> List.sortBy _.Number))
    |> List.filter (fun (_, _, pages) -> pages.Length >= 12)
    |> List.distinctBy (fun (_, _, pages) -> pages |> List.map _.Narration |> List.truncate 6)
    |> List.mapi (fun index (run, scenario, pages) -> { Key = $"S{index + 1:D2}"; Run = run; Scenario = scenario; Pages = pages })
let worldAfter (story: Story) number = story.Pages |> List.filter (fun page -> page.Number <= number) |> Evolve.ofPages
