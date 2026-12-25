// #478, no model: every saved attack still refused as "is not hostile": the attack question chose that person and neither the
// player nor the Interpreter gave a name. Writes a sheet for blind readers (no target shown) and a key.
//   bash spikes/harmless-clubs-429/build.sh <build> ../described-478/trust.fsx <runs> <stories> <sheet.md> <key.tsv>
#load "../harmless-clubs-429/people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "trust.fsx")) |> Array.tail

let played =
    [ for folder in Directory.GetDirectories args[0] |> Array.sort do
          let run = Path.GetFileName folder
          // The attack question is in play from the evening of 11 December.
          if run >= "20261212" then
              for story in People.readRun args[0] run do
                  run, $"{story.Scenario}/{story.Seed}", story.Pages
      for folder in Directory.GetDirectories args[1] do
          match (try Store.load (Store.StoriesRoot args[1]) (Path.GetFileName folder) with error -> Error error.Message) with
          | Ok loaded -> "a played story", Path.GetFileName folder, loaded.Pages
          | Error _ -> () ]

let attacks =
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
                          | Some other when other.Kind = NonPlayer && other.Attitude <> Hostile ->
                              let refused =
                                  page.Rolls
                                  |> List.exists (function
                                      | Refused(who, reason) -> who = action.Actor && reason.Contains $"({other.Name} is not hostile)"
                                      | _ -> false)

                              let held = weapon |> Option.map Id.item |> Option.defaultValue AttackChoice.Unarmed
                              let named = AttackChoice.settle before page.Input action (Id.character target) held <> action
                              run, story, index, refused && not named, other, action, page, List.take index whole, before
                          | _ -> ()
                      | _ -> () ]

let still = attacks |> List.filter (fun (_, _, _, still, _, _, _, _, _) -> still)

let different =
    still |> List.distinctBy (fun (_, _, _, _, other, action, page, _, _) -> other.Name, action.Intent, page.Input)

printfn "%d stories; %d party attacks on somebody not hostile, %d still refused, %d different" played.Length attacks.Length still.Length different.Length

let blocks =
    [ for number, (_, _, _, _, _, action, page, earlier, before) in List.indexed different do
          let last = earlier |> List.rev |> List.truncate 2 |> List.rev |> List.map _.Narration |> String.concat "\n\n"

          let people =
              World.present before
              |> List.filter (fun one -> not (one.Tags.Contains "hidden") && one.Life <> Dead)
              |> List.sortBy _.Name
              |> List.map (fun one -> $"- {one.Name}: {one.Visual}")
              |> String.concat "\n"

          $"## {number + 1}\n\nThe pages just before:\n\n{last}\n\nWho is there:\n\n{people}\n\nThe player writes: {page.Input}\n\nThe hero asked about: {before.Characters[action.Actor].Name}\n" ]

File.WriteAllText(args[2], String.concat "\n" blocks)

File.WriteAllLines(
    args[3],
    [ for number, (run, story, index, _, other, action, page, _, _) in List.indexed different do
          let times = still |> List.filter (fun (_, _, _, _, o, a, p, _, _) -> (o.Name, a.Intent, p.Input) = (other.Name, action.Intent, page.Input)) |> List.length
          $"{number + 1}\t{times}\t{run}/{story}/{index}\t{other.Name}\t{other.Attitude}\t{action.Intent}\t{page.Input}" ]
)
