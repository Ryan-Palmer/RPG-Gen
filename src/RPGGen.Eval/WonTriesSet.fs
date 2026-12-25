/// The gain sets (#400, docs/design/won-tries.md): won acts in a fight that did nothing to a foe, each with what the state
/// allowed and what the words ask for. An unclear answer is OTHER, as play would use it.
module RPGGen.Eval.WonTriesSet

open System
open System.IO
open RPGGen.Core

/// Gains are written "SEES the guard", "BREATH", "BOUND Pip", "FOOTING", "BESIDE Hilde", "HAND dagger"; none is "OTHER".
type Item =
    {
        Id: string
        Actor: string
        /// The skill or ability rolled.
        Rolled: string
        Intent: string
        /// What the state allowed, in the order asked.
        Offers: string list
        /// The right answers: more than one when the words ask for two things.
        Labels: string list
    }

type Outcome =
    { Item: Item
      Repeat: int
      Odds: Map<string, float> option list
      Given: string }

let private kinds: (string * (string -> WonTries.Gain)) list =
    [ "SEES", CharacterId >> WonTries.Sees
      "BREATH", fun _ -> WonTries.Breath
      "BOUND", CharacterId >> WonTries.Bound
      "FOOTING", fun _ -> WonTries.Footing
      "BESIDE", CharacterId >> WonTries.Beside
      "HAND", ItemId >> WonTries.InHand ]

/// A gain from its words; the names stand as ids.
let gainOf (text: string) =
    let kind, name =
        match text.IndexOf ' ' with
        | -1 -> text, ""
        | space -> text.Substring(0, space), text.Substring(space + 1)

    kinds |> List.tryFind (fst >> (=) kind) |> Option.map (fun (_, make) -> make name)

let nameOf (gain: WonTries.Gain) =
    match gain with
    | WonTries.Sees foe -> $"SEES {Id.character foe}"
    | WonTries.Breath -> "BREATH"
    | WonTries.Bound one -> $"BOUND {Id.character one}"
    | WonTries.Footing -> "FOOTING"
    | WonTries.Beside friend -> $"BESIDE {Id.character friend}"
    | WonTries.InHand thing -> $"HAND {Id.item thing}"

let load (path: string) : Item list =
    match RPGGen.Engine.Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// Problems with the set itself: a repeated id, a blank, an offer that is no gain, a label that was not offered.
let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if [ item.Actor; item.Rolled; item.Intent ] |> List.exists String.IsNullOrWhiteSpace then
              $"{item.Id}: a blank"

          if item.Offers.IsEmpty || item.Offers.Length > 9 then
              $"{item.Id}: {item.Offers.Length} offers"

          for offer in item.Offers do
              if (gainOf offer |> Option.map nameOf) <> Some offer then
                  $"{item.Id}: unknown offer {offer}"

          if item.Labels.IsEmpty then
              $"{item.Id}: no label"

          for label in item.Labels do
              if not (List.contains label (WonTries.none :: item.Offers)) then
                  $"{item.Id}: {label} was not offered" ]

let private share part whole = if whole = 0 then 0.0 else 100.0 * float part / float whole

/// Q1: right answers, in %. Q2: the acts whose only label is OTHER that get a gain, in %.
let marks (outcomes: Outcome list) =
    let right = outcomes |> List.filter (fun one -> List.contains one.Given one.Item.Labels)
    let others = outcomes |> List.filter (fun one -> one.Item.Labels = [ WonTries.none ])
    let paid = others |> List.filter (fun one -> one.Given <> WonTries.none)

    {| Right = share right.Length outcomes.Length
       OtherPaid = share paid.Length others.Length |}

let lines (outcomes: Outcome list) =
    let marks = marks outcomes
    let kind (text: string) = text.Split(' ')[0]

    [ for label, own in outcomes |> List.groupBy (fun one -> kind one.Item.Labels.Head) do
          let given =
              own
              |> List.countBy (fun one ->
                  kind one.Given + (if List.contains one.Given one.Item.Labels then "" else " (wrong)"))
              |> List.map (fun (given, count) -> $"{given} {count}")
              |> String.concat ", "

          $"{label, -8} of {own.Length, 3}: {given}"
      $"Q1 right answers: {marks.Right:F1}%% (mark: 90 or more)"
      $"Q2 OTHER acts that get a gain: {marks.OtherPaid:F1}%% (mark: 10 or fewer)" ]
