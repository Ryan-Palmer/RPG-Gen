/// #399: how many foes are left for a new blind set, each once and none from the first two sets (no model; prints counts only).
///   dotnet fsi spikes/foe-aims-399/fresh.fsx
#load "items.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let used =
    Items.load "tune" @ Items.load "foes"
    |> List.collect (fun item -> let _, foes, _ = Items.start item in foes |> List.map _.Name)
    |> Set.ofList

let found =
    [ for folder in Directory.GetDirectories runs do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "unreadable") with
              | Error _ -> ()
              | Ok stories ->
                  for scenario, seed, pages in stories do
                      if not pages.IsEmpty && pages.Head.Number = 0 then
                          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail

                          for (_, world), (next, _) in List.zip pages worlds |> List.pairwise do
                              if next.Round = Some 1 then
                                  let fight = world.Combat |> Option.orElse (next.Events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))

                                  for one in fight |> Option.map _.Order |> Option.defaultValue [] do
                                      match world.Characters.TryFind one.Id with
                                      | Some foe when one.Side = FoeSide && not (used.Contains foe.Name) ->
                                          run, scenario, foe.Name, foe.Concept, Option.defaultValue "none" foe.StatBlock
                                      | _ -> () ]

for from in [ "20261201"; "20261224" ] do
    let own = found |> List.filter (fun (run, _, _, _, _) -> String.CompareOrdinal(run, from) >= 0)
    let foes = own |> List.distinctBy (fun (_, _, name, _, _) -> name)
    printfn "runs from %s: %d foes of different names, in %d scenarios" from foes.Length (foes |> List.distinctBy (fun (_, scenario, _, _, _) -> scenario) |> List.length)
    printfn "  %A" (foes |> List.countBy (fun (_, _, _, _, block) -> block) |> List.sortByDescending snd)
