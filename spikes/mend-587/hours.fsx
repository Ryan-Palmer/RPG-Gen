// Fault 30: lines that name how long an act lasts, and the time that passed. No model.
#load "count.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open Count

let long = Regex(@"(through|all|the whole|until|till|by) (the )?(night|dawn|morning|sunrise|daybreak|dusk|nightfall|evening|noon)|\bhours\b", RegexOptions.IgnoreCase)
let lines =
    [ for run, key, world, (page: Page), _ in turns do
          if page.Round.IsNone && long.IsMatch page.Input then
              let minutes = page.Events |> List.sumBy (function TimeAdvanced count -> count | _ -> 0)
              let rest = page.Actions |> List.exists _.Kind.IsTakeRest
              let clock = World.minutes world.Clock % 1440
              page.Input, rest, $"{minutes,5} min from {clock / 60:D2}:{clock % 60:D2} rest {rest} | {page.Input}" ]
printfn "\nHOURS %d" lines.Length
for (input, _), own in lines |> List.groupBy (fun (input, rest, _) -> input, rest) do
    let _, _, line = own.Head
    printfn "x%d %s" own.Length line
