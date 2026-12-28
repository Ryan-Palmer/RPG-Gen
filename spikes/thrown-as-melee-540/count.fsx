/// #540: how the throws on saved round pages were played: how far the foe was as the hero's turn began, whether a foe stood
/// Close, and what came of it. No model. dotnet fsi spikes/thrown-as-melee-540/count.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

/// `Throws.thrown` reads one weapon; here a stack counts too.
let thrown (world: World) (actor: Character) order =
    let single =
        { world with
            Items = world.Items |> Map.map (fun _ item -> { item with Quantity = 1 }) }

    Throws.thrown single actor order |> Option.map (fun item -> world.Items[item.Id])

let rows =
    [ for folder in Directory.GetDirectories runs do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Images.readSet file with _ -> Error "") with
              | Error _ -> ()
              | Ok stories ->
                  for scenario, _, pages in stories do
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for world, page in List.zip (List.truncate pages.Length worlds) pages do
                          for order in page.Actions do
                              match world.Characters.TryFind order.Actor with
                              | Some actor when List.contains actor.Id world.Party ->
                                  match thrown world actor order with
                                  | None -> ()
                                  | Some item ->
                                      // A throw that opened the fight: where the page put the foe.
                                      let opened = page.Events |> List.tryPick (function FightBegan combat -> Some combat | _ -> None)
                                      let zones = world.Combat |> Option.orElse opened |> Option.map (fun combat -> combat.Order |> List.choose (fun other -> other.Zone |> Option.map (fun zone -> other.Id, zone))) |> Option.defaultValue []

                                      let result =
                                          page.Rolls
                                          |> List.tryPick (function
                                              | Attacked(who, target, name, _, _, hit, _, _) when who = actor.Id -> Some $"attacked with {name}"
                                              | Closed(who, _, _) when who = actor.Id -> Some "closed in"
                                              | Refused(who, _) when who = actor.Id -> Some "refused"
                                              | Skipped(who, _) when who = actor.Id -> Some "skipped"
                                              | Unrolled who when who = actor.Id -> Some "no roll"
                                              | Checked(who, _, _, _, _) when who = actor.Id -> Some "a check"
                                              | Contested(who, _, _, _, _) when who = actor.Id -> Some "a contest"
                                              | _ -> None)
                                          |> Option.defaultValue "nothing"

                                      let kind, zone =
                                          match order.Kind with
                                          | Attack(target, weapon) ->
                                              let zone = zones |> List.tryFind (fst >> (=) target) |> Option.map (snd >> string) |> Option.defaultValue "no zone"
                                              (match weapon with
                                               | None -> "attack, no weapon"
                                               | Some id when id = item.Id -> "attack with it"
                                               | Some _ -> "attack with another"), zone
                                          | Cast(_, target :: _) -> "cast", zones |> List.tryFind (fst >> (=) target) |> Option.map (snd >> string) |> Option.defaultValue "no zone"
                                          | other -> (string other).Split(' ', '(', '\n')[0], "-"

                                      let hasProperty =
                                          match item.Kind with
                                          | Weapon key -> Srd.tryWeapon key |> Option.exists (fun data -> data.Properties |> List.contains "thrown")
                                          | _ -> false

                                      // The foe came to the party's reach on this page before or with the blow.
                                      let movedIn = page.Events |> List.exists _.IsZoneChanged
                                      {| Text = page.Narration; Run = Path.GetFileName folder; Scenario = scenario; Page = page.Number; Intent = order.Intent; IsRound = page.Round.IsSome; InFight = world.Combat.IsSome
                                         Item = item.Name; Quantity = item.Quantity; Made = hasProperty; Kind = kind; Zone = zone; Result = result
                                         AnyClose = zones |> List.exists (snd >> (=) Close); MovedIn = movedIn |}
                              | _ -> () ]
    |> List.distinctBy (fun row -> row.Text, row.Intent)

let table title key =
    printfn "\n%s" title
    for name, own in rows |> List.groupBy key |> List.sortByDescending (snd >> List.length) do
        printfn "%4d (%d orders) %s" own.Length (own |> List.distinctBy _.Intent).Length name

printfn "%d throws of a weapon" rows.Length
table "round page?" (fun row -> $"round {row.IsRound}, fight on before {row.InFight}")
table "plan" (fun row -> $"fight on {row.InFight}: {row.Kind}, foe {row.Zone}")
table "result" (fun row -> $"foe {row.Zone} at the start: {row.Result}")
table "made to be thrown" (fun row -> $"{row.Item} x{row.Quantity}, made for it {row.Made}")
table "a foe close, zones moved" (fun row -> $"target {row.Zone}, any foe close {row.AnyClose}, somebody moved {row.MovedIn}")
printfn "\nplayed otherwise:"
for row in rows do
    if row.Kind <> "attack with it" then printfn "  %s %s p%d %s | %s | %s | %s" row.Run row.Scenario row.Page row.Item row.Intent row.Kind row.Result

table "the fight already on" (fun row -> if row.InFight then $"{row.Scenario} page {row.Page}: {row.Intent}" else "(opens it, or none)")
