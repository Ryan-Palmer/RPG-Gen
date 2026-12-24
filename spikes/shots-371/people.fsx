/// #371, no model: whom the shot call may put in the line, on the 80 tuning pages, and who is down.
///   dotnet fsi spikes/shots-371/people.fsx     (after dotnet build RPGGen.slnx)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let stories =
    ShotSet.tuningRuns
    |> List.collect (fun run ->
        match Images.readSet (Path.Combine(@"I:\Repos\RPGGen\evals\runs", run, "pages.jsonl")) with
        | Ok stories -> stories
        | Error error -> failwithf "%A" error)

for again in [ false; true ] do
    for case in ShotSet.tuning again stories do
        let world = Illustrate.worldAt case.Pages case.Page.Number
        let seen = PlayersView.worldWith case.Pages case.Page.Events case.Page.Narration world
        let life (character: Character) = if character.Life.IsAlive then "" else $"({character.Life})"
        let show people = people |> List.map (fun (person: Character) -> person.Name + life person) |> String.concat ", "
        let listed = ShotStep.people seen case.Page.Narration
        let down = PlayersView.present seen |> List.filter (fun person -> not person.Life.IsAlive && not (List.exists (fun (other: Character) -> other.Id = person.Id) listed))
        printfn "%s s%d p%d\t%s%s" case.Scenario case.Seed case.Page.Number (show listed) (if down.IsEmpty then "" else $"\tleft out: {show down}")
