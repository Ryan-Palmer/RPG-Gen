/// The party-move sets (#182 redesign, docs/design/party-move.md section 8): frozen (place, player's words, beat,
/// places made, label) items, each put through the app's own questions (Pipeline.askMove). `moves.json` was harvested
/// from saved dev pages on which PartyMove.question is asked and labelled by hand; `moves-blind.json` was written by an
/// agent that never saw the questions. The probe (`moves-probe.json`, the 182 dev pages, unlabelled) prints each
/// question's raw odds in both orders: answer mass and order flips. The set files are frozen; change them only in their
/// own commit.
module RPGGen.Eval.MoveSet

open System
open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        Here: string
        Input: string
        Beat: string
        Created: string list
        /// stay | moved (left, any destination) | new | enter:<created name>; "?" in the probe.
        Label: string
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Here = text "here"
            Input = text "input"
            Beat = text "beat"
            Created = [ for name in entry.GetProperty("created").EnumerateArray() -> name.GetString() |> string ]
            Label =
              match entry.TryGetProperty "label" with
              | true, label -> label.GetString() |> string
              | _ -> "?" } ]

/// The set file's name for `--set`: the harvested set by default.
let setName =
    function
    | None -> Ok "moves"
    | Some "blind" -> Ok "moves-blind"
    | Some "confirm" -> Ok "moves-confirm"
    | Some "blind2" -> Ok "moves-blind-2"
    | Some other -> Error $"unknown move set '{other}' (blind, confirm, blind2)"

/// The question as the app would ask it for this item (the place id is not used by the questions).
let question (item: Item) : PartyMove.Question =
    { Here = LocationId item.Here
      Created = List.zip (List.truncate item.Created.Length PartyMove.placeWords) (List.truncate 3 item.Created) }

