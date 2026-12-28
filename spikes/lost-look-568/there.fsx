// #568: how often is somebody there who could react to a lost look? The saved world before each page of sets.tsv. No model.
//   dotnet fsi spikes/lost-look-568/there.fsx <runs folder>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let rows = File.ReadAllLines "spikes/lost-look-568/sets.tsv" |> Array.map (_.Split('\t')) |> List.ofArray
let others (row: string array) =
    let story =
        StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], row[2]))
        |> Result.defaultWith failwith
        |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[3])
    let turn = Saved.turns (row[2], story) |> List.find (fun turn -> turn.Page.Number = int row[4])
    let world = turn.Before
    world.Characters.Values
    |> Seq.filter (fun character ->
        character.Location = world.PartyLocation && character.Hp.Current > 0 && not (List.contains character.Id world.Party))
    |> List.ofSeq

let counted = rows |> List.map (fun row -> row[0], row[1], others row)
for (set, kind), pages in counted |> List.groupBy (fun (set, kind, _) -> set, kind) do
    printfn $"{set} {kind}: {pages |> List.filter (fun (_, _, people) -> not people.IsEmpty) |> List.length} of {pages.Length} have somebody there"
printfn $"all: {counted |> List.filter (fun (_, _, people) -> not people.IsEmpty) |> List.length} of {counted.Length}"
