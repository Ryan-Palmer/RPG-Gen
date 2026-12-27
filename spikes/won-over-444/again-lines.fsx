// #444: the pairs behind again-count: a lost roll to get an answer out of somebody, then the next such roll against them the same day.
//   dotnet fsi spikes/won-over-444/again-lines.fsx <runs folder> <first day> <out.jsonl>     (the out file holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let turns =
    [ for run, story in Saved.stories fsi.CommandLineArgs[1] do
          if String.CompareOrdinal(run, fsi.CommandLineArgs[2]) >= 0 then
              yield! Saved.turns (run, story) ]
    |> List.distinctBy _.Page.Narration

let rows =
    [ for turn in turns do
          if turn.Page.Round.IsNone && turn.Before.Combat.IsNone then
              let company = Asked.company (PlayersView.world turn.Earlier turn.Before)

              for person in Truths.pressed turn.Before company turn.Page.Actions do
                  let presses (page: Page) = page.Round.IsNone && not (Truths.pressed turn.Before [ person ] page.Actions).IsEmpty

                  match turn.Earlier |> List.filter presses |> List.tryLast with
                  | Some page when (Truths.wonOver turn.Before [] [ person ] page.Actions page.Rolls).IsEmpty ->
                      {| Name = person.Name
                         Concept = person.Concept
                         IsArc = (Truths.mayTell turn.Earlier [ person ]).IsEmpty
                         Joining =
                          page.Events
                          |> List.exists (fun event -> (Json.serialize event).Contains "Join" || (Json.serialize event).Contains "Refus")
                         First = page.Input
                         FirstReasons = page.Actions |> List.map (fun action -> Json.serialize action.Kind)
                         Before = turn.Earlier |> List.last |> _.Narration
                         Second = turn.Page.Input |}
                  | _ -> () ]

let distinct = rows |> List.distinctBy (fun row -> row.Name, row.First, row.Second)
File.WriteAllLines(fsi.CommandLineArgs[3], distinct |> List.map Json.serialize)
printfn $"{rows.Length} pairs, {distinct.Length} different; arc people {rows |> List.filter _.IsArc |> List.length}, {distinct |> List.filter _.IsArc |> List.length} different; the first an ask to join {rows |> List.filter _.Joining |> List.length}"
