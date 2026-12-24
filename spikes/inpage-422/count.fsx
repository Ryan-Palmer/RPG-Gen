// #422: turn pages on which a member who could not act was given an act (`Mechanics.shownActs` hides one), and the
// questions asked while those pages were written, from the page's own timings. No model.
//   dotnet fsi spikes/inpage-422/count.fsx <runs folder> <out file for reading, not committed>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let turnPages =
    [ for story in Saved.stories runs do
          yield! Saved.turns story |> List.filter _.Page.Round.IsNone ]

let hidden (turn: Saved.Turn) = (Mechanics.shownActs turn.Before turn.Page).Length < turn.Page.Actions.Length
let given = turnPages |> List.filter hidden

let timing (key: string) (turn: Saved.Turn) = turn.Page.Timings |> Map.tryFind key |> Option.defaultValue 0.0

/// Question, its seconds (above 0 when it was asked; the counts came later than the questions; a move's hold its new-place call),
/// and the count above 0 when its answer changed the page.
let questions =
    [ "quest", "questcheck", "questheld"
      "slip", "slipcheck", "slipdropped"
      "gear", "gearcheck", "geardropped"
      "sale", "salecheck", "saleturned"
      "move", "movecheck", "movemade"
      "companion", "companioncheck", "companionstayed" ]

let distinct (turns: Saved.Turn list) = turns |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat) |> List.length

for name, pages in [ "all runs", id; "since #385 (23 Dec)", List.filter (fun (turn: Saved.Turn) -> turn.Run >= "20261223") ] do
    let given = pages given
    printfn $"\n{name}: turn pages {(pages turnPages).Length}; a hidden act {given.Length} ({distinct given} different)"
    for question, asked, changed in questions do
        let wereAsked = given |> List.filter (timing asked >> (<) 0.0)
        let changes = wereAsked |> List.filter (timing changed >> (<) 0.0)
        printfn $"  {question}: asked on {wereAsked.Length} ({distinct wereAsked} different), changed the page on {changes.Length} ({distinct changes})"
    let any = given |> List.filter (fun turn -> questions |> List.exists (fun (_, asked, _) -> timing asked turn > 0.0))
    printfn $"  any of them: {any.Length} ({distinct any} different)"

let toRead =
    given
    |> List.filter (fun turn -> questions |> List.exists (fun (_, asked, _) -> timing asked turn > 0.0))
    |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat)

File.WriteAllLines(
    out,
    [ for index, turn in List.indexed toRead do
          let page = turn.Page
          let asked = questions |> List.choose (fun (name, asked, changed) -> if timing asked turn > 0.0 then Some(if timing changed turn > 0.0 then name + "*" else name) else None) |> String.concat ", "
          yield $"\n#{index} {turn.Run} {turn.Story} p{page.Number} ASKED {asked}"
          yield $" SAID {page.Input}"
          yield $" SHOWN {Commands.pageSaid turn.Before page}"
          yield $" BEAT {page.Beat}"
          yield $" OPS %A{page.Requested |> List.map (fun op -> (string op).Replace('\n', ' '))}" ]
)
