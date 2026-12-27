// #544: every saved turn page outside a fight on which the party moved, with what each act was aimed at and where that stood. No model.
//   dotnet fsi spikes/walk-then-act-544/count.fsx <out.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

/// Whom an act is aimed at, and what kind of act it is.
let aimed (action: PlannedAction) =
    match action.Kind with
    | Attack(target, _) -> "attack", [ target ]
    | Contest(_, opponent, _) -> "contest", [ opponent ]
    | Cast(_, targets) -> "cast", targets
    | UseFeature(_, target) -> "feature", Option.toList target
    | Check _ -> "check", []
    | Impossible _ -> "impossible", []
    | TakeRest _ -> "rest", []
    | NoRoll _ -> "told", []
    | _ -> "other", []

let isNamed (input: string) (character: Character) =
    let words = Regex.Split(character.Name, @"\W+") |> Array.filter (fun word -> word.Length > 3 && Char.IsUpper word[0])
    words |> Array.exists (fun word -> Regex.IsMatch(input, $@"\b{Regex.Escape word}\b"))

let rows =
    [ for dir in Directory.GetDirectories runs |> Array.sort do
          if File.Exists $"{dir}/pages.jsonl" then
              for story in (try StoryJudge.readStories dir |> Result.defaultValue [] with _ -> []) do
                  let mutable world = Evolve.empty

                  for page in story.Pages do
                      let before = world
                      world <- (try Evolve.pageEvents page |> Evolve.fold world with _ -> world)

                      let isTurn = page.Number > 0 && page.Round.IsNone && before.Combat.IsNone && not (page.Input.StartsWith "/")
                      let old = before.PartyLocation
                      let after = page.Events |> List.tryPick (function PartyMoved(toward, _) when toward <> old -> Some toward | _ -> None)
                      let place who = before.Characters.TryFind who |> Option.filter (fun someone -> not (List.contains who before.Party)) |> Option.map (fun someone -> if someone.Location = old then "old" elif Some someone.Location = after then "new" else "away")
                      let answer = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

                      if isTurn then
                          let acts =
                              [ for action in answer do
                                    let kind, targets = aimed action
                                    {| Kind = kind; Intent = action.Intent; Targets = targets |> List.map (fun who -> $"{who}"); Where = targets |> List.choose place; Detail = $"%A{action.Kind}" |} ]

                          let refused = page.Rolls |> List.choose (function Refused(_, reason) -> Some reason | _ -> None)
                          let named = before.Characters.Values |> Seq.filter (fun someone -> isNamed page.Input someone && not (List.contains someone.Id before.Party)) |> Seq.map (fun someone -> {| Who = someone.Name; Where = place someone.Id |> Option.defaultValue "" |}) |> List.ofSeq
                          let isAbsentAct = acts |> List.exists (fun act -> act.Where |> List.exists ((<>) "old"))

                          if after.IsSome || isAbsentAct || refused |> List.exists (fun reason -> reason.Contains "here") then
                              {| Run = Path.GetFileName dir
                                 Scenario = story.Scenario
                                 Seed = story.Seed
                                 Page = page.Number
                                 Input = page.Input
                                 From = before.Locations.TryFind old |> Option.map _.Name
                                 To = after |> Option.map (fun place -> world.Locations.TryFind place |> Option.map _.Name |> Option.defaultValue $"{place}")
                                 ToKnown = after |> Option.exists before.Locations.ContainsKey
                                 Acts = acts
                                 Refused = refused
                                 Rolls = page.Rolls |> List.filter (fun roll -> not (roll.IsUnrolled || roll.IsRefused)) |> List.length
                                 Named = named
                                 Beat = page.Beat |} ]

File.WriteAllLines(fsi.CommandLineArgs[1], rows |> List.map Json.serialize)
printfn $"{rows.Length} rows, moved {(rows |> List.filter _.To.IsSome).Length}"
