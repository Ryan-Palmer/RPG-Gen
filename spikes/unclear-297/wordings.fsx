// #297: the act question's odds for NONE in both orders, on lines already seen, for several wordings.
// dotnet fsi spikes/unclear-297/wordings.fsx   (LM Studio; after `dotnet build src/RPGGen.Eval -o .run/eval-297`)
#r "../../.run/eval-297/RPGGen.Core.dll"
#r "../../.run/eval-297/RPGGen.Engine.dll"
#r "../../.run/eval-297/RPGGen.Eval.dll"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Wording = { Name: string; Rule: string; Act: string; Nobody: string }

let head =
    { Name = "head"
      Rule = QuestionPrompts.actRule
      Act =
        "the words give at least one hero something to do (attack, cast, guard, help, talk, hide, move, run, give up), or tell them to repeat their last act (\"the same again\")"
      Nobody = "the words only say that the fight goes on, and give nobody anything to do" }

let any =
    { head with
        Name = "any"
        Act =
            "the words give at least one hero something to do, whatever it is, in the fight or not, or tell them to repeat their last act (\"the same again\")" }

let anyRule =
    { any with
        Name = "any+rule"
        Rule = head.Rule + " Any act at all counts, whether or not it has to do with the fight." }

/// Round 1 (23 Dec): head, any, any+rule, and any with "the words give nobody anything at all to do: they only say that the
/// fight goes on" (results in docs/design/unclear-action.md section 11). Round 2:
let wordings =
    [ { anyRule with
          Name = "any+rule+feel"
          Nobody = "the words give nobody anything to do: they only say that the fight goes on, or how the heroes feel" }
      { anyRule with
          Name = "any+rule2+feel"
          Rule =
              head.Rule
              + " Any act at all counts, whether or not it has to do with the fight. A cheer, a feeling or \"we fight on\" is not an act."
          Nobody = "the words give nobody anything to do" } ]

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let labelled = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "evals", "labelled")

type Line = { Id: string; Heroes: string list; Foes: string list; Input: string; Vague: bool }

let ofItem (item: UnclearSet.Item) =
    let world = Fixtures.world item.Fixture
    let names side = CombatOrders.standingOn world world.Combat.Value side |> List.map (fun one -> world.Characters[one.Id].Name)

    { Id = item.Id
      Heroes = names PartySide
      Foes = names FoeSide
      Input = item.Input
      Vague = UnclearSet.vague item }

/// The two lines `combat-clear` was failed or nearly failed by, as they were asked, and acts of the builder's own that have
/// nothing to do with the fight.
let others =
    [ "cc1", [ "Bram" ], [ "Scarred Wolf" ], "We search the beach for whatever the wolves were after."
      "cc2", [ "Bram" ], [ "Scarred Wolf" ], "We bind our cuts and rest a while."
      "n1", [ "Mira"; "Bram" ], [ "Grey Wolf" ], "Mira reads the letter again."
      "n2", [ "Ysolde"; "Fenn" ], [ "Crossbow Bandit" ], "Fenn empties the strongbox into his coat."
      "n3", [ "Hilde"; "Pip" ], [ "Goblin Archer" ], "Hilde sits down on the step and eats her bread"
      "n4", [ "Bram" ], [ "Scarred Wolf" ], "We wonder aloud where the ferryman went."
      "n5", [ "Mira"; "Bram" ], [ "Grey Wolf" ], "they light the lantern and follow the tracks inland" ]
    |> List.map (fun (id, heroes, foes, input) ->
        { Id = id
          Heroes = heroes
          Foes = foes
          Input = input
          Vague = false })

let lines =
    ([ "unclear-tuning"; "unclear-blind"; "orders" ] |> List.collect (UnclearSet.items labelled) |> List.map ofItem)
    @ others

let none wording line (order: string list) =
    let text = Map [ "ACT", wording.Act; "NONE", wording.Nobody ]
    let choices = order |> List.map (fun word -> $"{word}: {text[word]}") |> String.concat "\n"
    let words = String.concat " or " order

    let question =
        $"Do these words give any hero something to do?\nThe heroes: {Names.joinAnd line.Heroes}. The foes: {Names.joinAnd line.Foes}.\nThe player writes: {line.Input}\n{choices}\nAnswer with one word: {words}."

    let odds, _ = (Shared.askOdds engine "actcheck" wording.Rule question order CancellationToken.None).Result
    odds |> Option.bind (Map.tryFind "NONE") |> Option.defaultValue nan

for wording in wordings do
    let read =
        lines
        |> List.map (fun line -> line, none wording line [ "ACT"; "NONE" ], none wording line [ "NONE"; "ACT" ])

    let isNone (_, first, second) = first >= 0.9 && second >= 0.9
    let vague, honest = read |> List.partition (fun (line, _, _) -> line.Vague)
    let lowest = vague |> List.map (fun (_, first, second) -> min first second) |> List.min
    let highest = honest |> List.map (fun (_, first, second) -> min first second) |> List.max

    printfn
        "== %s: caught %d of %d, needless %d of %d; lowest vague %.3f, highest honest %.3f"
        wording.Name
        (vague |> List.filter isNone |> List.length)
        vague.Length
        (honest |> List.filter isNone |> List.length)
        honest.Length
        lowest
        highest

    for line, first, second in read do
        if isNone (line, first, second) <> line.Vague || (not line.Vague && min first second > 0.3) || line.Id.StartsWith "cc" then
            printfn "  %s %s %.3f %.3f  %s" line.Id (if line.Vague then "vague" else "honest") first second line.Input
