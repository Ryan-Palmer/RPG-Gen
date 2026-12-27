/// #554: weapons that left a hero for the ground while no fight ran, in every saved story: the hero's order, how it came
/// out, and where the weapon went after that. dotnet fsi spikes/thrown-off-fight-554/count.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let cut (count: int) (text: string) = text.Replace("\n", " ") |> fun text -> text.Substring(0, min count text.Length)

let stories =
    [ for folder in Directory.GetDirectories runs do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "") with
              | Ok stories -> for scenario, seed, pages in stories -> Path.GetFileName folder, scenario, seed, pages
              | Error _ -> () ]

let rows =
    [ for run, scenario, seed, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed pages do
              let before = worlds[index]

              if index > 0 && before.Combat.IsNone && page.Round.IsNone && not (page.Events |> List.exists _.IsFightBegan) then
                  for event in page.Events do
                      match event with
                      | ItemTransferred(id, InLocation _) ->
                          match before.Items.TryFind id with
                          | Some({ Kind = Weapon _; Holder = HeldBy owner } as item) when List.contains owner before.Party ->
                              let later = List.zip pages (List.tail worlds) |> List.skip (index + 1)
                              let back = later |> List.tryFindIndex (fun (_, world) -> match world.Items[id].Holder with HeldBy who -> List.contains who world.Party | _ -> false)

                              let refused =
                                  later
                                  |> List.sumBy (fun (page, _) ->
                                      page.Rolls |> List.filter (function Refused(who, why) -> who = owner && why.Contains item.Name | _ -> false) |> List.length)

                              let isMarked = Throws.marked before page.Actions page.Events |> List.contains (WeaponThrown id)

                              {| Marked = isMarked; Key = page.Narration; Run = run; Scenario = scenario; Page = page.Number; Item = item.Name; Quantity = item.Quantity
                                 Orders = page.Actions |> List.filter (fun action -> action.Actor = owner) |> List.map (fun action -> $"{action.Intent} [{cut 60 (string action.Kind)}]")
                                 Refused = page.Rolls |> List.tryPick (function Refused(who, why) when who = owner -> Some why | _ -> None)
                                 Input = page.Input; Back = back; After = later.Length; LaterRefused = refused |}
                          | _ -> ()
                      | _ -> () ]
    |> List.distinctBy (fun row -> row.Key, row.Item)

printfn "%d stories; %d weapons left a hero for the ground with no fight, %d come back by the rule" stories.Length rows.Length (rows |> List.filter _.Marked).Length

/// Every order with no fight on whose words throw a weapon of the hero's, whatever came of it.
let throws =
    [ for run, scenario, _, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for before, page in List.zip (List.truncate pages.Length worlds) pages do
              if before.Combat.IsNone && page.Round.IsNone then
                  for action in page.Actions do
                      if List.contains action.Actor before.Party then
                          match Throws.thrown before before.Characters[action.Actor] action with
                          | Some item ->
                              let left = page.Events |> List.exists (function ItemTransferred(id, _) -> id = item.Id | _ -> false)
                              let isBack = Throws.marked before page.Actions page.Events |> List.contains (WeaponThrown item.Id)
                              page.Narration, $"{run} {scenario} p{page.Number}: {action.Intent} | moved {left}, back by the rule {isBack}"
                          | None -> () ]
    |> List.distinctBy fst

printfn "%d orders throw a weapon with no fight on" throws.Length
for _, line in throws do printfn "  %s" line

for row in rows do
    printfn $"\n- {row.Run} {row.Scenario} p{row.Page} {row.Item} x{row.Quantity} | back after {row.Back} of {row.After} pages, later refusals {row.LaterRefused} | back by the rule: {row.Marked}"
    printfn $"  player: {cut 220 row.Input}"
    printfn $"  orders: %A{row.Orders}"
    row.Refused |> Option.iter (printfn "  refused: %s")
