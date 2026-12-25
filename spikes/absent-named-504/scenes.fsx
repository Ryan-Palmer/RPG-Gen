// #504: scenes for the check of the question asked when the player speaks to somebody absent and names somebody here. Saved turn
// pages with a named person here and a named person the players know who is elsewhere; one for each pair of people, spread over
// the scenarios. No model.
//   dotnet fsi spikes/absent-named-504/scenes.fsx <first run> <count> > scenes.md
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core

let first, count = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]

/// A name of their own ("Elowen"), not a kind of person ("Patrol Guard").
let isOwn (person: Character) =
    Names.isNamedPerson person.Name
    && not (person.Name.Split([| ' '; '-' |]) |> Array.last |> PlayersView.isRole)
    && not (person.Name.StartsWith "The ")

let scenes =
    [ for run, story in Saved.stories "I:/Repos/RPGGen/evals/runs" do
          if String.CompareOrdinal(run, first) >= 0 then
              for turn in Saved.turns (run, story) do
                  if turn.Page.Round.IsNone && turn.Before.Combat.IsNone then
                      let world = PlayersView.world turn.Earlier turn.Before
                      let company = Asked.company world

                      let away =
                          world.Characters.Values
                          |> Seq.filter (fun person ->
                              person.Kind = NonPlayer
                              && isOwn person
                              && company |> List.forall (fun other -> other.Name <> person.Name)
                              && not (person.Tags.Contains "hidden")
                              && person.Location <> world.PartyLocation)
                          |> Seq.toList

                      match company |> List.filter isOwn, away with
                      | here :: _, absent :: _ -> run, story.Scenario, turn, here, absent, company
                      | _ -> () ]

let chosen =
    scenes
    |> List.distinctBy (fun (_, _, _, here, absent, _) -> here.Name, absent.Name)
    |> List.groupBy (fun (_, scenario, _, _, _, _) -> scenario)
    |> List.collect (fun (_, same) -> List.indexed same)
    |> List.sortBy fst
    |> List.map snd
    |> List.truncate count

eprintfn "%d pages, %d chosen" scenes.Length chosen.Length

for number, (run, scenario, turn, here, absent, company) in List.indexed chosen do
    let names (people: Character list) = people |> List.map _.Name |> String.concat ", "
    let party = turn.Before.Party |> List.choose turn.Before.Characters.TryFind
    printfn $"## Scene {number + 1}\n\n<!-- {run} | {turn.Story} | {turn.Page.Number} -->\n"
    printfn $"Player's characters: {names party}. Here: {names company}. HERE = {here.Name}. ABSENT = {absent.Name} (elsewhere).\n"
    printfn $"Last page: {(List.last turn.Earlier).Narration.Trim()}\n"
