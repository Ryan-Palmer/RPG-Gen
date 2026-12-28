// #568 (from #500): what the readers are told of each gate page: the place, what was found, and the DM's clues on offer. No model.
// Usage: dotnet fsi spikes/lost-look-568/context.fsx <runs folder> <out.jsonl>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for line in File.ReadAllLines "spikes/lost-look-568/sets.tsv" do
    match line.Split '\t' with
    | [| "gate" | "tune"; kind; run; name; number |] ->
        let story =
            StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], run))
            |> Result.defaultWith failwith
            |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)
        let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = int number)
        let world = turn.Before
        let place = world.Locations[world.PartyLocation]
        let things = World.itemsAt place.Id world |> List.map _.Name
        let people = World.present world |> List.filter (fun person -> not (List.contains person.Id world.Party)) |> List.map _.Name
        {| Case = String.Join("|", run, name, number)
           Kind = kind
           Party = world.Party |> List.map (fun id -> world.Characters[id].Name)
           Place = $"{place.Name}: {place.Description}"
           Here = people @ things
           Ways = place.Exits |> List.map _.Label
           Found = turn.Earlier |> List.filter (fun page -> page.Summary <> "" && Denials.partyWon world page.Rolls) |> List.map _.Summary
           Clues = Notebook.cluesOnOffer world turn.Earlier.Length |> List.map (fun (_, clue) -> clue.Text) |}
        |> fun told -> File.AppendAllText(fsi.CommandLineArgs[2], Json.serialize told + "\n")
    | _ -> ()
