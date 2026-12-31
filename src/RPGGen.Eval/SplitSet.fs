/// The split sets (docs/design/split-purse.md): a player's line beside a purse, labelled with whether its coin is shared out now. Put through
/// the app's own question and rule (`SplitStep.ask`, `SplitPurse.payout`). Ids and answers only are printed, never a line's text.
/// The blind set is frozen.
module RPGGen.Eval.SplitSet

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        Party: string list
        Purse: string
        Description: string
        /// The hero who has it; "" when it lies there.
        Holder: string
        Input: string
        Label: string
    }

let setName =
    function
    | None -> Ok "tune"
    | Some("blind" | "blind-2" as set) -> Ok set
    | Some other -> Error $"unknown split set '{other}' (use blind or blind-2, or no --set for the tuning set)"

let load (path: string) : Item list =
    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

let purseId = ItemId "purse"

/// The party of the line on the sample's beach, with the purse. Its worth is odd, so that something is over.
let world (item: Item) =
    let start =
        Setup.opening Samples.compass
        |> Result.defaultWith (failwithf "opening: %A")
        |> Evolve.fold Evolve.empty

    let hero = start.Characters[start.Party.Head]
    let id (name: string) = CharacterId(name.ToLowerInvariant())

    let heroes = item.Party |> List.map (fun name -> { hero with Id = id name; Name = name })

    let holder = if item.Holder = "" then InLocation start.PartyLocation else HeldBy(id item.Holder)

    Evolve.fold
        { start with
            Party = heroes |> List.map _.Id
            Characters = heroes |> List.map (fun hero -> hero.Id, hero) |> Map.ofList }
        [ ItemCreated
              { Id = purseId
                Name = item.Purse
                Kind = Treasure 31
                Description = item.Description
                Holder = holder
                Quantity = 1
                Tags = Set.empty } ]

/// Whether play asks about the line: its purse is told to be of coin.
let isAsked (item: Item) = (SplitPurse.asked (world item) item.Input []).IsSome

/// Problems with the set itself: a repeated id, an unknown label, a blank, a holder who is no hero.
let problems (items: Item list) =
    [ for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: used {count} times"
      for item in items do
          if not (List.contains item.Label [ "EVERY"; "ONE"; "NO" ]) then
              $"{item.Id}: unknown label {item.Label}"

          if [ item.Purse; item.Input ] |> List.exists String.IsNullOrWhiteSpace then
              $"{item.Id}: a blank"

          if item.Party.Length < 2 then
              $"{item.Id}: a party of {item.Party.Length}"

          if item.Holder <> "" && not (List.contains item.Holder item.Party) then
              $"{item.Id}: the holder is no hero" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Label: string
        Repeat: int
        Odds: Map<string, float> option list
        /// What code pays: EVERY, ONE, or NO for nothing.
        Paid: string
    }

/// What the pay-out comes to.
let paid (payout: SplitPurse.Payout option) (answer: string option) =
    if payout.IsSome then Option.defaultValue "NO" answer else "NO"

type Summary =
    {
        /// Mark 1: lines paid in any of their answers though the label is NO, or paid the other way.
        Wrong: string list
        /// Marks 2 and 3: EVERY and ONE lines paid so in most of their answers.
        Every: Stats.Ratio
        One: Stats.Ratio
        Missed: string list
    }

let summarise (outcomes: Outcome list) =
    let lines = outcomes |> List.groupBy _.Id
    let labelOf (answers: Outcome list) = answers.Head.Label

    let isRight (answers: Outcome list) =
        2 * (answers |> List.filter (fun answer -> answer.Paid = answer.Label)).Length > answers.Length

    let ratio label =
        let those = lines |> List.map snd |> List.filter (labelOf >> (=) label)
        Stats.ratio (those |> List.filter isRight).Length those.Length

    let ids choose = lines |> List.filter (snd >> choose) |> List.map fst

    { Wrong = ids (List.exists (fun answer -> answer.Paid <> "NO" && answer.Paid <> answer.Label))
      Every = ratio "EVERY"
      One = ratio "ONE"
      Missed = ids (fun answers -> labelOf answers <> "NO" && not (isRight answers)) }
