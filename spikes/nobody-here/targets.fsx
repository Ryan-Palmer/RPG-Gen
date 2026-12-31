// Whom the reading names for an act when that one is not here, on the saved turns outside a fight (docs/design/nobody-here.md). No model.
//   dotnet fsi spikes/nobody-here/targets.fsx <out.txt> [<stories folder>]
#load "read.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let aims kind =
    match kind with
    | Attack(target, _) -> "attack", [ target ]
    | Contest(SkillCheck Stealth, target, _) -> "stealth", [ target ]
    | Contest(SkillCheck(Persuasion | Deception | Intimidation | Insight | Performance), target, _) -> "talk", [ target ]
    | Contest(_, target, _) -> "contest", [ target ]
    | Cast(spell, targets) when RightTarget.harms spell -> "harm", targets
    | Cast(_, targets) -> "spell", targets
    | UseFeature(_, target) -> "feature", Option.toList target
    | _ -> "", []

let folder = fsi.CommandLineArgs |> Array.tryItem 2

let mutable turns = 0
let mutable acts = Map.empty<string, int>

let rows =
    Read.turns folder
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone)
    |> Seq.collect (fun turn ->
        turns <- turns + 1
        let page, world = turn.Page, turn.Before
        let answer = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

        [ for action in answer do
              if List.contains action.Actor world.Party then
                  let kind, targets = aims action.Kind

                  if not targets.IsEmpty then
                      acts <- acts |> Map.change kind (fun n -> Some(1 + Option.defaultValue 0 n))

                  for id in targets do
                      let who = world.Characters.TryFind id

                      let state =
                          match who with
                          | None -> "unknown"
                          | Some person when person.Id = action.Actor -> "self"
                          | Some person when List.contains id world.Party -> "party"
                          | Some person when person.Location <> world.PartyLocation -> "away"
                          | Some person when person.Life = Dead -> "dead"
                          | Some person when person.Life <> Alive -> "down"
                          | _ -> "here"

                      // One who is here, whom nothing names: they may be meant ("him"), or only be the one who was there to pick.
                      if state <> "here" || kind = "talk" || kind = "contest" then
                          let isIn text =
                              who
                              |> Option.exists (fun person -> Cues.namesSomeone person.Name (Id.character id) text)

                          let name = if isIn page.Input then "typed" elif isIn action.Intent then "act" else "nobody"

                          let outcome =
                              page.Rolls
                              |> List.tryPick (function
                                  | Refused(actor, reason) when actor = action.Actor -> Some $"refused: {reason}"
                                  | _ -> None)
                              |> Option.defaultValue "played"

                          {| Kind = kind
                             State = state
                             Name = name
                             Company =
                              World.present world
                              |> List.exists (fun person -> person.Life = Alive && not (List.contains person.Id world.Party))
                             Outcome = outcome
                             Line =
                              $"{kind} {state} {name} | {id} | {page.Input.Replace('\n', ' ')} | {action.Intent} | {outcome} | {turn.Run} {turn.Story} p{page.Number}" |} ])
    |> Seq.toList

printfn $"{turns} turns outside a fight; acts with a target: {acts}"

rows
|> List.countBy (fun row -> row.Kind, row.State, row.Name)
|> List.sort
|> List.iter (fun ((kind, state, name), count) -> printfn $"{kind, -8} {state, -8} {name, -7} {count}")

File.WriteAllLines(fsi.CommandLineArgs[1], rows |> List.map _.Line)
