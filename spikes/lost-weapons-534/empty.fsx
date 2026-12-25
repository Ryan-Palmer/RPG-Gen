// #534: at each foe's blow in saved fights, does the foe hold the weapon that its stat block's line names? No model; no story's text.
//   dotnet fsi spikes/lost-weapons-534/empty.fsx
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let stories =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.sort
    |> Array.toList
    |> List.collect (fun folder ->
        try
            match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
            | Ok stories -> stories |> List.map (fun (scenario, seed, pages) -> Path.GetFileName folder, $"{scenario} s{seed}", pages)
            | Error _ -> []
        with _ ->
            [])

type State =
    | Natural
    | Holds
    | Lost of string
    | NeverHad

let stateOf (earlier: World list) (world: World) (foe: Character) (weapon: string) =
    let gear = foe.StatBlock |> Option.bind Srd.tryStatBlock |> Option.map _.Gear |> Option.defaultValue []

    match gear |> List.tryFind (fun key -> Srd.tryWeapon key |> Option.exists (fun data -> weapon.EndsWith data.Name)) with
    | None -> Natural
    | Some key ->
        let isOne (item: Item) = item.Kind = Weapon key

        if World.itemsHeldBy foe.Id world |> List.exists (fun item -> isOne item && not (item.Tags.Contains "destroyed")) then
            Holds
        else
            // A handover takes the weapon out of `Equipped`, so the worlds before say whether the foe ever had one.
            let had =
                earlier |> List.tryPick (fun (past: World) -> World.itemsHeldBy foe.Id past |> List.tryFind (fun item -> isOne item && not (item.Tags.Contains "destroyed")))

            match had with
            | Some item -> Lost(sprintf "%s: %A" item.Name world.Items[item.Id].Holder)
            | None -> NeverHad

let blows =
    [ for run, story, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed pages do
              let world = worlds[index]
              for roll in page.Rolls do
                  match roll with
                  | Attacked(attacker, _, weapon, _, _, _, _, _) when not (List.contains attacker world.Party) ->
                      match world.Characters.TryFind attacker with
                      | Some foe when foe.Kind = NonPlayer -> page.Narration, (run, story, page.Number, foe.Name, defaultArg foe.StatBlock "-", weapon, stateOf (List.truncate index worlds) world foe weapon)
                      | _ -> ()
                  | _ -> () ]
    |> List.distinct
    |> List.groupBy fst
    // An arm's or a replay's copy of a page is counted once.
    |> List.collect (fun (_, rows) -> rows |> List.map snd |> List.distinctBy (fun (_, _, _, name, _, weapon, state) -> name, weapon, state))

printfn "%d foes' blows on different pages" blows.Length
for state, count in blows |> List.countBy (fun (_, _, _, _, _, _, state) -> match state with Lost _ -> "lost" | other -> string other) do
    printfn "  %s %d" state count

for run, story, page, name, block, weapon, state in blows do
    match state with
    | Lost how -> printfn "  LOST %s %s p%d %s (%s) %s; %s" run story page name block weapon how
    | _ -> ()

for (block, weapon), rows in blows |> List.filter (fun (_, _, _, _, _, _, state) -> state = NeverHad) |> List.groupBy (fun (_, _, _, _, block, weapon, _) -> block, weapon) do
    printfn "  NEVER %s %s %d: %A" block weapon rows.Length (rows |> List.map (fun (run, story, page, name, _, _, _) -> $"{run} {story} p{page} {name}") |> List.distinct |> List.truncate 6)
