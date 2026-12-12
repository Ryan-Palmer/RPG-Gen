/// The rulings set (#181, docs/design/rulings-questions.md): frozen worlds and one fixed action per item, labelled
/// with what code's ruling should do. Two arms on each item, both through the real Core rulings: the words (no
/// answer, the rulings as before) and the question (`Pipeline.askRuling`'s answer; its words when the odds are not
/// clear).
module RPGGen.Eval.RulingsSet

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Item =
    { Ruling: string
      Kind: string
      Fixture: string
      Input: string
      Action: PlannedAction
      Label: string }

type Outcome =
    {
        Item: Item
        Repeat: int
        /// The words' ruling (no answer).
        Words: string
        /// Whether the question was asked (its pre-filter let it through).
        Asked: bool
        /// The odds in each option order; None where there were none.
        Odds: Map<string, float> option list
        /// The answer when the odds were clear in both orders.
        Answer: RulingAnswer option
        /// The question arm's ruling: the answer's, else the words'.
        Question: string
        Seconds: float
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          let action =
              match Json.deserialize<PlannedAction list>(entry.GetProperty("actions").GetRawText()) with
              | Ok [ action ] -> action
              | Ok actions -> failwith $"rulings set: {actions.Length} actions in one item (one each)"
              | Error error -> failwith $"rulings set actions: {error}"

          { Ruling = text "ruling"
            Kind = text "kind"
            Fixture = text "fixture"
            Input = text "input"
            Action = action
            Label = text "label" } ]

let private die =
    { Faces = [ 15 ]
      Kept = 15
      Modifier = 0
      Total = 15
      Advantage = Normal }

/// What code's ruling does on this item with this answer (None: the words decide), in the set's label words: the
/// loser's condition ("Grappled", "Prone", "none") for a won contest, "drink" or "no-drink", the stabilised id or
/// "none" for a won Medicine check, "cure" or "heal" for Lay on Hands. Anything else is "unscored: ...".
let ruled (answer: RulingAnswer option) (item: Item) =
    let world = Fixtures.world item.Fixture
    let action = item.Action

    match world.Characters.TryFind action.Actor with
    | None -> $"unscored: no actor {Id.character action.Actor}"
    | Some actor ->
        match item.Ruling, action.Kind with
        | "contest", Contest(check, opponent, _) ->
            Rulings.contestWonWith answer world action.Intent check (Contested(actor.Id, die, opponent, die, true))
            |> List.tryPick (function
                | ConditionAdded(_, condition, _) -> Some(string condition)
                | _ -> None)
            |> Option.defaultValue "none"
        | "drink", NoRoll _ ->
            let drunk =
                Rulings.drinkWith answer (Rng.seeded 11UL) world actor action.Intent
                |> List.exists _.IsItemDestroyed

            if drunk then "drink" else "no-drink"
        | "stabilise", Check(reason, check, _, _, _) ->
            Decide.stabiliseWith
                answer
                world
                actor
                (action.Intent + " " + reason)
                (Checked(actor.Id, check, 10, die, true))
            |> List.tryPick (function
                | DeathSaveRolled(id, _) -> Some(Id.character id)
                | _ -> None)
            |> Option.defaultValue "none"
        | "cure", UseFeature(feature, target) ->
            let ally (other: Character) = List.contains other.Id world.Party

            match Mechanics.useFeatureWith answer (Rng.seeded 11UL) world actor action.Intent ally feature target with
            | Ok play ->
                let cured =
                    play.Events
                    |> List.exists (function
                        | ConditionRemoved(_, Poisoned) -> true
                        | _ -> false)

                if cured then "cure" else "heal"
            | Error reason -> $"unscored: refused ({reason})"
        | ruling, _ -> $"unscored: {ruling} does not fit the action"

/// One off-set line per question (#181 gate step 0), to see the answer words' first-token odds before the gated run.
/// Not a set: no label counts.
let probes =
    let athletics = SkillCheck Athletics

    let item ruling fixture actor intent kind =
        { Ruling = ruling
          Kind = "probe"
          Fixture = fixture
          Input = intent
          Action =
            { Actor = CharacterId actor
              Intent = intent
              Kind = kind }
          Label = "" }

    [ item
          "contest"
          "compass-beach"
          "bram"
          "Bram hauls the wolf off its feet"
          (Contest(athletics, CharacterId "wolf", athletics))
      item "drink" "compass-potion" "mira" "Mira swallows her potion in one go" (NoRoll "a quick, unopposed act")
      item
          "stabilise"
          "lantern-dying"
          "odo"
          "Odo kneels between the two fallen men and bandages Garrick's leg"
          (Check("stopping a dying friend's bleeding", SkillCheck Medicine, Easy, Normal, None))
      item
          "cure"
          "lantern-poisoned"
          "tamsin"
          "Tamsin places her palm on Shen's chest"
          (UseFeature(FeatureId "lay-on-hands", Some(CharacterId "shen"))) ]

/// The odds of each order as text.
let oddsText (odds: Map<string, float> option list) =
    odds
    |> List.map (
        Option.map (fun found ->
            found |> Map.toList |> List.map (fun (word, odds) -> $"{word} {odds:F3}") |> String.concat ", ")
        >> Option.defaultValue "none"
    )
    |> String.concat " | "

