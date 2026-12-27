// #533, second look: an act of a hero in a fight whose words name somebody who fought there and stands no more (fallen, fled,
// yielded), while the game aims it at a foe who does. No model. Build first.
//   dotnet fsi spikes/named-foe-533/gone.fsx <runs folder> <out.json>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let names (text: string) (one: Character) = Cues.namesSomeone one.Name (Id.character one.Id) text

let rows =
    [ for turn in Saved.stories fsi.CommandLineArgs[1] |> Seq.collect Saved.turns do
          match turn.Page.Round, turn.Before.Combat with
          | Some _, Some fight ->
              let world = turn.Before
              let standing = Edges.foes world fight
              let order = fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map _.Id
              let gone = (order @ Option.defaultValue [] fight.Fled |> List.distinct |> List.except standing) |> List.choose world.Characters.TryFind
              let up = standing |> List.choose world.Characters.TryFind

              for act in turn.Page.Actions do
                  if List.contains act.Actor world.Party then
                      let aimed =
                          match act.Kind with
                          | Attack(target, _)
                          | Contest(_, target, _)
                          | Cast(_, [ target ])
                          | UseFeature(_, Some target) -> Some target
                          | _ -> None

                      match aimed |> Option.bind (fun id -> up |> List.tryFind (fun foe -> foe.Id = id)) with
                      | Some target ->
                          let meant = gone |> List.filter (fun one -> names act.Intent one && not (names act.Intent target))
                          if not meant.IsEmpty then
                              {| Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Hero = world.Characters[act.Actor].Name
                                 Kind = (match act.Kind with Attack _ -> "attack" | Contest _ -> "contest" | Cast _ -> "cast" | _ -> "feature")
                                 Aimed = target.Name; Standing = up |> List.map _.Name
                                 Gone = meant |> List.map (fun one -> {| Name = one.Name; Life = string one.Life; Attitude = string one.Attitude; Fled = Option.defaultValue [] fight.Fled |> List.contains one.Id; Here = World.present world |> List.exists (fun other -> other.Id = one.Id) |})
                                 Rolled = turn.Page.Rolls |> List.exists (function Attacked(who, whom, _, _, _, _, _, _) -> who = act.Actor && whom = target.Id | Contested(who, _, _, _, _) -> who = act.Actor | _ -> false)
                                 Input = turn.Page.Input; Intent = act.Intent; Before = (List.last turn.Earlier).Narration |}
                      | None -> ()
          | _ -> () ]

let different = rows |> List.distinctBy (fun row -> row.Input, row.Before, row.Hero)
printfn $"{rows.Length} acts name a foe who is gone and fall on another; {different.Length} different; {(different |> List.distinctBy (fun row -> row.Input, row.Hero)).Length} lines"
for row in different do
    let gone = row.Gone |> List.map (fun one -> $"{one.Name} {one.Life}/{one.Attitude}, fled {one.Fled}, here {one.Here}") |> String.concat "; "
    printfn $"{row.Run} {row.Story} p{row.Page} {row.Kind} at {row.Aimed}, rolled {row.Rolled}; named {gone}"
File.WriteAllText(fsi.CommandLineArgs[2], Json.serialize rows)
