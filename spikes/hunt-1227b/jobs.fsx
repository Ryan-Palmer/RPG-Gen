// The jobs of a story after each page: told, taken, ended; and the people who gave them. No model.
//   dotnet fsi spikes/hunt-1227b/jobs.fsx <run> <scenario/seed>
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let run, name = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let stories = match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with Ok found -> found | Error error -> failwith error
let turns = stories |> List.filter (fun story -> $"{story.Scenario}/{story.Seed}" = name) |> List.collect (fun story -> Saved.turns (run, story))
let world = (List.last turns).After
for hook in world.Hooks do printfn "%A" hook
for person in world.Characters.Values do printfn $"{person.Name} {person.Pronouns} at {Id.location person.Location} | {person.Visual} | {person.Concept}"
for quest in world.Quests.Values do printfn "%A" quest
for item in world.Items.Values do printfn $"{item.Name}: %A{item.Holder}"
