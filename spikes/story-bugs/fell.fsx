// #389: what follows a fight in which the whole party fell, in saved runs. No model.
//   dotnet fsi spikes/story-bugs/fell.fsx <runs folder>
#load "saved.fsx"

open RPGGen.Core

let canAct (world: World) =
    world.Party |> List.choose world.Characters.TryFind |> List.exists Sheet.canAct

let falls =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          let turns = Saved.turns story
          for index, turn in List.indexed turns do
              if turn.Page.Events |> List.contains (FightEnded FightEnd.PartyFell) then
                  turn, List.skip (index + 1) turns ]

let dead, down = falls |> List.partition (fun (turn, _) -> World.partyDead turn.After)
printfn $"falls {falls.Length} in {falls |> List.distinctBy (fun (turn, _) -> turn.Run, turn.Story) |> List.length} stories; everybody dead {dead.Length}"

let still =
    down
    |> List.filter (fun (_, later) -> not later.IsEmpty)
    |> List.map (fun (turn, later) ->
        let pages = later |> List.takeWhile (fun next -> not (canAct next.After)) |> List.length
        turn, pages, pages = later.Length)

printfn $"some alive with a page after: {still.Length}; pages until somebody can act (0 = the next page):"
for pages, group in still |> List.countBy (fun (_, pages, never) -> min pages 5, never) |> List.sort do printfn $"  {pages}: {group}"

/// Alive, here and no foe of the fight: could tend the party.
let foesOf (turn: Saved.Turn) =
    turn.Before.Combat |> Option.map _.Order |> Option.defaultValue [] |> List.filter (fun c -> c.Side = FoeSide) |> List.map _.Id

let kinds =
    [ for turn, _ in down do
          let foes = foesOf turn |> List.choose turn.After.Characters.TryFind |> List.filter (fun foe -> foe.Life = Alive && foe.Location = turn.After.PartyLocation)
          let friends =
              World.present turn.After
              |> List.filter (fun p -> p.Life = Alive && not (List.contains p.Id turn.After.Party) && p.Attitude <> Hostile)
          let temper = foes |> List.map (fun foe -> $"%A{Srd.temperament foe.StatBlock}") |> List.distinct |> List.sort |> String.concat "+"
          temper, not friends.IsEmpty ]

for kind, count in kinds |> List.countBy id |> List.sortByDescending snd do printfn $"  {kind}: {count}"
