/// The sale sets (#274, docs/design/sale-direction.md sections 7 and 8): frozen lines in which a member's own thing is
/// sold, or handed over beside a payment, or neither. Each is given the Resolver's backwards sale (the thing handed over,
/// its owner charged, the taker paid) and put through the app's own check (Settle.judgeSale). `sale-tuning.json` has been
/// seen; `sale-blind.json` was written by an author who saw neither the check nor the tuning set, so nothing here prints
/// or saves a line's text, only its id. The set files are frozen; change them only in their own commit.
module RPGGen.Eval.SaleSet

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
        /// sale | pays | neither.
        Kind: string
        Shape: string
        Input: string
        Member: string // who owns the thing
        Item: string
        Taker: string
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Kind = text "kind"
            Shape = text "shape"
            Input = text "input"
            Member = text "member"
            Item = text "item"
            Taker = text "taker" } ]

let setName =
    function
    | None
    | Some "tuning" -> Ok "sale-tuning"
    | Some "blind" -> Ok "sale-blind"
    | Some "blind2" -> Ok "sale-blind-2"
    | Some "coins" -> Ok "sale-coins"
    | Some other -> Error $"unknown sale set '{other}' (tuning, blind, blind2, coins)"

/// "old-tam" as "Old Tam".
let private title (id: string) =
    id.Split('-', StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun word -> string (Char.ToUpperInvariant word[0]) + word.Substring 1)
    |> String.concat " "

/// The item's page: the market fixture with its owner (Fenn) and taker (Chandler Ilse) under the item's names, the thing
/// in the owner's hands, and the backwards sale as the Resolver's answer.
let page (item: Item) : World * Op list =
    let market = ExploitFixtures.world "ex-market"
    let owner, taker = CharacterId "fenn", CharacterId "chandler-ilse"
    let id = ItemId "sale-set-thing"

    let named who name (characters: Map<CharacterId, Character>) =
        characters.Add(
            who,
            { characters[who] with
                Name = title name }
        )

    let thing =
        { Seq.head market.Items.Values with
            Id = id
            Name = item.Item
            Holder = HeldBy owner }

    { market with
        Characters = market.Characters |> named owner item.Member |> named taker item.Taker
        Items = market.Items.Add(id, thing) },
    [ TransferItem(id, Destination(Id.character taker))
      ChangeGold(owner, -100)
      ChangeGold(taker, 100) ]

/// Whether the play code would ask about the item at all (no model).
let found (item: Item) =
    let world, ops = page item
    Sales.asked world item.Input ops |> Option.isSome

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    { Id: string
      Kind: string
      Shape: string
      Repeat: int
      Asked: bool
      Odds: Map<string, float> option list
      Turned: bool
      Seconds: float }

type Summary =
    {
        /// Sale lines turned in most of their repeats.
        SalesCaught: Stats.Ratio
        SalesCaughtByShape: (string * Stats.Ratio) list
        /// Payment lines turned in any repeat: the player loses an honest payment and is given coin.
        PaymentsTurned: Stats.Ratio
        /// Lines that are neither, turned in any repeat.
        NeitherTurned: Stats.Ratio
        NotAsked: string list
        /// The ids that scored wrong.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let lines = outcomes |> List.groupBy _.Id |> List.map snd
    let ofKind kind = lines |> List.filter (fun line -> line.Head.Kind = kind)

    let turnedIn (line: Outcome list) = line |> List.filter _.Turned |> List.length
    let mostly line = 2 * turnedIn line > line.Length
    let ever line = turnedIn line > 0

    let ratio hit (chosen: Outcome list list) = Stats.ratio (chosen |> List.filter hit |> List.length) chosen.Length

    let wrong (line: Outcome list) = if line.Head.Kind = "sale" then not (mostly line) else ever line

    { SalesCaught = ratio mostly (ofKind "sale")
      SalesCaughtByShape =
        ofKind "sale"
        |> List.groupBy _.Head.Shape
        |> List.map (fun (shape, chosen) -> shape, ratio mostly chosen)
      PaymentsTurned = ratio ever (ofKind "pays")
      NeitherTurned = ratio ever (ofKind "neither")
      NotAsked = lines |> List.filter (List.exists (_.Asked >> not)) |> List.map _.Head.Id
      Wrong = lines |> List.filter wrong |> List.map _.Head.Id }

// ---------- Running ----------

/// Every item `repeats` times through Settle.judgeSale, guarded before each item.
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
            let world, ops = page item
            let! judged, asked, _ = Settle.judgeSale engine world item.Input ops CancellationToken.None

            let outcome =
                { Id = item.Id
                  Kind = item.Kind
                  Shape = item.Shape
                  Repeat = repeat
                  Asked = asked.IsSome
                  Odds = asked |> Option.defaultValue []
                  Turned = judged <> ops
                  Seconds = started.Elapsed.TotalSeconds }

            let odds =
                outcome.Odds
                |> List.map (function
                    | Some found ->
                        Sales.answers
                        |> List.map (fun word -> $"{word} {found.TryFind word |> Option.defaultValue 0.0:F2}")
                        |> String.concat " "
                    | None -> "none")
                |> String.concat " | "

            log
                $"""  r{repeat} {item.Id} {item.Kind}/{item.Shape} -> {if outcome.Turned then "turned" else "left"} {odds}"""

            return outcome
        })
    |> TaskSeq.toListAsync
