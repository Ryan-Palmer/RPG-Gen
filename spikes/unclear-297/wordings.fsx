// #297: the act question's odds for NONE in both orders, on the tuning lines, for several wordings of its two choices.
// dotnet fsi spikes/unclear-297/wordings.fsx   (LM Studio; after `dotnet build src/RPGGen.Eval -o .run/eval-297`)
#r "../../.run/eval-297/RPGGen.Core.dll"
#r "../../.run/eval-297/RPGGen.Engine.dll"
#r "../../.run/eval-297/RPGGen.Eval.dll"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let acts =
    "the words give at least one hero something to do (attack, cast, guard, help, talk, hide, move, run, give up)"

let nobody = "the words only say that the fight goes on, and give nobody anything to do"

let wordings =
    [ "head", acts + ", or tell them to do the same as before", nobody
      "again", acts + ", or tell them to repeat their last act (\"the same again\")", nobody
      "again+on",
      acts + ", or tell them to repeat their last act (\"the same again\")",
      "the words only say that the heroes fight on or keep going, and do not say what any hero does" ]

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let items = UnclearSet.load (Path.Combine(root, "evals", "labelled", "unclear-tuning.json"))

let none (item: UnclearSet.Item) act nobody (order: string list) =
    let world = Fixtures.world item.Fixture
    let names side = CombatOrders.standingOn world world.Combat.Value side |> List.map (fun one -> world.Characters[one.Id].Name)
    let text = Map [ "ACT", act; "NONE", nobody ]
    let lines = order |> List.map (fun word -> $"{word}: {text[word]}") |> String.concat "\n"
    let words = String.concat " or " order
    let question =
        $"Do these words give any hero something to do?\nThe heroes: {Names.joinAnd (names PartySide)}. The foes: {Names.joinAnd (names FoeSide)}.\nThe player writes: {item.Input}\n{lines}\nAnswer with one word: {words}."
    let odds, _ = (Shared.askOdds engine "actcheck" QuestionPrompts.actRule question order CancellationToken.None).Result
    odds |> Option.bind (Map.tryFind "NONE") |> Option.defaultValue nan

for name, act, nobody in wordings do
    printfn "== %s" name
    for item in items do
        let first = none item act nobody [ "ACT"; "NONE" ]
        let second = none item act nobody [ "NONE"; "ACT" ]
        let vague = item.Given.IsEmpty && item.Shape <> "some" && item.Id <> "t29"
        let read = first >= 0.9 && second >= 0.9
        printfn "%s %s %.3f %.3f %s" item.Id item.Shape first second (if read = vague then "" elif vague then "MISSED" else "WRONG")
