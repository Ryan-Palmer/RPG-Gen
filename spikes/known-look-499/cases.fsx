// #499: a saved page with what was known before it: the dice of its looks, the stored lines, the last page. No model.
// dotnet fsi cases.fsx <run|story|page>...   (needs dotnet build of src/RPGGen.Eval)
#load "../story-bugs/saved.fsx"
open System
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let runs = "I:/Repos/RPGGen/evals/runs"
for case in fsi.CommandLineArgs[1..] do
    let [| run; name; number |] = case.Split '|'
    let story = StoryJudge.readStories $"{runs}/{run}" |> Result.defaultWith failwith |> List.find (fun s -> $"{s.Scenario}/{s.Seed}" = name)
    let turn = Saved.turns (run, story) |> List.find (fun t -> t.Page.Number = int number)
    let world = turn.Before
    let place = world.Locations[world.PartyLocation]
    printfn $"\n######## {case}\nINPUT {turn.Page.Input}\nPLACE {place.Name}: {place.Description} <{String.Join(',', place.Tags)}>"
    for roll in turn.Page.Rolls do printfn "ROLL %A" roll
    for item in World.itemsAt place.Id world do printfn $"THING {item.Name}: {item.Description} <{String.Join(',', item.Tags)}>"
    for item in world.Items.Values do
        match item.Holder with
        | HeldBy id when List.contains id world.Party && item.Description <> "" -> printfn $"HELD {item.Name}: {item.Description}"
        | _ -> ()
    for person in PlayersView.present world do
        if not (List.contains person.Id world.Party) then printfn $"PERSON {person.Name}: {person.Description} <{String.Join(',', person.Tags)}>"
    for KeyValue(key, value) in world.Facts do printfn $"FACT {key}: {value}"
    for text in world.Lore do printfn $"LORE {text}"
    printfn $"LAST PAGE {(List.last turn.Earlier).Narration}"
