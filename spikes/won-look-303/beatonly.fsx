// #303: recorded finds whose clue is in the beat and hardly on the page (word counts), in the blind runs. Written as items for
// ask.fsx, to be read before use. No model. Usage: dotnet fsi spikes/won-look-303/beatonly.fsx
#load "../refs.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let runs =
    [ "20261222-075336-249-m-dev-head"; "20261222-101011-249-m-dev-new"; "20261223-095107-286-c2-head"; "20261223-095123-286-c2-new"
      "20261221-192146-253-dev-new"; "20261220-153034-232-dev-new" ]
let words (text: string) = Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map (fun found -> found.Value.Substring(0, min 5 found.Length)) |> set
let share (clue: string) (text: string) = let asked = words clue in float (Set.intersect asked (words text)).Count / float (max 1 asked.Count)
let items =
    [ for run in runs do
          let stories = Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) |> Result.defaultWith (failwithf "%A")
          for story, seed, pages in stories do
              for clue in (Evolve.ofPages pages).Notebook.Secrets |> List.collect _.Clues do
                  match pages |> List.tryFind (fun page -> clue.FoundOn = Some page.Number) with
                  | Some page when share clue.Text page.Beat >= 0.5 && share clue.Text page.Narration < 0.4 ->
                      {| Id = $"{run}|{story}|{seed}|{page.Number}"; Group = "beatonly"; Clue = clue.Text; Input = page.Input; Beat = page.Beat; Narration = page.Narration |}
                  | _ -> () ]
    |> List.distinctBy _.Clue
File.WriteAllText(Path.Combine(__SOURCE_DIRECTORY__, "beatonly-items.json"), Json.serialize items)
for index, item in List.indexed items do printfn "## %d\nCLUE: %s\nBEAT: %s\nPAGE: %s\n" (index + 1) item.Clue item.Beat (item.Narration.ReplaceLineEndings " ")
