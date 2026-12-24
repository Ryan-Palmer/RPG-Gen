/// The edge sets (#398, docs/design/clever-acts.md): acts in a fight, each labelled with what a won roll gives. Scored as
/// play uses the answer: an unclear one hinders the foe.
module RPGGen.Eval.EdgesSet

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Item =
    { Id: string
      Actor: string
      Foe: string
      Check: string
      Intent: string
      Label: string }

type Outcome =
    {
        Item: Item
        Repeat: int
        Odds: Map<string, float> option list
        /// The answer when the odds were clear in both orders.
        Answer: string option
        /// What play does with it: the answer, else HINDER.
        Given: string
    }

let labels = [ "OPENING", Opening; "HINDER", Hinder; "GIVEUP", GiveUp; "OTHER", NoEdge ]

let nameOf edge = labels |> List.find (snd >> (=) edge) |> fst

let load (path: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// Problems with the set itself: a repeated id, an unknown label, a blank.
let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if not (labels |> List.exists (fst >> (=) item.Label)) then
              $"{item.Id}: unknown label {item.Label}"

          if [ item.Actor; item.Foe; item.Intent ] |> List.exists String.IsNullOrWhiteSpace then
              $"{item.Id}: a blank" ]

let private share part whole = if whole = 0 then 0.0 else 100.0 * float part / float whole

/// Q1: the labelled answers, in %. Q2: the OTHER acts that get an edge, in %.
let marks (outcomes: Outcome list) =
    let right = outcomes |> List.filter (fun outcome -> outcome.Given = outcome.Item.Label)

    let others = outcomes |> List.filter (fun outcome -> outcome.Item.Label = "OTHER")
    let paid = others |> List.filter (fun outcome -> outcome.Given <> "OTHER")

    {| Right = share right.Length outcomes.Length
       OtherPaid = share paid.Length others.Length
       Unclear = share (outcomes |> List.filter _.Answer.IsNone |> List.length) outcomes.Length |}

let lines (outcomes: Outcome list) =
    let marks = marks outcomes

    [ for label, _ in labels do
          let own = outcomes |> List.filter (fun outcome -> outcome.Item.Label = label)

          let given =
              own
              |> List.countBy _.Given
              |> List.map (fun (given, count) -> $"{given} {count}")
              |> String.concat ", "

          $"{label, -8} of {own.Length, 3}: {given}"
      $"Q1 labelled answer: {marks.Right:F1}%% (mark: 85 or more)"
      $"Q2 OTHER acts that get an edge: {marks.OtherPaid:F1}%% (mark: 15 or fewer)"
      $"unclear (they hinder): {marks.Unclear:F1}%%" ]
