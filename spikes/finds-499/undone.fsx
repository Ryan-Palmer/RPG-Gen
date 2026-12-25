// #499: pages that both readers of #500 marked as taking back a find: what the state held of it before the page. No model.
// Usage: dotnet fsi spikes/finds-499/undone.fsx <runs folder> <case>...
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for case in fsi.CommandLineArgs[2..] do
    let run, name, number = let parts = case.Split '|' in parts[0], parts[1], int parts[2]

    let story =
        StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], run))
        |> Result.defaultWith failwith
        |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)

    let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = number)
    let world = turn.Before
    let place = world.Locations[world.PartyLocation]
    printfn $"\n===== {case}\nIN: {turn.Page.Input}"
    printfn $"PLACE {place.Name} <{String.Join(',', place.Tags)}>"

    printfn
        "THINGS %s"
        (World.itemsAt place.Id world
         |> List.map (fun item -> $"{item.Name} <{String.Join(',', item.Tags)}>")
         |> String.concat "; ")

    printfn
        "HELD %s"
        (world.Items.Values
         |> Seq.filter (fun item ->
             match item.Holder with
             | HeldBy id -> List.contains id world.Party
             | _ -> false)
         |> Seq.map _.Name
         |> String.concat "; ")

    printfn "FACTS %A" (Map.toList world.Facts)
    printfn "LORE %A" world.Lore

    for page in turn.Earlier |> List.rev |> List.truncate 3 |> List.rev do
        printfn $"  p{page.Number}: {page.Beat}"
    // What the Resolver is really shown of it: every stored line must stand in its state text.
    let shown = Slice.resolversState false world turn.Earlier

    let stored =
        [ yield! world.Facts |> Map.toList |> List.map snd
          yield! world.Lore
          yield! World.itemsAt place.Id world |> List.map _.Name ]

    printfn
        $"SHOWN TO THE RESOLVER: {stored |> List.filter shown.Contains |> List.length} of {stored.Length} stored lines and things"

    let seen = PlayersView.seenOn turn.Earlier [] "" world
    let told = Slice.narratorsState false seen turn.Earlier
    printfn $"SHOWN TO THE NARRATOR: {stored |> List.filter told.Contains |> List.length} of {stored.Length}"
