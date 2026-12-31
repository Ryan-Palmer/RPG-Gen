/// The deed sets (docs/design/deed-turns.md): what a hero does at a story's great moment, each labelled with whether it is the
/// deed that the moment waits for. Asked as play asks (`SideQuestions.askDeed`). Ids and answers only are printed, never a
/// line's text. The blind set is frozen.
module RPGGen.Eval.DeedSet

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        /// EARLIER or LAST.
        Act: string
        Ending: string
        Event: string
        Danger: string
        Actor: string
        Typed: string
        Intent: string
        /// DEED; ASIDE: real, but beside what the story's question turns on; OTHER: a look, a question, a plan, a wait.
        Label: string
    }

let acts = [ "EARLIER"; "LAST" ]
let labels = [ "DEED"; "ASIDE"; "OTHER" ]

let setName =
    function
    | None -> Ok "tune"
    | Some "blind" -> Ok "blind"
    | Some other -> Error $"unknown deed set '{other}' (use blind, or no --set for the tuning set)"

let load (path: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// Problems with the set itself: a repeated id, an unknown act or label, a blank.
let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if not (List.contains item.Act acts) then
              $"{item.Id}: unknown act {item.Act}"

          if not (List.contains item.Label labels) then
              $"{item.Id}: unknown label {item.Label}"

          if
              [ item.Ending; item.Event; item.Danger; item.Actor; item.Typed; item.Intent ]
              |> List.exists String.IsNullOrWhiteSpace
          then
              $"{item.Id}: a blank" ]

let moment (item: Item) : DeedPrompts.Moment =
    { What = item.Event
      Danger = item.Danger
      Settles = if item.Act = "LAST" then Some item.Ending else None }

/// In an earlier act a deed beside the point ends it too; in the last act it must not.
let wanted (item: Item) = item.Label = "DEED" || item.Label = "ASIDE" && item.Act = "EARLIER"

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Act: string
        Label: string
        Wanted: bool
        Repeat: int
        /// None: a call failed or its odds could not be read; play then takes it for no deed.
        Deed: bool option
        /// The odds of YES in each order.
        Odds: float list
    }

type Summary =
    {
        /// Mark 1: lines that are to end the moment and do, in most of their answers.
        Deeds: Stats.Ratio
        /// Mark 2: lines that are not to end it, and do.
        Wrong: Stats.Ratio
        /// Mark 3: of the last act's lines beside the point, those that end it.
        LastAside: Stats.Ratio
        Missed: string list
        WrongIds: string list
        Failed: int
    }

let summarise (outcomes: Outcome list) =
    let lines =
        outcomes |> List.groupBy _.Id |> List.map (fun (id, answers) -> id, List.head answers, answers)

    let isYes (answers: Outcome list) =
        2 * (answers |> List.filter (fun answer -> answer.Deed = Some true) |> List.length) > answers.Length

    let ratio chosen =
        let chosen = lines |> List.filter (fun (_, first, _) -> chosen first)
        Stats.ratio (chosen |> List.filter (fun (_, _, answers) -> isYes answers)).Length chosen.Length

    let ids chosen =
        lines
        |> List.filter (fun (_, first, answers) -> chosen first (isYes answers))
        |> List.map (fun (id, first, _) -> $"{id} {first.Act} {first.Label}")

    { Deeds = ratio _.Wanted
      Wrong = ratio (_.Wanted >> not)
      LastAside = ratio (fun first -> first.Act = "LAST" && first.Label = "ASIDE")
      Missed = ids (fun first yes -> first.Wanted && not yes)
      WrongIds = ids (fun first yes -> yes && not first.Wanted)
      Failed = outcomes |> List.filter _.Deed.IsNone |> List.length }
