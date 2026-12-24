// The seen set of the lack question (#456): the lines of count.fsx's out.tsv that this build's check still refuses, with
// their labels, as evals/labelled/lack-blind.jsonl has them.   dotnet fsi spikes/wrong-refusals/seen.fsx <out.tsv> <labels.txt> <set.jsonl>
#load "../refs.fsx"

open System.IO
open RPGGen.Engine

let table, labels, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let label =
    Map
        [ for line in File.ReadAllLines labels do
              match line.Split ' ' |> List.ofArray with
              | name :: numbers -> for number in numbers do int number, name
              | [] -> () ]

File.WriteAllLines(
    out,
    File.ReadAllLines table
    |> Array.map _.Split('\t')
    |> Array.filter (fun cells -> cells[1] = "True")
    |> Array.mapi (fun index cells ->
        let why = label[index + 1]
        Json.serialize
            {| Id = $"s{index + 1:D2}"
               Kind = (match why with "right" | "other weapon" | "otherweapon" -> "REFUSE" | "story" -> "UNJUDGED" | _ -> "PLAY")
               Why = why
               Hero = cells[4]
               Carries = cells[8].Split(", ", System.StringSplitOptions.RemoveEmptyEntries)
               Input = cells[7]
               Intent = cells[6]
               Thing = cells[5].Substring(cells[4].Length + " has no ".Length) |}))
