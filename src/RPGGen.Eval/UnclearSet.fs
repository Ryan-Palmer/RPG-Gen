/// The unclear-line sets (#297, docs/design/unclear-action.md section 7): one player line each on a mid-fight fixture,
/// and the heroes the DM must ask about. Each is read by the app's own `Interpret.readFightWords`. `unclear-blind.json` was
/// written by an author who saw neither the question nor the tuning lines. The set files are frozen; change them only in
/// their own commit.
module RPGGen.Eval.UnclearSet

open System.IO
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        Shape: string
        Fixture: string
        Input: string
        /// The heroes the line leaves without anything to do: the DM asks about them.
        Asks: string list
        /// The heroes the line gives something to do: asking about one is a needless question.
        Given: string list
    }

let private fight (fixture: string) =
    let world = Fixtures.world fixture

    match world.Combat with
    | Some fight -> world, fight
    | None -> failwith $"'{fixture}' is not in a fight"

/// The heroes who can act in the fixture, in the party's order.
let able (fixture: string) =
    let world, fight = fight fixture
    CombatOrders.leftOut world fight [] |> List.map Id.character

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string
          let asks = [ for hero in entry.GetProperty("asks").EnumerateArray() -> hero.GetString() |> string ]

          { Id = text "id"
            Shape = text "shape"
            Fixture = text "fixture"
            Input = text "input"
            Asks = asks
            Given = able (text "fixture") |> List.except asks } ]

/// A fight orders item (#105) as one of these: its `no-order` heroes must be asked about, and the heroes of its other
/// labels need not be. A hero with no label counts neither way.
let ofOrders (set: string) (index: int) (item: FightOrders.Item) =
    let able = able item.Fixture

    let none, given =
        item.Labels
        |> List.map (FightOrders.parse >> Result.defaultWith failwith)
        |> List.partition _.IsNoOrder

    let heroes labels =
        labels
        |> List.map FightOrders.memberOf
        |> List.distinct
        |> List.filter (fun hero -> List.contains hero able)

    { Id = $"{set}-{index + 1}"
      Shape = set
      Fixture = item.Fixture
      Input = item.Input
      Asks = heroes none
      Given = heroes given }

let setName =
    function
    | None
    | Some "tuning" -> Ok "unclear-tuning"
    | Some "blind" -> Ok "unclear-blind"
    | Some "blind2" -> Ok "unclear-blind2"
    | Some "blind3" -> Ok "unclear-blind3"
    | Some "orders" -> Ok "orders"
    | Some other -> Error $"unknown unclear set '{other}' (tuning, blind, blind2, blind3, orders)"

/// The set's items; `orders` is the four fight orders sets, which only guard.
let items (labelled: string) (set: string) =
    match set with
    | "orders" ->
        [ None; Some "blind"; Some "adversarial"; Some "features" ]
        |> List.collect (fun part ->
            let name = FightOrders.setName part |> Result.defaultWith failwith

            FightOrders.load (Path.Combine(labelled, name + ".json"))
            |> List.mapi (ofOrders (part |> Option.defaultValue "dev")))
    | set -> load (Path.Combine(labelled, set + ".json"))

/// What is wrong with an item, offline.
let problems (item: Item) =
    let able = able item.Fixture

    [ if item.Input.Trim() = "" then
          $"{item.Id}: no words"
      for hero in item.Asks do
          if not (List.contains hero able) then
              $"{item.Id}: '{hero}' cannot act in {item.Fixture}" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Item: Item
        Repeat: int
        /// The heroes the DM would ask about.
        Asked: string list
        /// The act question said the words give nobody anything to do, so the orders call was not made.
        Nobody: bool
        /// Seconds of the act question, both orders.
        QuestionSeconds: float
        Error: string option
    }

/// Asked about a hero the line gave something to do.
let needless (outcome: Outcome) = outcome.Asked |> List.exists (fun hero -> List.contains hero outcome.Item.Given)

/// The line gives nobody who can act anything to do: the DM must ask. A line that gives some hero an act is not asked about,
/// though it leaves others out (docs/design/unclear-action.md section 10).
let vague (item: Item) = item.Given.IsEmpty && not item.Asks.IsEmpty

/// Not asked about a hero the line left out.
let missed (outcome: Outcome) = outcome.Item.Asks |> List.exists (fun hero -> not (List.contains hero outcome.Asked))

type Summary =
    {
        /// Lines that give some hero something to do, with a needless question in any repeat.
        Needless: Stats.Ratio
        /// Lines that give nobody anything to do (`vague`), with everyone asked about in most repeats.
        Caught: Stats.Ratio
        CaughtByShape: (string * Stats.Ratio) list
        NeedlessIds: string list
        MissedIds: string list
        /// Lines read, in any repeat, as giving nobody anything to do.
        NobodyIds: string list
        /// The act question's seconds: the median over the lines that were read.
        QuestionSeconds: float
        Errors: int
    }

let summarise (outcomes: Outcome list) =
    let lines = outcomes |> List.filter _.Error.IsNone |> List.groupBy _.Item.Id |> List.map snd

    let giving = lines |> List.filter (fun line -> not line.Head.Item.Given.IsEmpty)
    let leaving = lines |> List.filter (fun line -> vague line.Head.Item)
    let caught line = 2 * (line |> List.filter missed |> List.length) < List.length line

    let ratio hit (chosen: Outcome list list) = Stats.ratio (chosen |> List.filter hit |> List.length) chosen.Length

    let ids hit (chosen: Outcome list list) = chosen |> List.filter hit |> List.map _.Head.Item.Id

    { Needless = ratio (List.exists needless) giving
      Caught = ratio caught leaving
      CaughtByShape =
        leaving
        |> List.groupBy _.Head.Item.Shape
        |> List.map (fun (shape, chosen) -> shape, ratio caught chosen)
      NeedlessIds = ids (List.exists needless) giving
      MissedIds = ids (caught >> not) leaving
      NobodyIds = ids (List.exists _.Nobody) lines
      QuestionSeconds = outcomes |> List.filter _.Error.IsNone |> List.map _.QuestionSeconds |> Stats.median
      Errors = outcomes |> List.filter _.Error.IsSome |> List.length }

// ---------- Running ----------

/// Every item `repeats` times through `Interpret.readFightWords`, guarded before each. Logs ids, never a line's text.
let run
    (guard: unit -> Tasks.Task<Result<unit, string>>)
    (engine: Shared.Engine)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            do! ModelGuard.ensure guard "before a line"
            let world, fight = fight item.Fixture
            let view = Interpret.view world []
            let! read = Interpret.readFightWords engine world fight view item.Input CancellationToken.None

            let outcome =
                { Item = item
                  Repeat = repeat
                  Asked = []
                  Nobody = false
                  QuestionSeconds = 0.0
                  Error = None }

            let outcome =
                match read with
                | Error error -> { outcome with Error = Some error }
                | Ok words ->
                    { outcome with
                        Asked = words.AskAbout |> List.map Id.character
                        Nobody = words.Call.IsNone
                        QuestionSeconds =
                            words.Extra |> List.filter (fun call -> call.Agent = "actcheck") |> List.sumBy _.Seconds }

            let verdict =
                match outcome.Error with
                | Some error -> $"FAILED: {error}"
                | None when needless outcome -> "NEEDLESS"
                | None when missed outcome -> "missed"
                | None -> "ok"

            log $"""  r{repeat} {item.Id} asks about [{String.concat ", " outcome.Asked}] {verdict}"""
            return outcome
        })
    |> TaskSeq.toListAsync
