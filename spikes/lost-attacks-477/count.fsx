// #477, no model: saved pages where a party attack outside a fight was refused because its target "is not hostile", by day.
//   bash spikes/harmless-clubs-429/build.sh <build> ../lost-attacks-477/count.fsx <runs>
#load "../harmless-clubs-429/people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs = (fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "count.fsx")) |> Array.tail)[0]

let rows =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder

          for story in People.readRun runs run do
              let whole =
                  story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

              let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

              for index, page in List.indexed whole do
                  let before = worlds[index]

                  if index > 0 && before.Combat.IsNone && not (page.Input.StartsWith "/") then
                      for action in page.Actions do
                          match action.Kind with
                          | Attack(target, _) when List.contains action.Actor before.Party ->
                              match before.Characters.TryFind target with
                              | Some other when other.Kind = NonPlayer && other.Attitude <> Hostile && other.Life = Alive ->
                                  let refused =
                                      page.Rolls
                                      |> List.exists (function
                                          | Refused(who, reason) -> who = action.Actor && reason.Contains $"({other.Name} is not hostile)"
                                          | _ -> false)

                                  let inWords = Cues.namesSomeone other.Name (Id.character target) page.Input
                                  run, run.Substring(0, 8), refused, inWords, other.Name, action.Intent, page.Input
                              | _ -> ()
                          | _ -> () ]
    |> List.distinctBy (fun (_, day, _, _, name, intent, input) -> day, name, intent, input)

for day, group in rows |> List.groupBy (fun (_, day, _, _, _, _, _) -> day) do
    let refused = group |> List.filter (fun (_, _, refused, _, _, _, _) -> refused)
    let named = refused |> List.filter (fun (_, _, _, inWords, _, _, _) -> inWords)
    printfn "%s attacks on people not hostile %d, refused %d, of them named by the player %d" day group.Length refused.Length named.Length

let refused = rows |> List.filter (fun (_, _, refused, _, _, _, _) -> refused)
let namedCount wanted = refused |> List.filter (fun (_, _, _, inWords, _, _, _) -> inWords = wanted) |> List.length
printfn "all %d, refused %d: named by the player %d, not named %d" rows.Length refused.Length (namedCount true) (namedCount false)

for run, _, _, inWords, name, intent, input in refused do
    printfn "%s | %s | %s | %s || %s" (if inWords then "NAMED" else "other") run name intent input
