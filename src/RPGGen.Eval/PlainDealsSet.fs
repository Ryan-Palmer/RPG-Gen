/// The plain-deal sets (#605, docs/design/plain-deal.md): an act that meets something that already stands, labelled SAME (it only takes that) or
/// PUSH. Only a SAME loses its roll in play.
module RPGGen.Eval.PlainDealsSet

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Ware = { Name: string; Price: int }

type Item =
    {
        Id: string
        /// SALE, DUE or BEATEN.
        Kind: string
        Who: string list
        Wares: Ware list
        /// The gold promised, and for what.
        Pay: int
        For: string
        Actor: string
        Input: string
        Intent: string
        Label: string
    }

type Outcome =
    {
        Item: Item
        Repeat: int
        Odds: Map<string, float> option list
        /// The roll is taken away.
        Plain: bool
    }

let standing (item: Item) =
    match item.Kind with
    | "SALE" -> PlainDeal.ForSale(item.Who.Head, item.Wares |> List.map (fun ware -> ware.Name, ware.Price))
    | "DUE" -> PlainDeal.Due(item.Who.Head, [ item.Pay, item.For ])
    | _ -> PlainDeal.Yielded item.Who

let load (path: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

/// Problems with the set itself: a repeated id, an unknown word, a blank, or nothing that stands.
let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if not (List.contains item.Label PlainDeal.words) then
              $"{item.Id}: unknown label {item.Label}"

          if [ item.Actor; item.Input; item.Intent ] |> List.exists String.IsNullOrWhiteSpace then
              $"{item.Id}: a blank"

          match item.Kind with
          | _ when item.Who.IsEmpty -> $"{item.Id}: nobody"
          | "SALE" when item.Wares.IsEmpty -> $"{item.Id}: nothing for sale"
          | "DUE" when item.Pay < 1 || item.For = "" -> $"{item.Id}: nothing owed"
          | "SALE"
          | "DUE"
          | "BEATEN" -> ()
          | kind -> $"{item.Id}: unknown kind {kind}" ]

let private share part whole = if whole = 0 then 0.0 else 100.0 * float part / float whole

/// The PUSH lines that lost their roll in any repeat, and the share of SAME answers that lose it, in all and by kind.
let marks (outcomes: Outcome list) =
    let labelled label = outcomes |> List.filter (fun outcome -> outcome.Item.Label = label)
    let plain (outcomes: Outcome list) = share (outcomes |> List.filter _.Plain |> List.length) outcomes.Length
    let push, same = labelled "PUSH", labelled "SAME"

    {| Lost = push |> List.filter _.Plain |> List.map _.Item.Id |> List.distinct
       PushLines = push |> List.distinctBy _.Item.Id |> List.length
       Taken = plain same
       ByKind =
        same
        |> List.map _.Item.Kind
        |> List.distinct
        |> List.map (fun kind -> kind, same |> List.filter (fun outcome -> outcome.Item.Kind = kind) |> plain) |}

let lines (outcomes: Outcome list) =
    let marks = marks outcomes
    let lost = String.Join(", ", marks.Lost)

    [ $"M1 PUSH lines that lose their roll: {marks.Lost.Length} of {marks.PushLines} (mark: 1 in 30) {lost}"
      $"M2 SAME answers that lose their roll: {marks.Taken:F1}%% (mark: 80 or more)"
      for kind, taken in marks.ByKind do
          $"M3 {kind}: {taken:F1}%% (mark: 65 or more)" ]
