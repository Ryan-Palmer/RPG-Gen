// #590, 31 December: which of the labelled two-act lines the plain-look rule lets go. No model.
//   dotnet fsi spikes/refusals-590/plain.fsx     (build tests/RPGGen.Core.Tests first)
#I "../../tests/RPGGen.Core.Tests/bin/Debug/net11.0"
#r "RPGGen.Core.dll"

open System.IO
open System.Text.Json
open RPGGen.Core

for line in File.ReadLines(Path.Combine(__SOURCE_DIRECTORY__, "lines-seen.jsonl")) do
    let row = (JsonDocument.Parse line).RootElement
    let text (name: string) = row.GetProperty(name).GetString()

    if Mundane.isPlainLook (text "Input") (text "Intent") then
        printfn "%s %s | %s | %s" (text "Kind") (text "Id") (text "Input") (text "Intent")
