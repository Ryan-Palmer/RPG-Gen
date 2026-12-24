// #303: the seen set (told-labels.txt) as items and labels for ask.fsx. Only pages with one clue on offer. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let here name = Path.Combine(__SOURCE_DIRECTORY__, name)
let rows =
    File.ReadAllLines(here "told-labels.txt") |> List.ofArray |> List.map _.Split(' ')
    |> List.choose (fun p ->
        match p[5], p[7], p[1] with
        | "W", "W", "found" -> Some("kept", p[3])
        | "W", "W", _ -> Some("told", p[3])
        | "N", "N", group when group <> "found" -> Some("nottold", p[3])
        | _ -> None)
let made =
    [ for run, ids in rows |> List.groupBy (fun (_, id) -> (id.Split '|')[0]) do
          let stories = Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) |> Result.defaultWith (failwithf "%A")
          for label, id in ids do
              let key = id.Split '|'
              let _, _, pages = stories |> List.find (fun (story, seed, _) -> story = key[1] && string seed = key[2])
              let page = pages |> List.find (fun page -> string page.Number = key[3])
              match Notebook.cluesOnOffer (pages |> List.takeWhile (fun other -> other.Number < page.Number) |> Evolve.ofPages) page.Number with
              | [ _, clue ] -> label, {| Id = id; Group = label; Clue = clue.Text; Input = page.Input; Beat = page.Beat; Narration = page.Narration |}
              | _ -> () ]
File.WriteAllText(here "seen-items.json", Json.serialize (List.map snd made))
File.WriteAllLines(here "seen-labels.txt", made |> List.mapi (fun index (label, _) -> $"{index + 1} {label}"))
