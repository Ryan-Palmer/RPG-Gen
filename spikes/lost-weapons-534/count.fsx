// #534: foes who lose a weapon in a fight, how it went, and what they strike with after. No model; page numbers and labels only.
//   dotnet fsi spikes/lost-weapons-534/count.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let read (folder: string) =
    try
        Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.mapError ignore
    with _ ->
        Error()

let folders =
    Directory.GetDirectories runs |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl"))) |> Array.sort |> Array.toList

let sets = folders |> List.map (fun folder -> Path.GetFileName folder, read folder)

let tries = Regex(@"\b(disarm|wrest|wrench|snatch|grab|seiz|take|knock|kick|rip|pull|yank|strip|steal|pry)\w*\b", RegexOptions.IgnoreCase)
let arms = Regex(@"\b(disarm\w*|weapons?|blades?|swords?|scimitars?|spears?|maces?|bows?|crossbows?|daggers?|axes?|greataxe|clubs?|knife|knives|pistols?|rapiers?|longswords?|shortswords?|shortbow|longbow|sickle|cudgel|hammer|staff)\b", RegexOptions.IgnoreCase)

type Loss =
    { Run: string; Story: string; Page: int; Foe: string; Block: string; Item: string; Key: string; Toward: string; Alive: bool; FightOn: bool
      Won: bool; Tried: bool; Hindered: bool; Swings: string list; Narration: string; HasOther: bool; FirstLine: bool }

let foesOf (world: World) =
    world.Combat |> Option.map (fun fight -> fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map _.Id) |> Option.defaultValue []

let losses run (scenario, seed, pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.toArray

    [ for index, page in List.indexed pages do
          let before, after = worlds[index], worlds[index + 1]
          let foes = foesOf before @ foesOf after |> List.distinct

          for event in page.Events do
              match event with
              | ItemTransferred(id, toward) ->
                  match before.Items.TryFind id with
                  | Some { Holder = HeldBy owner; Kind = Weapon key; Name = name } when List.contains owner foes && toward <> HeldBy owner ->
                      let foe = after.Characters[owner]

                      let swings =
                          [ for later in List.skip (index + 1) pages do
                                for roll in later.Rolls do
                                    match roll with
                                    | Attacked(attacker, _, weapon, _, _, _, _, _) when attacker = owner -> weapon
                                    | _ -> () ]

                      let own = page.Actions |> List.filter (fun action -> List.contains action.Actor before.Party && tries.IsMatch action.Intent && arms.IsMatch action.Intent)

                      let won =
                          page.Rolls
                          |> List.exists (function
                              | Checked(who, _, _, _, true)
                              | Contested(who, _, _, _, true) -> own |> List.exists (fun action -> action.Actor = who)
                              | _ -> false)

                      { Run = run; Story = $"{scenario} s{seed}"; Page = page.Number; Foe = foe.Name; Block = defaultArg foe.StatBlock "-"; Item = name; Key = key
                        Toward = (match toward with HeldBy who when List.contains who before.Party -> "hero" | HeldBy _ -> "another" | _ -> "ground")
                        Alive = Sheet.canAct foe && foe.Attitude = Hostile; FightOn = after.Combat.IsSome; Won = won; Tried = not own.IsEmpty
                        Hindered = page.Events |> List.exists (function EdgeWon edge -> edge.On = owner && edge.Kind = EdgeKind.Hindered | _ -> false)
                        Swings = swings; Narration = page.Narration
                        HasOther = World.itemsHeldBy owner after |> List.exists (fun item -> item.Kind.IsWeapon)
                        FirstLine = foe.Attacks |> List.tryHead |> Option.exists (fun line -> line.Name = name) }
                  | _ -> ()
              | _ -> () ]

let all =
    [ for run, set in sets do
          match set with
          | Ok stories -> for story in stories do yield! losses run story
          | Error() -> () ]
    |> List.distinctBy (fun loss -> loss.Item, loss.Foe, loss.Narration)

let roundPages, disarms =
    [ for run, set in sets do
          match set with
          | Ok stories ->
              for scenario, seed, pages in stories do
                  for page in pages do
                      if page.Round.IsSome then
                          page.Narration,
                          [ for action in page.Actions do
                                if Regex.IsMatch(action.Intent, @"\bdisarm|\b(wrest|wrench|snatch|grab|seiz|tak|knock|kick|rip|yank|pry)\w* .{0,40}\b(weapon|blade|sword|scimitar|spear|mace|bow|dagger|axe|club|pistol|rapier)", RegexOptions.IgnoreCase) then
                                    match action.Kind with
                                    | Check _
                                    | Contest _ ->
                                        let won = page.Rolls |> List.exists (function Checked(who, _, _, _, true) | Contested(who, _, _, _, true) -> who = action.Actor | _ -> false)
                                        run, scenario, page.Number, action.Intent, won,
                                        (page.Events |> List.exists (function ItemTransferred _ -> true | _ -> false)),
                                        (page.Events |> List.tryPick (function EdgeWon edge when edge.By = action.Actor -> Some(string edge.Kind) | _ -> None))
                                    | _ -> () ]
          | Error() -> () ]
    |> List.distinctBy fst
    |> fun rows -> rows.Length, rows |> List.collect snd

printfn "%d runs read, %d not; %d different round pages" (sets |> List.filter (snd >> Result.isOk) |> List.length) (sets |> List.filter (snd >> Result.isError) |> List.length) roundPages
printfn "%d weapons left a foe who was in a fight" all.Length
let up = all |> List.filter (fun loss -> loss.Alive && loss.FightOn)
printfn "%d of them from a foe who fights on: %A by %A" up.Length (up |> List.countBy _.Toward) (up |> List.countBy (fun loss -> if loss.Won then "won try" elif loss.Tried then "lost try" else "no try"))

for loss in up do
    let still = loss.Swings |> List.filter ((=) loss.Item) |> List.length
    printfn "  %s %s p%d %s (%s) loses %s to %s; %s%s; first line %b, other weapon %b; swings after %d, with it %d: %s" loss.Run loss.Story loss.Page loss.Foe loss.Block loss.Item loss.Toward (if loss.Won then "won" elif loss.Tried then "lost" else "no try") (if loss.Hindered then ", hindered" else "") loss.FirstLine loss.HasOther loss.Swings.Length still (loss.Swings |> List.countBy id |> List.map (fun (name, count) -> $"{name} {count}") |> String.concat ", ")

printfn "\n%d tries to take or strike away a weapon with a roll in a fight" disarms.Length
for won, some in disarms |> List.groupBy (fun (_, _, _, _, won, _, _) -> won) do
    printfn " won %b: %d, a thing moved on %d; edges %A" won some.Length (some |> List.filter (fun (_, _, _, _, _, moved, _) -> moved) |> List.length) (some |> List.countBy (fun (_, _, _, _, _, _, edge) -> edge))
for run, scenario, number, intent, won, moved, edge in disarms do
    printfn "  %s %s p%d won %b moved %b %A: %s" run scenario number won moved edge intent