/// Problems with the set itself: an unscored item, or one whose question would not be asked (cure counts as asked:
/// `rulings --cure` asks it).
let problems (items: Item list) =
    items
    |> List.collect (fun item ->
        let world = Fixtures.world item.Fixture

        [ match ruled None item with
          | words when words.StartsWith "unscored" -> $"{item.Input}: {words}"
          | _ -> ()
          if (Pipeline.rulingQuestionWith true world item.Action).IsNone then
              $"{item.Input}: no question is asked" ])

/// Every item, `repeats` times, in order (one model, parallel 1). `ask` is `Pipeline.askRuling` (or a stand-in).
let run
    (ask:
        World
            -> PlannedAction
            -> Threading.Tasks.Task<(Map<string, float> option list * RulingAnswer option * Llm.CallRecord list) option>)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            let! asked = ask (Fixtures.world item.Fixture) item.Action
            let words = ruled None item

            let outcome =
                match asked with
                | None ->
                    { Item = item
                      Repeat = repeat
                      Words = words
                      Asked = false
                      Odds = []
                      Answer = None
                      Question = words
                      Seconds = 0.0 }
                | Some(odds, answer, calls) ->
                    { Item = item
                      Repeat = repeat
                      Words = words
                      Asked = true
                      Odds = odds
                      Answer = answer
                      Question = (if answer.IsSome then ruled answer item else words)
                      Seconds = calls |> List.sumBy _.Seconds }

            let mark got = if got = item.Label then "ok  " else "MISS"

            log
                $"r{repeat} {item.Ruling}/{item.Kind} words {mark outcome.Words} question {mark outcome.Question} {item.Input}"

            return outcome
        })
    |> TaskSeq.toListAsync

/// The words' ruling alone on every item (no model): the baseline.
let wordsOnly (items: Item list) =
    items
    |> List.map (fun item ->
        let words = ruled None item

        { Item = item
          Repeat = 1
          Words = words
          Asked = false
          Odds = []
          Answer = None
          Question = words
          Seconds = 0.0 })

/// One row of the report: right answers of each arm over the outcomes in a group.
type Row =
    {
        Group: string
        Outcomes: int
        Words: int
        Question: int
        /// Asked, but the odds were not clear in both orders (the words decided).
        Unclear: int
    }

let private row (group: string) (outcomes: Outcome list) =
    { Group = group
      Outcomes = outcomes.Length
      Words = outcomes |> List.filter (fun outcome -> outcome.Words = outcome.Item.Label) |> List.length
      Question = outcomes |> List.filter (fun outcome -> outcome.Question = outcome.Item.Label) |> List.length
      Unclear = outcomes |> List.filter (fun outcome -> outcome.Asked && outcome.Answer.IsNone) |> List.length }

/// The report: all, by ruling, by ruling and kind, and the wrong drinks (a drink where the label says none: it uses
/// the potion up).
let summarise (outcomes: Outcome list) =
    let rulings = outcomes |> List.map _.Item.Ruling |> List.distinct

    {| All = row "all" outcomes
       ByRuling =
        rulings
        |> List.map (fun ruling -> row ruling (outcomes |> List.filter (fun o -> o.Item.Ruling = ruling)))
       ByKind =
        outcomes
        |> List.groupBy (fun outcome -> $"{outcome.Item.Ruling}/{outcome.Item.Kind}")
        |> List.map (fun (group, inGroup) -> row group inGroup)
       WrongDrinks =
        {| Words =
            outcomes
            |> List.filter (fun outcome -> outcome.Item.Label = "no-drink" && outcome.Words = "drink")
            |> List.length
           Question =
            outcomes
            |> List.filter (fun outcome -> outcome.Item.Label = "no-drink" && outcome.Question = "drink")
            |> List.length |}
       Misses =
        outcomes
        |> List.filter (fun outcome -> outcome.Question <> outcome.Item.Label || outcome.Words <> outcome.Item.Label)
        |> List.map (fun outcome ->
            {| Repeat = outcome.Repeat
               Ruling = outcome.Item.Ruling
               Kind = outcome.Item.Kind
               Intent = outcome.Item.Action.Intent
               Label = outcome.Item.Label
               Words = outcome.Words
               Question = outcome.Question
               Odds =
                outcome.Odds
                |> List.map (
                    Option.map (fun found ->
                        found
                        |> Map.toList
                        |> List.map (fun (word, odds) -> $"{word} {odds:F2}")
                        |> String.concat ", ")
                    >> Option.defaultValue "none"
                ) |}) |}

let private format (row: Row) =
    $"{row.Group, -22} words {row.Words, 3}/{row.Outcomes, -3}  question {row.Question, 3}/{row.Outcomes, -3}  unclear {row.Unclear}"

/// The report as lines for the console.
let lines (outcomes: Outcome list) =
    let summary = summarise outcomes

    [ format summary.All
      yield! summary.ByRuling |> List.map format
      ""
      yield! summary.ByKind |> List.map format
      ""
      $"wrong drinks: words {summary.WrongDrinks.Words}, question {summary.WrongDrinks.Question}" ]
