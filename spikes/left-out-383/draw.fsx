// #383: draws the cases for the blind readers from collect.fsx's rows, and sets others aside unread. No model.
// dotnet fsi draw.fsx <rows.tsv> <sheet folder: story text, never commit>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs |> Array.skip 1

let rows =
    File.ReadAllLines args[0]
    |> Array.skip 1
    |> Array.map _.Split('\t')
    |> List.ofArray
    // In the Narrator's request. Not the stories read for #383's design, nor those of its test.
    |> List.filter (fun row -> row[8] = "True" && not (row[0].Contains "play-28b") && not (row[0].Contains "383"))

let random = Random 3834
let shuffle list = list |> List.map (fun one -> random.Next(), one) |> List.sortBy fst |> List.map snd

/// One case for each being of a story: of its rows, one drawn.
let group test =
    rows
    |> List.filter test
    |> shuffle
    |> List.distinctBy (fun (row: string array) -> row[0], row[1], row[3])

let isLeft (row: string array) = row[11] = "False"
let foes = group (fun row -> isLeft row && row[5] = "Hostile")
let others = group (fun row -> isLeft row && row[5] <> "Hostile")
let told = group (fun row -> not (isLeft row) && row[5] = "Hostile")
printfn "foes left out %d, others left out %d, foes told %d (one for each being)" foes.Length others.Length told.Length

let drawn = (foes |> List.truncate 60 |> List.map (fun row -> "foe", row)) @ (others |> List.truncate 40 |> List.map (fun row -> "other", row)) @ (told |> List.truncate 20 |> List.map (fun row -> "told", row)) |> shuffle
let cells (row: string array) = String.Join("\t", [ row[0]; row[1]; row[2]; row[3]; row[4]; row[5]; row[10]; row[14] ])
File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "key.tsv"), [ for index, (kind, row) in List.indexed drawn -> $"{index + 1}\t{kind}\t{cells row}" ])
File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "reserve.tsv"), [ for row in foes |> List.skip (min 60 foes.Length) -> cells row ])

let stories =
    drawn
    |> List.map (fun (_, row) -> row[0])
    |> List.distinct
    |> List.map (fun run -> run, (match RPGGen.Eval.StoryJudge.readStories (Path.Combine("I:/Repos/RPGGen/evals/runs", run)) with Ok found -> found | Error error -> failwith $"{error}"))
    |> Map.ofList

Directory.CreateDirectory args[1] |> ignore

for part, cases in drawn |> List.indexed |> List.splitInto 3 |> List.indexed do
    let text =
        [ for index, (_, row) in cases do
              let story = stories[row[0]] |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[1])
              let number, since = int row[2], int row[14]
              // From three pages before, and the page that last told of the being with the one after it.
              let wanted = Set.ofList ([ number - 3 .. number + 2 ] @ (if since > 0 then [ number - since; number - since + 1 ] else []))
              let pages = story.Pages |> List.filter (fun page -> wanted.Contains page.Number)
              yield $"\n\n################ CASE {index + 1}: {row[4]} ################"
              for before, page in List.zip (None :: (pages |> List.map Some |> List.truncate (pages.Length - 1))) pages do
                  match before with
                  | Some before when page.Number > before.Number + 1 -> yield $"\n(pages {before.Number + 1} to {page.Number - 1} are left out)"
                  | _ -> ()
                  let title = if page.Number = number then "THE PAGE" elif page.Number < number then "before" else "after"
                  yield $"\n--- CASE {index + 1}, page {page.Number}: {title} ---\nThe player wrote: {page.Input}\n\n{page.Narration}" ]

    File.WriteAllText(Path.Combine(args[1], $"cases-{part + 1}.txt"), String.Join("\n", text))
