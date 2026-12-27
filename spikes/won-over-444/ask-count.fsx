// #444: on how many saved pages would the new question be asked, and how often do players press the same person again? No model.
//   dotnet fsi spikes/won-over-444/ask-count.fsx <runs folder> <first day>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core
open RPGGen.Engine

let runs, since = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let all = [ for run, story in Saved.stories runs do if String.CompareOrdinal(run, since) >= 0 then yield! Saved.turns (run, story) ] |> List.distinctBy _.Page.Narration
let turns = all |> List.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (Commands.isCommand turn.Page.Input))

let peopleOf (turn: Saved.Turn) =
    let players = PlayersView.world turn.Earlier turn.Before
    let company = Asked.company players
    company, Addressed.onPage players company None None turn.Page.Input, Truths.pressed turn.Before company turn.Page.Actions

let read = turns |> List.map (fun turn -> turn, peopleOf turn)
let count test = read |> List.filter test |> List.length
printfn $"{all.Length} pages, {turns.Length} typed outside fights"
printfn $"""somebody here who can talk: {count (fun (_, (company, _, _)) -> not company.IsEmpty)}; already rolled against for an answer: {count (fun (_, (_, _, pressed)) -> not pressed.IsEmpty)}"""

let candidates =
    read
    |> List.filter (fun (_, (_, _, pressed)) -> pressed.IsEmpty)
    |> List.map (fun (turn, (company, addressed, _)) ->
        let kind, people =
            match addressed with
            | Addressed.Only people -> "only", people
            | Addressed.Perhaps people -> "perhaps", people
            | Addressed.AnyoneHere -> (if turn.Page.Input.IndexOfAny [| '"'; '“'; '?' |] >= 0 then "anyone, with speech or a question mark" else "anyone, none"), company
        turn, kind, people)
    |> List.filter (fun (_, _, people) -> not people.IsEmpty)

for kind, rows in candidates |> List.groupBy (fun (_, kind, _) -> kind) do
    printfn $"no such roll, {kind}: {rows.Length} pages; people 1: {rows |> List.filter (fun (_, _, people) -> people.Length = 1) |> List.length}, 2: {rows |> List.filter (fun (_, _, people) -> people.Length = 2) |> List.length}, more: {rows |> List.filter (fun (_, _, people) -> people.Length > 2) |> List.length}"

// The same person pressed on two pages running, and what the first roll came to.
let again =
    [ for turn in turns do
          match List.tryLast turn.Earlier with
          | Some last when last.Number > 0 ->
              let company = World.present turn.Before |> List.filter (fun person -> person.Kind = NonPlayer)
              let first = Truths.pressed turn.Before company last.Actions
              let now = Truths.pressed turn.Before first turn.Page.Actions
              if not now.IsEmpty then not (Truths.wonOver turn.Before [] now last.Actions last.Rolls).IsEmpty
          | _ -> () ]

printfn $"pressed on two pages running: {again.Length}; after a won roll {again |> List.filter id |> List.length}, after a lost one {again |> List.filter not |> List.length}"
