/// The who-moved sets (#384, #391, #410; docs/design/who-moved.md): saved exploration pages (`who-tune.json`,
/// `who-gate.json`) labelled by two blind readers and a third, and written beats (`who-blind.json`), each put through the
/// app's own questions (Settle.askMove). An item says who had left the place by the end of the beat, where they were, and
/// what the state of that day did (`MovedTo`). The set files are frozen; change them only in their own commit.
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
        HereIs: string
        /// Names of the places a way out leads to.
        Exits: string list
        Party: string list
        /// The summaries of the last three pages.
        Earlier: string list
        Input: string
        Beat: string
        /// Places the answer made and did not enter.
        Made: string list
        /// Where the answer's own move took the party.
        MovedTo: string option
        /// The question of that day made the move (#182), not the answer: play now asks as if nothing had moved.
        ByQuestion: bool
        /// ALL, NOBODY or a hero's name.
        Who: string
        /// A place's name, ROAD or "NEW: ...".
        Where: string option
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let maybe (name: string) =
              match entry.TryGetProperty name with
              | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> Option.ofObj
              | _ -> None

          let text name = maybe name |> Option.defaultValue ""

          let texts (name: string) =
              match entry.TryGetProperty name with
              | true, values when values.ValueKind = JsonValueKind.Array ->
                  [ for value in values.EnumerateArray() -> value.GetString() |> string ]
              | _ -> []

          { Id = text "id"
            Here = text "here"
            HereIs = text "hereIs"
            Exits =
              texts "exits"
              |> List.map (fun way -> way.Substring(way.LastIndexOf("-> ", StringComparison.Ordinal) + 3))
            Party = texts "party"
            Earlier = texts "earlier"
            Input = text "input"
            Beat = text "beat"
            Made = texts "made"
            MovedTo = maybe "movedTo" |> Option.filter (fun place -> place <> text "here")
            ByQuestion =
              (match entry.TryGetProperty "byQuestion" with
               | true, value -> value.ValueKind = JsonValueKind.True
               | _ -> false)
            Who = text "who"
            Where = maybe "where" } ]

/// The set file's name for `--set`: the tuning set by default.
let setName =
    function
    | None -> Ok "who-tune"
    | Some "gate" -> Ok "who-gate"
    | Some "blind" -> Ok "who-blind"
    | Some other -> Error $"unknown move set '{other}' (gate, blind)"

let here (item: Item) : Location =
    { Id = LocationId item.Here
      Name = item.Here
      Description = item.HereIs
      Visual = ""
      Exits = []
      Tags = Set.empty }

/// Where the answer's own ops took the party.
let private answersMove (item: Item) = item.MovedTo |> Option.filter (fun _ -> not item.ByQuestion)

/// The question as the app would ask it for this item; a place's name is its id.
let question (item: Item) : PartyMove.Question =
    let places =
        [ yield! item.Made |> List.map (fun name -> PartyMove.Made name, name)
          yield!
              item.Exits
              |> List.distinct
              |> List.filter (fun name -> name <> item.Here && not (List.contains name item.Made))
              |> List.map (fun name -> PartyMove.Known(LocationId name), name) ]

    { Here = LocationId item.Here
      Walking = item.Party |> List.map (fun name -> CharacterId name, name)
      Moved = answersMove item |> Option.map (fun place -> LocationId place, place)
      Places = PartyMove.withWords places
      Apart = None }