/// What is wrong with an item, offline: a label that does not parse or names no created place.
let problems (item: Item) =
    [ match item.Label with
      | "stay"
      | "moved"
      | "new" -> ()
      | label when label.StartsWith "enter:" ->
          let name = label.Substring 6

          if not (item.Created |> List.contains name) then
              $"{item.Id}: enters '{name}', which it did not make"
      | label -> $"{item.Id}: unknown label '{label}'" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

/// The label's class, as the report names it.
let labelClass (label: string) = if label.StartsWith "enter:" then "enter" else label

/// Whether the choice ("STAY", "NEW" or "ENTER <name>") is right for the label.
let right (label: string) (choice: string) =
    match label with
    | "stay" -> choice = "STAY"
    | "moved" -> choice <> "STAY"
    | "new" -> choice = PartyMove.somewhereNew
    | label when label.StartsWith "enter:" -> choice = $"ENTER {label.Substring 6}"
    | _ -> false

/// Whether the first question's answer (left or not) is right for the label.
let leftRight (label: string) (hasLeft: bool) = (label <> "stay") = hasLeft

type Outcome =
    {
        Item: Item
        Repeat: int
        Check: Pipeline.MoveCheck
        Left: bool
        /// The first question by the older every-order rule (reported only).
        LeftEveryOrder: bool
        Right: bool
        Seconds: float
    }

/// The top word in each order of one question, and whether they differ (an order flip).
let flipped (words: string list) (odds: Map<string, float> option list) =
    let tops =
        odds
        |> List.map (
            Option.map (fun found -> words |> List.maxBy (fun word -> found.TryFind word |> Option.defaultValue 0.0))
        )

    (tops |> List.distinct |> List.length) > 1

/// The least mass the offered words held in any order (0.0 where an order had no odds).
let leastMass (words: string list) (odds: Map<string, float> option list) =
    odds
    |> List.map (function
        | Some found -> words |> List.sumBy (fun word -> found.TryFind word |> Option.defaultValue 0.0)
        | None -> 0.0)
    |> function
        | [] -> 0.0
        | masses -> List.min masses

type Summary =
    {
        Outcomes: int
        Right: Stats.Ratio
        ByLabel: (string * Stats.Ratio) list
        /// Stay outcomes the questions moved (a false move: with no place made, it invents a place).
        FalseMoves: Stats.Ratio
        /// Outcomes labelled as a move (moved, new, enter) whose first answer was YES.
        LeftRecall: Stats.Ratio
        /// The same by the every-order rule (reported only).
        LeftRecallEveryOrder: Stats.Ratio
        FalseMovesEveryOrder: Stats.Ratio
        /// new and enter outcomes on which the where question was asked (a place was made and the answer was YES):
        /// destination right. Outcomes with no place made go NEW without asking and are not counted.
        Destination: Stats.Ratio
        /// Per item, by the majority of its repeats (the repeats of one logprob question are near-identical, so the
        /// gate counts items): stay items moved, move items left, and asked destination items right.
        FalseMoveItems: Stats.Ratio
        LeftRecallItems: Stats.Ratio
        DestinationItems: Stats.Ratio
        /// First-question order flips, and second-question flips where asked.
        LeftFlips: Stats.Ratio
        WhereFlips: Stats.Ratio
        /// The least answer mass seen in any order of either question.
        LeastMass: float
    }

let summarise (outcomes: Outcome list) =
    let ratio (chosen: Outcome list) (hit: Outcome -> bool) =
        Stats.ratio (chosen |> List.filter hit |> List.length) chosen.Length

    let stays = outcomes |> List.filter (fun outcome -> outcome.Item.Label = "stay")
    let moves = outcomes |> List.filter (fun outcome -> outcome.Item.Label <> "stay")

    let destined =
        moves
        |> List.filter (fun outcome -> outcome.Item.Label <> "moved" && outcome.Check.WhereOdds.IsSome)

    // Items whose repeats mostly satisfy `hit`, of the items in `chosen`.
    let byItem (chosen: Outcome list) (hit: Outcome -> bool) =
        let items = chosen |> List.groupBy _.Item.Id

        let mostly =
            items
            |> List.filter (fun (_, repeats) -> 2 * (repeats |> List.filter hit |> List.length) > repeats.Length)

        Stats.ratio mostly.Length items.Length

    let asked = outcomes |> List.filter (fun outcome -> outcome.Check.WhereOdds.IsSome)

    { Outcomes = outcomes.Length
      Right = ratio outcomes _.Right
      ByLabel =
        outcomes
        |> List.groupBy (fun outcome -> labelClass outcome.Item.Label)
        |> List.map (fun (label, group) -> label, ratio group _.Right)
      FalseMoves = ratio stays (fun outcome -> outcome.Check.Choice <> "STAY")
      LeftRecall = ratio moves _.Left
      LeftRecallEveryOrder = ratio moves _.LeftEveryOrder
      FalseMovesEveryOrder = ratio stays _.LeftEveryOrder
      Destination = ratio destined _.Right
      FalseMoveItems = byItem stays (fun outcome -> outcome.Check.Choice <> "STAY")
      LeftRecallItems = byItem moves _.Left
      DestinationItems = byItem destined _.Right
      LeftFlips = ratio outcomes (fun outcome -> flipped outcome.Check.Words outcome.Check.Odds)
      WhereFlips =
        ratio asked (fun outcome ->
            flipped
                (outcome.Check.WhereWords |> Option.defaultValue [])
                (outcome.Check.WhereOdds |> Option.defaultValue []))
      LeastMass =
        outcomes
        |> List.collect (fun outcome ->
            [ yield leastMass outcome.Check.Words outcome.Check.Odds
              match outcome.Check.GoneOdds with
              | Some odds -> yield leastMass PartyMove.goneWords odds
              | None -> ()
              match outcome.Check.WhereWords, outcome.Check.WhereOdds with
              | Some words, Some odds -> yield leastMass words odds
              | _ -> () ])
        |> function
            | [] -> nan
            | masses -> List.min masses }

// ---------- Running ----------

/// Every item `repeats` times through Pipeline.askMove, guarded before each item.
let run
    (guard: unit -> Threading.Tasks.Task<Result<unit, string>>)
    (engine: Pipeline.Engine)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            do! ModelGuard.ensure guard "before a question"
            let started = Diagnostics.Stopwatch.StartNew()

            let! choice, check, _ =
                Pipeline.askMove engine item.Here item.Input item.Beat (question item) CancellationToken.None

            let choiceText = check.Choice

            let outcome =
                { Item = item
                  Repeat = repeat
                  Check =
                    { check with
                        Moved = choice <> PartyMove.Stay }
                  Left = PartyMove.left check.Odds (check.GoneOdds |> Option.defaultValue [])
                  LeftEveryOrder = PartyMove.leftEveryOrder check.Odds (check.GoneOdds |> Option.defaultValue [])
                  Right = right item.Label choiceText
                  Seconds = started.Elapsed.TotalSeconds }

            log $"""  r{repeat} {item.Id} {item.Label} -> {choiceText} {if outcome.Right then "ok" else "WRONG"}"""
            return outcome
        })
    |> TaskSeq.toListAsync

