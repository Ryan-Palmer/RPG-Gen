// #563: for the pages named in a file (run <tab> story <tab> page), who is there by the log, with life, and what the beats say of them after.
//   dotnet fsi follow.fsx <list.tsv> <out.txt> [<pages after>]
#load "count-read.fsx"
open System
open System.IO
open RPGGen.Core
open ``Count-read``

let args = List.ofArray fsi.CommandLineArgs |> List.skip 1
let after = match args with | [ _; _; n ] -> int n | _ -> 4
let text =
    File.ReadAllLines args[0]
    |> Array.filter (fun line -> line.Contains '\t')
    |> Array.map _.Split('\t')
    |> Array.Parallel.collect (fun parts ->
        let run, story, number = parts[0], parts[1], int parts[2]
        let file = if run.StartsWith "OWN " then $".run/dead-563/stories/{run[4..]}/pages.jsonl" else $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
        let pages = read file |> List.find (fst >> (=) story) |> snd
        let worlds = pages |> List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty |> List.tail
        [| $"\n######## {run} {story} p{number} of {pages.Length - 1}"
           for page, world in List.zip pages worlds do
               if page.Number >= number - 1 && page.Number <= number + after then
                   let people =
                       world.Characters.Values
                       |> Seq.filter (fun person -> not (List.contains person.Id world.Party) && person.Location = world.PartyLocation)
                       |> Seq.map (fun person -> $"{person.Name}={person.Life} {person.Hp.Current}/{person.Hp.Max}")
                       |> String.concat ", "
                   let heroes = world.Party |> List.map (fun id -> $"{world.Characters[id].Name}={world.Characters[id].Life}") |> String.concat ","
                   let round = if page.Round.IsSome then " ROUND" else ""
                   $"--- p{page.Number}{round} [{people}] ({heroes})\nIN {page.Input}\nBEAT {page.Beat}"
                   if page.Number = number then $"PAGE {page.Narration}" |])
File.WriteAllLines(args[1], text)
