// #303 the blind set (docs/design/won-look.md section 6): clues on offer in runs not read before, picked by the same word
// counts as told.fsx, no clue twice. Needs labels before a run. No model.
// Usage: dotnet fsi spikes/won-look-303/blind.fsx <reading file>   -> also writes blind-items.json beside this script
#load "../refs.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let runs =
    [ "20261222-075336-249-m-dev-head"; "20261222-101011-249-m-dev-new"; "20261223-095107-286-c2-head"; "20261223-095123-286-c2-new"
      "20261221-192146-253-dev-new"; "20261220-153034-232-dev-new" ]
type Item = { Id: string; Group: string; Clue: string; Input: string; Beat: string; Narration: string }
let small = set [ "with"; "that"; "from"; "this"; "into"; "near"; "like"; "their"; "there"; "through"; "than"; "where"; "when"; "which"; "against" ]
let words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map _.Value |> Seq.filter (small.Contains >> not) |> Seq.map (fun word -> word.Substring(0, min 5 word.Length)) |> set
let share (clue: string) (text: string) = let asked = words clue in float (Set.intersect asked (words text)).Count / float (max 1 asked.Count)
let items =
    [ for run in runs do
          match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
          | Error problem -> failwithf "%A" problem
          | Ok stories ->
              for story, seed, pages in stories do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  for before, after, page in List.zip3 (List.truncate pages.Length worlds) (List.tail worlds) pages do
                      if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone then
                          for _, clue in Notebook.cluesOnOffer before page.Number do
                              let found = after.Notebook.Secrets |> List.exists (_.Clues >> List.exists (fun kept -> kept.Text = clue.Text && kept.FoundOn = Some page.Number))
                              let noted = page.Events |> List.choose (function LoreAdded text | FactSet(_, text) -> Some(share clue.Text text) | _ -> None) |> List.fold max 0.0
                              { Id = $"{run}|{story}|{seed}|{page.Number}"; Clue = clue.Text; Input = page.Input; Beat = page.Beat; Narration = page.Narration
                                Group = if found then "found" elif noted >= 0.6 || share clue.Text page.Narration >= 0.5 then "screened" else "other" } ]
    |> List.randomShuffleWith (System.Random 3031)
    // A clue on several pages keeps its rarest kind of page.
    |> List.sortBy (fun item -> List.findIndex ((=) item.Group) [ "screened"; "other"; "found" ])
    |> List.distinctBy (fun item -> item.Clue)
printfn "%A" (items |> List.countBy _.Group)
let take group count = items |> List.filter (fun item -> item.Group = group) |> List.truncate count
let picked = take "screened" 90 @ take "other" 50 @ take "found" 36 |> List.randomShuffleWith (System.Random 3032)
File.WriteAllText(Path.Combine(__SOURCE_DIRECTORY__, "blind-items.json"), Json.serialize picked)
let flat (text: string) = text.ReplaceLineEndings " "
File.WriteAllLines(fsi.CommandLineArgs[1], picked |> List.mapi (fun index item -> $"## C{index + 1:D3}\nCLUE: {item.Clue}\nBEAT: {flat item.Beat}\nPAGE: {flat item.Narration}\n"))
printfn "%A" (picked |> List.countBy _.Group)
