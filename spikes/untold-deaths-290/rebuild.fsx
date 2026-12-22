/// #290, no model: can a saved death page be told again? A round page's narrator request needs the round's play, which the page
/// does not store: this plays the saved orders again with the story's seed and compares the dice and the deaths.
///   dotnet fsi spikes/untold-deaths-290/rebuild.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = @"I:\Repos\RPGGen\evals\runs"

let frozen =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "frozen.tsv"))
    |> Array.skip 1
    |> Array.map (fun line -> let cells = line.Split '\t' in cells[0], int cells[1], cells[3] = "True")

let died (events: Event list) = events |> List.choose (function LifeChanged(who, Dead) -> Some who | _ -> None) |> Set.ofList

let checkedPages =
    [ for story, number, round in frozen do
          if round then
              let run, name = let parts = story.Split '/' in parts[0], parts[1]
              let cut = name.LastIndexOf "-s"
              let scenario, seed = name[.. cut - 1], int name[cut + 2 ..]

              let pages =
                  File.ReadAllLines(Path.Combine(root, run, "pages.jsonl"))
                  |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
                  |> Array.filter (fun line -> line.Scenario = scenario && line.Seed = seed)
                  |> Array.map _.Page
                  |> Array.sortBy _.Number
                  |> Array.toList

              let page = pages |> List.find (fun page -> page.Number = number)
              let earlier = pages |> List.filter (fun page -> page.Number < number)
              let before = Evolve.ofPages earlier
              let storySeed = Rng.scenarioSeed scenario seed
              // The party's orders; the foes' are code's.
              let orders = page.Actions |> List.filter (fun action -> List.contains action.Actor before.Party)
              let last = earlier |> List.tryLast |> Option.filter _.Round.IsSome |> Option.map _.Actions |> Option.defaultValue []
              let foes = if before.Combat.IsSome then [] else Combat.partyAttacks storySeed number before orders |> Combat.startingFoes before
              let play = Combat.playRoundWith None storySeed number before foes last orders
              let sameDice = play |> Option.exists (fun play -> play.Outcome.Rolls = page.Rolls)
              let sameDead = play |> Option.exists (fun play -> died play.Outcome.Events = died page.Events)
              story, number, play.IsSome, sameDice, sameDead ]

let count test = checkedPages |> List.filter test |> List.length
printfn $"round death pages {checkedPages.Length}; played again {count (fun (_, _, played, _, _) -> played)}; the same dice {count (fun (_, _, _, dice, _) -> dice)}; the same deaths {count (fun (_, _, _, _, dead) -> dead)}"
for story, number, played, dice, dead in checkedPages |> List.filter (fun (_, _, _, dice, dead) -> not dice || not dead) do printfn $"  {story} p{number} played {played} dice {dice} dead {dead}"
