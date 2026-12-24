// #428, no model: the third rule of rules.fsx on 20 lines written before it was run on them (lines.json).
// The worst case for a thing: the Interpreter has named the goblin as the target of every line.
// Build src/RPGGen.Eval first. dotnet fsi spikes/foe-or-thing-428/lines.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let withoutOwners (words: string) = Regex.Replace(words, @"\b[\w-]+['’]s\b", " ")
let staysAttack (words: string) = Cues.namesSomeone "Goblin Lookout" "goblin-lookout" (withoutOwners words)

let lines =
    JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "lines.json"))).RootElement.EnumerateArray()
    |> Seq.map (fun line ->
        let text (name: string) = string (line.GetProperty(name).GetString())
        text "Id", text "Meant", text "Input")
    |> Seq.toList

for id, meant, input in lines do
    let ruled = if staysAttack input then "foe" else "thing"
    printfn $"""{if ruled = meant then "ok  " else "MISS"} {id} meant {meant}, ruled {ruled}: {input}"""

for meaning in [ "foe"; "thing" ] do
    let own = lines |> List.filter (fun (_, meant, _) -> meant = meaning)
    let right = own |> List.filter (fun (_, _, input) -> staysAttack input = (meaning = "foe"))
    printfn $"{meaning}: {right.Length} of {own.Length} right"
