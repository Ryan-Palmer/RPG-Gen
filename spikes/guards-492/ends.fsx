// How each played stand-off of a guards-492 run went on: did an act count as the answer, and did a fight begin? No model.
// Usage: dotnet fsi ends.fsx <run folder> <out.txt>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1

let rows =
    [ for scenario, _, pages in Images.readSet (Path.Combine(args[0], "pages.jsonl")) |> Result.defaultValue [] do
          let last = List.last pages
          let before = pages |> List.truncate (pages.Length - 1)
          let world = Evolve.ofPages before
          let danger = Dangers.live before world
          let isFought = last.Events |> List.exists _.IsFightBegan

          {| Story = string scenario; Page = last.Number; Last = last; Live = danger.IsSome
             Stage = world.Notebook.Danger |> Option.map _.Stage
             Next = (Evolve.ofPages pages).Notebook.Danger |> Option.map _.Stage
             Obeyed = Dangers.obeyed last.Actions; Fought = isFought
             ByParty = last.Actions |> List.exists (fun action -> action.Kind.IsAttack) |} ]

for row in rows do
    printfn "%s p%d live %b %A -> %A | obeyed %b fight %b by party %b | %A" row.Story row.Page row.Live row.Stage row.Next row.Obeyed row.Fought row.ByParty (row.Last.Actions |> List.map _.Kind) 

for name, group in rows |> List.groupBy (fun row -> row.Story.Split('-')[0]) do
    let counted = group |> List.filter _.Live
    printfn "%s: %d pages, %d count; answer %d, fight %d" name group.Length counted.Length (counted |> List.filter _.Obeyed |> _.Length) (counted |> List.filter _.Fought |> _.Length)

File.WriteAllLines(args[1], [| for row in rows do $"=== {row.Story} obeyed {row.Obeyed} fight {row.Fought}"; $"> {row.Last.Input}"; row.Last.Narration |])
