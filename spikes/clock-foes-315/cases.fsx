// #315: the clocks of #286's 17 clock cases as a fresh reader sees them, to say who comes with each.
// The cases are the foe clocks of saved stories that still had heroes standing and story left (#286, 11bf7437).
// Usage: dotnet fsi spikes/clock-foes-315/cases.fsx <folder with clock-*.json> <out.md>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

File.WriteAllLines(fsi.CommandLineArgs[2],
    [ for scenario in Runner.loadScenarios fsi.CommandLineArgs[1] do
          let start = scenario.From.Value
          let pages =
              match Images.readSet (Path.Combine(RunsRoot.find Context.repoRoot start.Run, "pages.jsonl")) with
              | Ok set -> set |> List.pick (fun (n, s, p) -> if n = start.Scenario && s = start.Seed then Some p else None) |> List.filter (fun p -> p.Number <= start.Page)
              | Error e -> failwith e
          let world = Evolve.ofPages pages
          let before = (Evolve.ofPages (List.truncate (pages.Length - 1) pages)).Notebook
          let filled = world.Notebook.Clocks |> List.filter (fun c -> c.Filled >= c.Steps.Length && before.Clocks |> List.exists (fun o -> o.Name = c.Name && o.Filled < o.Steps.Length))
          yield $"## {scenario.Name}: the party is at {world.Locations[world.PartyLocation].Name}"
          for clock in filled do
              yield $"Plan: {clock.Name}"
              yield! clock.Steps |> List.mapi (fun i s -> $"{i + 1}. {s}")
          yield "People and creatures of the story:"
          for one in world.Characters.Values do
              if one.Kind = NonPlayer && one.Life = Alive then
                  let block = one.StatBlock |> Option.defaultValue "-"
                  yield $"- {Id.character one.Id}: {one.Name} ({one.Concept}); {one.Attitude}; {world.Locations[one.Location].Name}; {block}"
          yield "Kinds for a new one: " + String.concat ", " (Dangers.kinds world)
          yield "The last page: " + (List.last pages).Summary
          yield "" ])
