// What the joined target rule (docs/design/targets-together.md) moves on the saved turns, in fights too, and how often its states
// come up. No model.
//   dotnet fsi spikes/targets-together/count.fsx <out.txt> [<stories folder>]
#load "../nobody-here/read.fsx"

open System.IO
open RPGGen.Core

let nameOf (world: World) id =
    world.Characters.TryFind id
    |> Option.map (fun one ->
        let tied = if World.isBound world one then ", tied" else ""
        $"{one.Name} ({one.Attitude}, {one.Life}{tied})")
    |> Option.defaultValue (Id.character id)

let aims kind =
    match kind with
    | Attack(target, _) -> [ target ]
    | Contest(_, opponent, _) -> [ opponent ]
    | Cast(_, targets) -> targets
    | _ -> []

let rows =
    Read.turns (fsi.CommandLineArgs |> Array.tryItem 2)
    |> Seq.map (fun turn ->
        let page, world = turn.Page, turn.Before
        let line = page.Input.Replace("\n", " ")
        let inFight = world.Combat.IsSome
        let nextDoor = if inFight then [] else Combat.madeNextDoor turn.Earlier world |> List.map _.Id
        let given = if inFight then page.Defaulted |> Option.defaultValue [] else []

        let answer =
            page.Interpreted
            |> Option.map _.Answer
            |> Option.defaultValue page.Actions
            |> List.filter (fun action ->
                List.contains action.Actor world.Party && not (List.contains action.Actor given))

        let struck = Combat.atCalmed 7UL page.Number turn.Earlier world answer

        [ if inFight then "in a fight", ""
          if World.present world |> List.exists (World.isBound world) then "somebody tied is here", ""
          if not world.Bands.IsEmpty then "a band", ""

          for was, now in List.zip answer (RightTarget.settle world nextDoor page.Input answer) do
              if was.Kind <> now.Kind then
                  let names kind = aims kind |> List.map (nameOf world) |> String.concat " + "

                  "MOVED",
                  $"{names was.Kind} -> {names now.Kind} | {line} | {was.Intent} | {turn.Run} {turn.Story} p{page.Number}"

          for was, now in List.zip answer struck do
              if was <> now && was.Kind.IsCast then
                  "CALMED CAST", $"{line} | {now.Intent} | {turn.Run} {turn.Story} p{page.Number}" ])
    |> Seq.toList

let hits = List.concat rows
printfn $"{rows.Length} turns"
hits |> List.countBy fst |> List.iter (fun (kind, count) -> printfn $"{kind}: {count}")
File.WriteAllLines(fsi.CommandLineArgs[1], hits |> List.filter (snd >> (<>) "") |> List.map (fun (kind, line) -> $"{kind} {line}"))
