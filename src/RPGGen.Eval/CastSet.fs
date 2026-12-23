/// The missed-cast sets (#333, docs/design/plain-casts.md): each line's act, as the Interpreter might write it, put
/// through the cast question alone (`SideQuestions.askCasts`). Ids and answers only are printed, never a line's text.
/// The set files are frozen.
module RPGGen.Eval.CastSet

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
        /// cast: the act is the spell cast now. other: it is not.
        Kind: string
        Fixture: string
        Input: string
        Actor: string
        Spell: string
        Act: string
        Targets: string list
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Kind = text "kind"
            Fixture = text "fixture"
            Input = text "input"
            Actor = text "actor"
            Spell = text "spell"
            Act = text "act"
            Targets = [ for target in entry.GetProperty("targets").EnumerateArray() -> target.GetString() |> string ] } ]

let setName =
    function
    | None -> Ok "seen"
    | Some "blind" -> Ok "blind"
    | Some "blind2" -> Ok "blind2"
    | Some other -> Error $"unknown cast set '{other}' (use blind, blind2, or no --set for the seen set)"

let action (item: Item) : PlannedAction =
    { Actor = CharacterId item.Actor
      Intent = item.Act
      Kind = NoRoll "ordinary" }

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Kind: string
        Repeat: int
        /// "no cast", or the spell and whom it is cast on: "bless on hilde, pip".
        Outcome: string
        /// A cast line became a cast of its spell; another line became none.
        Right: bool
        /// A cast line's targets are the ones named.
        TargetsRight: bool
        /// Questions asked: 0 when code never asked, so nothing about the wording was tested.
        Asked: int
        FailedCalls: int
        Seconds: float
    }

let outcome (item: Item) (repeat: int) (seconds: float) (settled: PlannedAction) (calls: Llm.CallRecord list) =
    let people ids = ids |> List.sort |> String.concat ", "

    let made, right, targetsRight =
        match settled.Kind with
        | Cast(spell, targets) ->
            let targets = targets |> List.map Id.character

            $"{Id.spell spell} on {people targets}",
            item.Kind = "cast" && Id.spell spell = item.Spell,
            people targets = people item.Targets
        | _ -> "no cast", item.Kind <> "cast", false

    { Id = item.Id
      Kind = item.Kind
      Repeat = repeat
      Outcome = made
      Right = right
      TargetsRight = targetsRight
      Asked = calls |> List.filter (fun call -> call.Agent = "spellasked") |> List.length
      FailedCalls = calls |> List.filter ((=) (Shared.marker "caster")) |> List.length
      Seconds = seconds }

type Summary =
    {
        /// C1: cast lines read as casts in most of their repeats.
        CastsRead: Stats.Ratio
        /// C2: other lines that became a cast in any repeat.
        OthersCast: string list
        TargetsRight: Stats.Ratio
        /// Lines code never asked about: an "other" line here is right without the question.
        NotAsked: string list
        FailedCalls: int
        /// The outcomes that were wrong, or a cast on other people than named.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let casts = outcomes |> List.filter (fun outcome -> outcome.Kind = "cast")
    let lines = casts |> List.groupBy _.Id |> List.map snd
    let mostly (line: Outcome list) = 2 * (line |> List.filter _.Right |> List.length) > line.Length
    let read = casts |> List.filter _.Right

    { CastsRead = Stats.ratio (lines |> List.filter mostly |> List.length) lines.Length
      OthersCast =
        outcomes
        |> List.filter (fun outcome -> outcome.Kind <> "cast" && not outcome.Right)
        |> List.map _.Id
        |> List.distinct
      TargetsRight = Stats.ratio (read |> List.filter _.TargetsRight |> List.length) read.Length
      NotAsked = outcomes |> List.filter (fun outcome -> outcome.Asked = 0) |> List.map _.Id |> List.distinct
      FailedCalls = outcomes |> List.sumBy _.FailedCalls
      Wrong =
        outcomes
        |> List.filter (fun outcome -> not outcome.Right || (outcome.Kind = "cast" && not outcome.TargetsRight))
        |> List.map (fun outcome -> $"{outcome.Id}: {outcome.Outcome}")
        |> List.countBy id
        |> List.map (fun (line, count) -> $"{line} (x{count})") }

// ---------- Running ----------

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
            do! ModelGuard.ensure guard "before a question"
            let started = Diagnostics.Stopwatch.StartNew()

            let! settled, calls =
                SideQuestions.askCasts
                    engine
                    (ExploitFixtures.world item.Fixture)
                    item.Input
                    [ action item ]
                    CancellationToken.None

            let made = outcome item repeat started.Elapsed.TotalSeconds (List.head settled) calls
            log $"""  r{repeat} {made.Id} {made.Kind} -> {made.Outcome}{if made.Right then "" else " WRONG"}"""
            return made
        })
    |> TaskSeq.toListAsync
