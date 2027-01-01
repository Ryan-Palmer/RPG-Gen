// Runs on commit 6c1a11b62 only: the rule missed its mark and is no longer in the code.
// `OnlyAsks.isPlain` on typed lines that nobody saw while it was written. Marks: marks.md. No model.
//   dotnet fsi spikes/coin-unasked/blind.fsx spikes/coin-unasked/blind.json
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Line = { id: string; input: string; kind: string }

let judged =
    [ for line in
          Json.deserialize<Line list> (File.ReadAllText fsi.CommandLineArgs[1])
          |> Result.defaultWith (failwithf "%A") do
          let isPlain = OnlyAsks.isPlain line.input
          printfn "%s | %s | %s | %s" line.id line.kind (if isPlain then "only asks" else "-") line.input
          line.kind, isPlain ]

for (kind, isPlain), found in judged |> List.countBy id |> List.sort do
    printfn "%s: taken for a mere question %b: %d" kind isPlain found
