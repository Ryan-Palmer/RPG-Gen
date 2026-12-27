// Where a saved story stands after a page: the act, its events, the people here, what waits. No model.
//   dotnet fsi spikes/hunt-1227b/state.fsx <run> <scenario/seed> <page>
#load "../story-bugs/saved.fsx"
open RPGGen.Core

let args = fsi.CommandLineArgs
let run, name, number = args[1], args[2], int args[3]
let stories = match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with Ok found -> found | Error error -> failwith error
let story = stories |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)
let pages = story.Pages |> List.filter (fun page -> page.Number <= number)
let world = Evolve.ofPages pages
let hidden = PlayersView.unrevealed pages "" world
printfn $"clock {World.minutes world.Clock / 1440} d {World.minutes world.Clock % 1440 / 60} h; at {Id.location world.PartyLocation}; danger %A{world.Notebook.Danger}; pending %A{world.Notebook.Pending}"
for person in world.Characters.Values do
    let party = List.contains person.Id world.Party
    if party || person.Location = world.PartyLocation then
        let things = world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy person.Id) |> Seq.map _.Name |> String.concat ", "
        printfn $"{person.Name} [{Id.character person.Id}] party={party} {person.Attitude} {person.Life} hp {person.Hp.Current}/{person.Hp.Max} block {person.StatBlock} hidden={hidden.Contains(EntityRef.Character person.Id)}: {things}"
for place in world.Locations.Values do
    printfn $"place {place.Name} [{Id.location place.Id}] hidden={hidden.Contains(EntityRef.Location place.Id)} ways %A{place.Exits |> List.map (fun way -> Id.location way.To)}"
for quest in world.Quests.Values do printfn $"quest {quest.Title} {quest.Status}"
match world.Arc with
| None -> ()
| Some arc ->
    for act in arc.Acts do printfn $"act {act.Number} began {act.Began} ended {act.Ended} detailed {act.Detailed}: {act.Question} | front {act.Front.Name}"
    for beat in arc.Beats do printfn $"beat %A{beat}"
    for own in arc.Cast do printfn $"cast {own.Key} {own.Name} {own.Kind} -> %A{StoryArc.entityOf own}"
