// #297: one question per hero, "does the line give <name> something to do?", in both option orders, on every seen line
// (tuning, the spent blind set, the four fight orders sets). Writes odds only, never a line's text.
//   dotnet fsi spikes/unclear-297/perhero.fsx <out.jsonl> <wording>[,<wording>...]     (LM Studio, eval mode)
#r "../../.run/eval-297/RPGGen.Core.dll"
#r "../../.run/eval-297/RPGGen.Engine.dll"
#r "../../.run/eval-297/RPGGen.Eval.dll"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, chosen = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ',' |> List.ofArray
let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let labelled = Path.Combine(root, "evals", "labelled")

let rule =
    "You help run a D&D 5e storybook game. A fight is on, and the player writes what the heroes do next. You say whether the words give one hero something to do."

let act = "attack, cast, guard, help, talk, hide, move, run, give up"

/// Each wording: the answers in their first order, with what each means for this hero.
let wordings (name: string) =
    Map
        [ "three",
          [ "YES",
            $"the words say what {name} does ({act}), alone or as one of a group, or tell {name} to repeat the last act"
            "NO",
            $"the words do not mention {name}, or only say how {name} feels or looks, or only that the fight goes on"
            "UNCLEAR", $"the words could be read either way about {name}" ]
          "two",
          [ "YES",
            $"the words say what {name} does ({act}), alone or as one of a group, or tell {name} to repeat the last act"
            "NO",
            $"the words do not mention {name}, or only say how {name} feels or looks, or only that the fight goes on" ]
          "group",
          [ "YES",
            $"the words give {name} an act ({act}): by name, or in a group {name} belongs to (\"we\", \"both\", \"the others\"), or by \"the same again\""
            "NO",
            $"the words give {name} no act: they leave {name} out, or say only what {name} feels, thinks or looks like, or say only that the fight goes on" ] ]

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

let ask (item: UnclearSet.Item) (hero: string) (wording: string) =
    let world = Fixtures.world item.Fixture
    let name = world.Characters[CharacterId hero].Name

    let names side =
        CombatOrders.standingOn world world.Combat.Value side
        |> List.map (fun one -> world.Characters[one.Id].Name)
        |> Names.joinAnd

    let answers = (wordings name)[wording]

    [ for order in [ answers; List.rev answers ] do
          let words = order |> List.map fst
          let either = String.concat " or " words
          let lines = order |> List.map (fun (word, meaning) -> $"{word}: {meaning}") |> String.concat "\n"

          let question =
              $"Do these words give {name} something to do this round?\nThe heroes: {names PartySide}. The foes: {names FoeSide}.\nThe player writes: {item.Input}\n{lines}\nAnswer with one word: {either}."

          let odds, _ = (Shared.askOdds engine "herocheck" rule question words CancellationToken.None).Result
          odds |> Option.defaultValue Map.empty ]

let clock = System.Diagnostics.Stopwatch.StartNew()
use file = new StreamWriter(out)

for set in [ "unclear-tuning"; "unclear-blind"; "orders" ] do
    for item in UnclearSet.items labelled set do
        for hero in UnclearSet.able item.Fixture do
            for wording in chosen do
                let label =
                    if List.contains hero item.Asks then "NO"
                    elif List.contains hero item.Given then "YES"
                    else "?"

                let odds = ask item hero wording
                file.WriteLine(Json.serialize {| Set = set; Id = item.Id; Shape = item.Shape; Hero = hero; Label = label; Wording = wording; Odds = odds |})

printfn "done in %.0f s" clock.Elapsed.TotalSeconds