/// One probe line: every question asked regardless of the earlier answers (the where question only when the item made
/// places), with each order's raw odds.
type ProbeLine =
    {
        Item: Item
        Question: string
        Words: string list
        Odds: Map<string, float> option list
        LeastMass: float
        Flipped: bool
        /// Whether the stop rule reads this line's mass: always for the still question; for the gone question only when
        /// every member is away by the rule, and for the where question only when they have left (else its premise is
        /// false).
        Counted: bool
    }

let probe (engine: Pipeline.Engine) (items: Item list) (log: string -> unit) =
    items
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun item ->
        task {
            let question = question item
            let ct = CancellationToken.None

            let! stillAnswers =
                Pipeline.moveOdds
                    engine
                    "movecheck"
                    PartyMove.stillWords
                    (Prompts.stillHereQuestion item.Here item.Input item.Beat)
                    ct

            let! goneAnswers =
                Pipeline.moveOdds
                    engine
                    "movecheck"
                    PartyMove.goneWords
                    (Prompts.goneQuestion item.Here item.Input item.Beat)
                    ct

            let! whereAnswers =
                if question.Created.IsEmpty then
                    Threading.Tasks.Task.FromResult []
                else
                    Pipeline.moveOdds
                        engine
                        "movecheck"
                        question.WhereWords
                        (Prompts.whereQuestion item.Here item.Input item.Beat question)
                        ct

            let allAway = PartyMove.allAway (stillAnswers |> List.map fst)

            let hasLeft = PartyMove.left (stillAnswers |> List.map fst) (goneAnswers |> List.map fst)

            let line name words (answers: (Map<string, float> option * _) list) =
                let odds = answers |> List.map fst

                { Item = item
                  Question = name
                  Words = words
                  Odds = odds
                  LeastMass = leastMass words odds
                  Flipped = flipped words odds
                  Counted =
                    match name with
                    | "still" -> true
                    | "gone" -> allAway
                    | _ -> hasLeft }

            let lines =
                [ yield line "still" PartyMove.stillWords stillAnswers
                  yield line "gone" PartyMove.goneWords goneAnswers
                  if not whereAnswers.IsEmpty then
                      yield line "where" question.WhereWords whereAnswers ]

            for probeLine in lines do
                let odds =
                    probeLine.Odds
                    |> List.map (function
                        | Some found ->
                            probeLine.Words
                            |> List.map (fun word ->
                                let value = found.TryFind word |> Option.defaultValue 0.0
                                $"{word} {value:F3}")
                            |> String.concat " "
                        | None -> "none")
                    |> String.concat " | "

                log
                    $"""  {item.Id} {probeLine.Question}: {odds}; mass {probeLine.LeastMass:F3}{if probeLine.Flipped then " FLIP" else ""}"""

            return lines
        })
    |> TaskSeq.toListAsync
    |> fun lines ->
        task {
            let! lines = lines
            return List.concat lines
        }
