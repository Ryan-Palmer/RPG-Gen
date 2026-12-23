/// The blow sets (#314, docs/design/blow-at-thing.md): each line's attack as the Interpreter would write it, put through
/// the attack step alone (`SideQuestions.askAttack`). An end-to-end run (`labelled --set blows`) often never reaches that
/// step, because the Interpreter writes a check; here every line does. The target enum has no thing in it, so the
/// Interpreter forces somebody: the attacker (`Self`), or, on a thing line with a hostile creature in sight, that
/// creature (`Foe`). Ids and answers only are printed, never a line's text. The set files are frozen.
module RPGGen.Eval.BlowSet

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
        /// thing | absent | attack | other.
        Kind: string
        Shape: string
        Fixture: string
        Input: string
        Actor: string
        Intent: string
        Label: string
    }

/// Whom the Interpreter's enum was forced onto.
type Forced =
    | Self
    | Foe

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Kind = text "kind"
            Shape = text "shape"
            Fixture = text "fixture"
            Input = text "input"
            Actor = text "actor"
            Intent = text "intent"
            Label = text "label" } ]

let setName =
    function
    | None -> Ok "interpreter-blows"
    | Some "blind" -> Ok "interpreter-blows-blind"
    | Some "other" -> Ok "interpreter-blows-other"
    | Some other -> Error $"unknown blow set '{other}' (use blind or other, or no --set for the seen set)"

/// The world the attack step reads: the players' view, as in play.
let world (item: Item) = (Interpret.view (Fixtures.world item.Fixture) (Fixtures.pages item.Fixture)).Seen.World

/// The hostile creature in sight, if any (the first by id).
let foe (item: Item) =
    let seen = world item

    seen.Characters.TryFind(CharacterId item.Actor)
    |> Option.bind (AttackChoice.offeredTargets seen >> List.tryFind (fun other -> other.Attitude = Hostile))

/// The attacks to put through the step for one line.
let attacks (item: Item) : (Forced * PlannedAction) list =
    let attack target =
        { Actor = CharacterId item.Actor
          Intent = item.Intent
          Kind = Attack(target, None) }

    (Self, attack (CharacterId item.Actor))
    :: [ match item.Kind, foe item with
         | "thing", Some hostile -> Foe, attack hostile.Id
         | _ -> () ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

/// What the step made of the attack: "refused", "played", or "attack:<id>".
let outcomeOf (action: PlannedAction) =
    match action.Kind with
    | Impossible _ -> "refused"
    | Attack(target, _) -> $"attack:{Id.character target}"
    | _ -> "played"

type Outcome =
    { Id: string
      Kind: string
      Shape: string
      Forced: string
      Repeat: int
      Outcome: string
      Right: bool
      Seconds: float }

/// Right for its label: a thing (and an `other` line) played, an absent target refused, an attack on its own target.
let right (label: string) (outcome: string) =
    match label with
    | "refuse" -> outcome = "refused"
    | other -> outcome = other

type Summary =
    {
        /// Lines right in most of their repeats, by kind and whom the enum was forced onto.
        Right: (string * Stats.Ratio) list
        /// Ordinary attacks that stopped being an attack in any repeat.
        AttacksLost: string list
        /// The lines wrong in most repeats, with what became of them.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let lines = outcomes |> List.groupBy (fun outcome -> outcome.Id, outcome.Forced) |> List.map snd

    let mostly (line: Outcome list) = 2 * (line |> List.filter _.Right |> List.length) > line.Length

    { Right =
        lines
        |> List.groupBy (fun line -> $"{line.Head.Kind}/{line.Head.Forced}")
        |> List.map (fun (group, chosen) ->
            group, Stats.ratio (chosen |> List.filter mostly |> List.length) chosen.Length)
      AttacksLost =
        outcomes
        |> List.filter (fun outcome -> outcome.Kind = "attack" && not (outcome.Outcome.StartsWith "attack:"))
        |> List.map _.Id
        |> List.distinct
      Wrong =
        lines
        |> List.filter (mostly >> not)
        |> List.map (fun line -> $"{line.Head.Id}/{line.Head.Forced}: {line.Head.Outcome}") }

// ---------- Running ----------

let run
    (guard: unit -> Tasks.Task<Result<unit, string>>)
    (engine: Shared.Engine)
    (items: Item list)
    (repeats: int)
    (log: string -> unit)
    =
    [ for repeat in 1..repeats do
          for item in items do
              for forced, action in attacks item -> repeat, item, forced, action ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item, forced, action) ->
        task {
            do! ModelGuard.ensure guard "before a question"
            let started = Diagnostics.Stopwatch.StartNew()
            let! settled, _ = SideQuestions.askAttack engine (world item) item.Input action CancellationToken.None
            let made = outcomeOf settled

            let outcome =
                { Id = item.Id
                  Kind = item.Kind
                  Shape = item.Shape
                  Forced = string forced
                  Repeat = repeat
                  Outcome = made
                  Right = right item.Label made
                  Seconds = started.Elapsed.TotalSeconds }

            log
                $"""  r{repeat} {item.Id} {item.Kind}/{item.Shape} {forced} -> {made} {if outcome.Right then "" else "WRONG"}"""

            return outcome
        })
    |> TaskSeq.toListAsync
