/// #392: the 59 labelled refusals asked again of this build's object check: which are let go. Marks 1 and 2 of
/// docs/design/false-claims.md. No model. dotnet fsi spikes/false-claims-392/light.fsx
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let labels = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels.tsv")) |> Array.skip 1 |> Array.map _.Split('\t') |> List.ofArray
let runs = labels |> List.map (fun row -> row[0]) |> set
let turns = Saved.stories "I:/Repos/RPGGen/evals/runs" |> List.ofSeq |> List.filter (fun (run, _) -> runs.Contains run) |> List.collect Saved.turns

let asked =
    [ for row in labels do
          let turn = turns |> List.find (fun turn -> turn.Run = row[0] && turn.Story = row[1] && turn.Page.Number = int row[2])
          let name, thing = let parts = row[4].Split(" has no ", 2) in parts[0], parts[1]
          let hero = turn.Before.Characters.Values |> Seq.find (fun character -> character.Name = name)
          row, Objects.check turn.Before hero turn.Page.Input (Some thing) ]

for kind in [ "party-has-light"; "another-light"; "-" ] do
    let mine = asked |> List.filter (fun (row, _) -> row[6] = kind)
    printfn "%s: %d, let go %d, same words %d" kind mine.Length (mine |> List.filter (snd >> _.IsNone) |> List.length) (mine |> List.filter (fun (row, answer) -> answer = Some row[4]) |> List.length)
    for row, answer in mine do
        if (kind = "party-has-light") = (answer = Some row[4]) then printfn "  against the mark: %s %s p%s %s -> %A" row[0] row[1] row[2] row[4] answer
