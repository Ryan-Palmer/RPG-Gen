// #544: every saved act outside a fight that is aimed at somebody elsewhere, when the line names the place where they stand. No model.
#load "../refs.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval
// every refused/absent-aimed act: is the target at a place that the line names?
let plain (n: string) = Regex.Replace(n, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)
let mutable refused = 0
for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
  if File.Exists $"{dir}/pages.jsonl" then
    for story in (try StoryJudge.readStories dir |> Result.defaultValue [] with _ -> []) do
      let mutable world = Evolve.empty
      for page in story.Pages do
        let before = world
        world <- (try Evolve.pageEvents page |> Evolve.fold world with _ -> world)
        if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone then
          for action in page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions do
            let target = match action.Kind with Attack(t, _) | Contest(_, t, _) -> [ t ] | Cast(_, ts) -> ts | UseFeature(_, t) -> Option.toList t | _ -> []
            for who in target do
              match before.Characters.TryFind who with
              | Some person when person.Location <> before.PartyLocation && not (List.contains who before.Party) ->
                  refused <- refused + 1
                  let place = before.Locations.TryFind person.Location |> Option.map _.Name |> Option.defaultValue "?"
                  let named = Regex.IsMatch(page.Input, Regex.Escape(plain place), RegexOptions.IgnoreCase)
                  if named then
                    printfn $"named {named} | {Path.GetFileName dir}/{story.Scenario}/{story.Seed} p{page.Number} | {person.Name} {person.Life} at {place}, party at {before.Locations[before.PartyLocation].Name} -> {world.Locations[world.PartyLocation].Name} | {page.Input}"
              | _ -> ()
printfn $"{refused} acts at somebody elsewhere"
