// #477, no model: every saved attack that `Mechanics.act` refused ("is not hostile") and that `AttackChoice.settle` now lets
// through. An attack refused that way kept its target after the attack question, so the question chose that person (or its
// call failed, or the page is older than the question, 11 December): each is settled again with that answer.
//   bash spikes/harmless-clubs-429/build.sh <build> ../lost-attacks-477/newly.fsx <runs> <stories folder>
#load "../harmless-clubs-429/people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "newly.fsx")) |> Array.tail

let runs =
    [ for folder in Directory.GetDirectories args[0] |> Array.sort do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              Path.GetFileName folder, StoryJudge.readStories folder ]

let played =
    [ for run, read in runs do
          match read with
          | Ok stories ->
              for story in stories do
                  run, $"{story.Scenario}/{story.Seed}", story.Pages
          | Error _ -> ()
      for folder in Directory.GetDirectories args[1] do
          let id = Path.GetFileName folder

          match (try Store.load (Store.StoriesRoot args[1]) id with error -> Error error.Message) with
          | Ok loaded -> "a played story", id, loaded.Pages
          | Error error -> printfn "not read: %s" error ]

let refusedNow =
    [ for run, story, saved in played do
          let whole = saved |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
          let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed whole do
              let before = worlds[index]

              if index > 0 && before.Combat.IsNone && not (page.Input.StartsWith "/") then
                  for action in page.Actions do
                      match action.Kind with
                      | Attack(target, weapon) when List.contains action.Actor before.Party ->
                          match before.Characters.TryFind target with
                          | Some other when
                              page.Rolls
                              |> List.exists (function
                                  | Refused(who, reason) -> who = action.Actor && reason.Contains $"({other.Name} is not hostile)"
                                  | _ -> false)
                              ->
                              let held = weapon |> Option.map Id.item |> Option.defaultValue AttackChoice.Unarmed
                              let settled = AttackChoice.settle before page.Input action (Id.character target) held
                              run, story, index, settled <> action, other, action, page.Input
                          | _ -> ()
                      | _ -> () ]

printfn "%d runs with pages, %d not readable; %d stories, %d pages" runs.Length (runs |> List.filter (snd >> Result.isError) |> List.length) played.Length (played |> List.sumBy (fun (_, _, pages) -> pages.Length))

let different = refusedNow |> List.distinctBy (fun (_, _, _, _, other, action, input) -> other.Name, action.Intent, input)
let through rows = rows |> List.filter (fun (_, _, _, now, _, _, _) -> now)
printfn "refused %d, now let through %d; different ones %d, now let through %d" refusedNow.Length (through refusedNow).Length different.Length (through different).Length

for run, story, index, now, other, action, input in different |> List.sortBy (fun (_, _, _, now, _, _, _) -> not now) do
    printfn "\n%s %s %s p%d | %s (%A)\n  WROTE %s\n  READ %s" (if now then "NOW" else "still refused") run story index other.Name other.Attitude input action.Intent