/// What is wrong with an item, offline.
let problems (item: Item) =
    [ if item.Who <> "ALL" && item.Who <> "NOBODY" && not (List.contains item.Who item.Party) then
          $"{item.Id}: unknown label '{item.Who}'"
      if (item.Who = "NOBODY") <> item.Where.IsNone then
          $"{item.Id}: a place goes with somebody who left, and only then" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

/// The state after a page, as the marks compare it.
type State =
    | Together
    | Moved
    | Alone of hero: string

let truth (item: Item) =
    if item.Who = "ALL" then Moved
    elif item.Who = "NOBODY" then Together
    else Alone item.Who

/// The state of that day.
let before (item: Item) = if item.MovedTo.IsSome then Moved else Together

/// The state after a choice as MoveCheck words it.
let after (item: Item) (choice: string) =
    match choice with
    | "STAY" -> if (answersMove item).IsSome then Moved else Together
    | "BACK" -> Together
    | choice when choice.StartsWith("ALONE ", StringComparison.Ordinal) -> Alone(choice.Substring 6)
    | _ -> Moved

/// Whether a move the check found goes where the readers say: to their place, or somewhere new for ROAD, for "NEW: ..."
/// and for a place that was not offered, since NEW is then the right answer (review of 24c5023a, before any gate run).
let placed (item: Item) (choice: string) =
    match item.Where with
    | Some where when where = "ROAD" || where.StartsWith("NEW", StringComparison.Ordinal) ->
        choice = PartyMove.somewhereNew
    | Some where when (question item).Places |> List.exists (fun (_, _, name) -> name = where) ->
        choice = $"ENTER {where}"
    | Some _ -> choice = PartyMove.somewhereNew
    | None -> false

type Outcome =
    { Item: Item
      Repeat: int
      Check: Settle.MoveCheck
      Right: bool
      Seconds: float }

/// The least mass the offered words held in any order (0.0 where an order had no odds).
let leastMass (words: string list) (odds: Map<string, float> option list) =
    odds
    |> List.map (function
        | Some found -> words |> List.sumBy (fun word -> found.TryFind word |> Option.defaultValue 0.0)
        | None -> 0.0)
    |> function
        | [] -> 0.0
        | masses -> List.min masses

/// The marks W1 to W9 of the design, counted by item: an item counts when most of its repeats do.
type Summary =
    {
        Items: int
        /// W1: not everybody went and the state kept them; now it moves them.
        NewFalseMoves: Stats.Ratio
        /// W2: a hero said to be alone where nobody or everybody went.
        FalseLines: Stats.Ratio
        /// W3: everybody went and the state had it; now it does not.
        TrueMovesLost: Stats.Ratio
        /// W4: everybody went and the state missed it; found.
        MissedMovesFound: Stats.Ratio
        /// W5: one hero went, and the line names that hero.
        OneHeroRight: Stats.Ratio
        /// W6: nobody went and the state moved them; taken out.
        FalseMovesUndone: Stats.Ratio
        /// W7: the right state, now and before.
        Right: Stats.Ratio
        RightBefore: Stats.Ratio
        /// W9: of the moves found (W4), the ones to the readers' place.
        FoundMovesPlaced: Stats.Ratio
        /// Every false move, new or kept (W8).
        FalseMoves: Stats.Ratio
        LeastMass: float
        /// The items not right by most repeats: truth, before and the choices.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let items = outcomes |> List.groupBy _.Item.Id |> List.map (fun (_, group) -> group.Head.Item, group)

    let mostly hit (_, group: Outcome list) = 2 * (group |> List.filter hit |> List.length) > group.Length

    let count chosen hit =
        let chosen = items |> List.filter (fst >> chosen)
        Stats.ratio (chosen |> List.filter (mostly hit) |> List.length) chosen.Length

    let state (outcome: Outcome) = after outcome.Item outcome.Check.Choice
    let went item = truth item = Moved
    let had item = before item = Moved
    let alone item = (truth item).IsAlone

    { Items = items.Length
      NewFalseMoves = count (fun item -> not (went item) && not (had item)) (state >> _.IsMoved)
      FalseLines = count (alone >> not) (state >> _.IsAlone)
      TrueMovesLost = count (fun item -> went item && had item) (state >> _.IsMoved >> not)
      MissedMovesFound = count (fun item -> went item && not (had item)) (state >> _.IsMoved)
      OneHeroRight = count alone _.Right
      FalseMovesUndone = count (fun item -> truth item = Together && had item) (state >> _.IsTogether)
      Right = count (fun _ -> true) _.Right
      RightBefore =
        Stats.ratio (items |> List.filter (fun (item, _) -> before item = truth item) |> List.length) items.Length
      FoundMovesPlaced =
        (let found =
            items
            |> List.filter (fun (item, group) ->
                went item && not (had item) && mostly (state >> _.IsMoved) (item, group))

         Stats.ratio
             (found
              |> List.filter (mostly (fun outcome -> placed outcome.Item outcome.Check.Choice))
              |> List.length)
             found.Length)
      FalseMoves = count (went >> not) (state >> _.IsMoved)
      LeastMass =
        outcomes
        |> List.collect (fun outcome ->
            [ yield leastMass outcome.Check.Words outcome.Check.Odds
              match outcome.Check.WhereWords, outcome.Check.WhereOdds with
              | Some words, Some odds -> yield leastMass words odds
              | _ -> () ])
        |> function
            | [] -> nan
            | masses -> List.min masses
      Wrong =
        items
        |> List.filter (mostly _.Right >> not)
        |> List.map (fun (item, group) ->
            let choices = group |> List.map _.Check.Choice |> List.distinct |> String.concat ", "
            $"{item.Id}: {truth item}, before {before item}: {choices}") }

// ---------- Running ----------

/// Every item `repeats` times through Settle.askMove, guarded before each item.
let run
    (guard: unit -> Threading.Tasks.Task<Result<unit, string>>)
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
            do! ModelGuard.ensure guard "before a question"
            let started = Diagnostics.Stopwatch.StartNew()

            let! _, check, _ =
                Settle.askMove
                    engine
                    (here item)
                    item.Earlier
                    None
                    item.Input
                    item.Beat
                    (question item)
                    CancellationToken.None

            let right = after item check.Choice = truth item
            let shown = if right then "ok" else "WRONG"
            log $"  r{repeat} {item.Id} {truth item}, before {before item} -> {check.Choice} {shown}"

            return
                { Item = item
                  Repeat = repeat
                  Check = check
                  Right = right
                  Seconds = started.Elapsed.TotalSeconds }
        })
    |> TaskSeq.toListAsync
