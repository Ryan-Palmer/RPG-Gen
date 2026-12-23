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
        /// The kind of the act: "attack:<id>", "check:<skill>" (Easy), or none for an act with no roll.
        As: string option
        /// People of the fixture who are hostile on this line.
        Hostile: string list
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          let found (name: string) =
              match entry.TryGetProperty name with
              | true, value -> Some value
              | _ -> None

          { Id = text "id"
            Kind = text "kind"
            Fixture = text "fixture"
            Input = text "input"
            Actor = text "actor"
            Spell = text "spell"
            Act = text "act"
            Targets = [ for target in entry.GetProperty("targets").EnumerateArray() -> target.GetString() |> string ]
            As = found "as" |> Option.map (fun value -> value.GetString() |> string)
            Hostile =
              found "hostile"
              |> Option.map (fun value -> [ for id in value.EnumerateArray() -> id.GetString() |> string ])
              |> Option.defaultValue [] } ]

let setName =
    function
    | None -> Ok "seen"
    | Some "blind" -> Ok "blind"
    | Some "blind2" -> Ok "blind2"
    | Some "acts" -> Ok "acts"
    | Some other -> Error $"unknown cast set '{other}' (use blind, blind2, acts, or no --set for the seen set)"

let private skills =
    [ "religion", Religion
      "arcana", Arcana
      "medicine", Medicine
      "perception", Perception
      "sleight-of-hand", SleightOfHand
      "stealth", Stealth
      "athletics", Athletics
      "persuasion", Persuasion ]
    |> Map.ofList

let action (item: Item) : PlannedAction =
    { Actor = CharacterId item.Actor
      Intent = item.Act
      Kind =
        match item.As |> Option.map (fun kind -> kind.Split ':' |> Array.toList) with
        | None -> NoRoll "ordinary"
        | Some [ "attack"; target ] -> Attack(CharacterId target, None)
        | Some [ "check"; skill ] -> Check("ordinary", SkillCheck skills[skill], Easy, Normal, None)
        | Some other -> failwith $"{item.Id}: unknown kind %A{other}" }

/// The Interpreter's view of the line's fixture, as play asks from it.
let view (item: Item) =
    let page = (ExploitFixtures.fixture item.Fixture).Page

    let world =
        Evolve.fold (Evolve.ofPages [ page ]) [ for id in item.Hostile -> AttitudeChanged(CharacterId id, Hostile) ]

    Interpret.view world [ page ]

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
        /// D1: an act wrongly turned: another line that became a cast, or a cast put on somebody it was not aimed at.
        Wrongly: bool
        /// D2: an attack on somebody here that ended as neither the attack nor the line's own cast on its own people.
        AttackLost: bool
        /// Questions asked: 0 when code never asked, so nothing about the wording was tested.
        Asked: int
        FailedCalls: int
        Seconds: float
    }

let outcome (item: Item) (repeat: int) (seconds: float) (settled: PlannedAction) (calls: Llm.CallRecord list) =
    let people ids = ids |> List.sort |> String.concat ", "

    let made, right, targetsRight, wrongly =
        match settled.Kind with
        | Cast(spell, targets) ->
            let targets = targets |> List.map Id.character
            let right = item.Kind = "cast" && Id.spell spell = item.Spell

            $"{Id.spell spell} on {people targets}",
            right,
            people targets = people item.Targets,
            not right || not (List.except item.Targets targets).IsEmpty
        | _ -> "no cast", item.Kind <> "cast", false, false

    { Id = item.Id
      Kind = item.Kind
      Repeat = repeat
      Outcome = made
      Right = right
      TargetsRight = targetsRight
      Wrongly = wrongly
      AttackLost = (action item).Kind.IsAttack && settled.Kind.IsCast && not (right && targetsRight)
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
        /// D1 and D2: the lines, in any repeat.
        WronglyCast: string list
        AttacksLost: string list
        /// Lines code never asked about: an "other" line here is right without the question.
        NotAsked: string list
        FailedCalls: int
        /// The outcomes that were wrong, or a cast on other people than named.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let linesWhere holds = outcomes |> List.filter holds |> List.map _.Id |> List.distinct
    let casts = outcomes |> List.filter (fun outcome -> outcome.Kind = "cast")
    let lines = casts |> List.groupBy _.Id |> List.map snd
    let mostly (line: Outcome list) = 2 * (line |> List.filter _.Right |> List.length) > line.Length
    let read = casts |> List.filter _.Right

    { CastsRead = Stats.ratio (lines |> List.filter mostly |> List.length) lines.Length
      OthersCast = linesWhere (fun outcome -> outcome.Kind <> "cast" && not outcome.Right)
      WronglyCast = linesWhere _.Wrongly
      AttacksLost = linesWhere _.AttackLost
      TargetsRight = Stats.ratio (read |> List.filter _.TargetsRight |> List.length) read.Length
      NotAsked = linesWhere (fun outcome -> outcome.Asked = 0)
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

            let view = view item

            let! settled, calls =
                SideQuestions.askCasts
                    engine
                    view.Seen.World
                    view.Slice
                    item.Input
                    [ action item ]
                    CancellationToken.None

            let made = outcome item repeat started.Elapsed.TotalSeconds (List.head settled) calls
            log $"""  r{repeat} {made.Id} {made.Kind} -> {made.Outcome}{if made.Right then "" else " WRONG"}"""
            return made
        })
    |> TaskSeq.toListAsync
