/// #535: scores a run of `rounds-throws` by its log (no model), and writes the readers' sheet.
///   dotnet fsi spikes/thrown-535/score.fsx <run folder's name> <sheet to write>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let run, sheet = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let stories = Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) |> Result.defaultWith failwith

let scripted =
    [ "rounds-throws"; "rounds-throws-2" ]
    |> List.collect (fun set -> Runner.loadScenarios (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/scenarios", set)))
    |> List.collect (fun scenario -> match scenario.Player with Runner.Scripted lines -> lines | Runner.Bot _ -> [])
    |> List.choose (function Runner.Say words -> Some words | Runner.Press _ -> None)
    |> Set.ofList

let ofActor who (rolls: RollResult list) =
    rolls
    |> List.filter (function
        | Attacked(one, _, _, _, _, _, _, _)
        | Closed(one, _, _)
        | Refused(one, _)
        | Skipped(one, _)
        | Unrolled one
        | Checked(one, _, _, _, _)
        | Contested(one, _, _, _, _) -> one = who
        | _ -> false)

let where (world: World) (item: Item) =
    match world.Items[item.Id].Holder with
    | HeldBy who -> $"{world.Characters[who].Name} has it"
    | InLocation _ -> "it lies on the ground"
    | InContainer _ -> "it is in a container"

let lines =
    [ for scenario, _, pages in stories do
          // The story before the test may hold a fight of its own: start at the words of the set.
          let first = pages |> List.tryFindIndex (fun page -> page.Round.IsSome && scripted.Contains page.Input) |> Option.defaultValue pages.Length
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          // The weapon that the first round's words let go of, by our own sentence.
          let start = worlds[first]
          let input = if first < pages.Length then pages[first].Input else ""

          let actor =
              start.Party |> List.tryFind (fun id -> input.StartsWith(start.Characters[id].Name + " "))

          match actor with
          | None -> printfn "%s: NO ROUND PLAYED" scenario
          | Some actor ->
              let said = (input.Split ',')[0]
              let own = start.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy actor && item.Kind.IsWeapon) |> Seq.toList
              // The first words may name none ("grabs a rock"): then the one that is ready.
              let weapon =
                  own
                  |> List.tryFind (Cues.namesThing said)
                  |> Option.orElse (own |> List.tryFind (fun item -> start.Characters[actor].Equipped.Contains item.Id))
                  |> Option.defaultWith (fun () -> own.Head)
              printfn "%s: %s's %s" scenario start.Characters[actor].Name weapon.Name

              for index in first .. pages.Length - 1 do
                  let page, before, after = pages[index], worlds[index], worlds[index + 1]
                  if page.Round.IsSome then
                      let own = page.Actions |> List.filter (fun order -> order.Actor = actor)
                      let rolls = ofActor actor page.Rolls |> List.map (fun roll -> (string roll).Replace("\n", " ") |> fun text -> text.Substring(0, min 110 text.Length))
                      let moves = page.Events |> List.choose (function ItemTransferred(id, holder) when before.Items[id].Kind.IsWeapon -> Some(before.Items[id].Name, holder) | _ -> None)
                      let ended = page.Events |> List.tryPick (function FightEnded ending -> Some ending | _ -> None)
                      printfn "  round %A | %s" page.Round (own |> List.map (fun order -> $"{order.Intent} [{order.Kind}]".Replace("\n", " ")) |> String.concat " / ")
                      printfn "     rolls %A" rolls
                      printfn "     weapons moved %A; asked %A; refused %A" moves (page.Requested |> List.filter (fun op -> op.IsTransferItem || op.IsDestroyItem)) (page.Rejected |> List.map _.Errors)
                      printfn "     before: %s; after: %s%s" (where before weapon) (where after weapon) (ended |> Option.map (fun ending -> $"; the fight ends: {ending}") |> Option.defaultValue "")

                      $"## {scenario}, round {page.Round |> Option.defaultValue 0}"
                      $"The player: {page.Input}"
                      let flew = moves |> List.exists (fun (_, holder) -> holder.IsInLocation)
                      let let' = if flew then " In this round it leaves the hero's hand and falls to the ground." else ""
                      let ends = match ended with Some FightEnd.Won | Some FightEnd.Routed -> " The party wins the fight." | Some _ -> " The fight ends." | None -> ""
                      $"The log on {start.Characters[actor].Name}'s {weapon.Name}: as the round begins, {where before weapon}.{let'}{ends} After it, {where after weapon}."
                      $"\n{page.Narration}\n" ]

File.WriteAllLines(sheet, lines)
