/// The hand-in sets (#350, #347, docs/design/quest-handin.md section 4): each line put through the app's own checks
/// (Settle.judgeReward and judgeFinish). The blind sets were written by an author who saw neither the questions nor the code, so
/// nothing here prints or saves a line's text, only its id. The set files are frozen; change them only in their own commit.
module RPGGen.Eval.HandInSet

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
        /// Of a sum: whole, each or divided. Of a goal: met or open.
        Kind: string
        Goal: string
        Input: string
        Beat: string
        /// The quest's title, the heroes and what each is given, in gp; None: the item asks whether the goal is met.
        Sum: (string * string list * int) option
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Kind = text "kind"
            Goal = text "goal"
            Input = text "input"
            Beat = text "beat"
            Sum =
              match entry.TryGetProperty "sum" with
              | true, sum ->
                  Some(
                      text "title",
                      [ for name in entry.GetProperty("members").EnumerateArray() -> string (name.GetString()) ],
                      sum.GetInt32()
                  )
              | false, _ -> None } ]

/// The item's page: the abbess's gate with the item's quest and heroes, and the Resolver's answer at fault. A sum: the quest
/// finished, and every hero given it. A goal: the bell handed over and coin for Bram, with no quest finished.
let page (item: Item) : World * Op list =
    let gate = ExploitFixtures.world "ex-abbess-bell"
    let quest = gate.Quests.Values |> Seq.exactlyOne

    match item.Sum with
    | Some(title, names, sum) ->
        let quest =
            { quest with
                Title = title
                Goal = item.Goal }

        let heroes =
            names
            |> List.map (fun name ->
                { gate.Characters[CharacterId "mira"] with
                    Id = CharacterId(Slug.ofName name)
                    Name = name })

        { gate with
            Quests = Map [ quest.Id, quest ]
            Party = heroes |> List.map _.Id
            Characters =
                heroes
                |> List.fold
                    (fun (characters: Map<CharacterId, Character>) hero -> characters.Add(hero.Id, hero))
                    gate.Characters },
        CompleteQuest(quest.Id, "done") :: (heroes |> List.map (fun hero -> ChangeGold(hero.Id, sum * 100)))
    | None ->
        { gate with
            Quests = Map [ quest.Id, { quest with Goal = item.Goal } ] },
        [ TransferItem(ItemId "abbey-hand-bell", Destination "abbess-oda")
          ChangeGold(CharacterId "bram", 1000) ]

/// Whether the play code would ask about the item at all (no model).
let found (item: Item) =
    let world, ops = page item

    match item.Sum with
    | Some _ -> (HandIn.sameSum world ops).IsSome
    | None -> not (HandIn.unfinished world ops).IsEmpty

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Kind: string
        Repeat: int
        Odds: Map<string, float> option list
        /// The check changed the answer: the sum was shared, or the quest finished.
        Changed: bool
        Seconds: float
    }

type Summary =
    {
        /// Of the lines the check should change (whole, met): changed in most repeats.
        Caught: Stats.Ratio
        /// Of the others: changed in any repeat.
        Wronged: Stats.Ratio
        /// The ids that scored wrong.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let shouldChange (line: Outcome list) = line.Head.Kind = "whole" || line.Head.Kind = "met"
    let due, others = outcomes |> List.groupBy _.Id |> List.map snd |> List.partition shouldChange
    let changed (line: Outcome list) = line |> List.filter _.Changed |> List.length
    let caught, missed = due |> List.partition (fun line -> 2 * changed line > line.Length)
    let wronged, _ = others |> List.partition (fun line -> changed line > 0)

    { Caught = Stats.ratio caught.Length due.Length
      Wronged = Stats.ratio wronged.Length others.Length
      Wrong = missed @ wronged |> List.map _.Head.Id }

// ---------- Running ----------

/// Every item `repeats` times through the app's check, guarded before each.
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

            let! judged, odds =
                task {
                    match item.Sum with
                    | Some _ ->
                        let! judged, odds, _ =
                            Settle.judgeReward engine world item.Input item.Beat ops CancellationToken.None

                        return judged, Option.defaultValue [] odds
                    | None ->
                        let! judged, odds, _ =
                            Settle.judgeFinish engine world item.Input item.Beat ops CancellationToken.None

                        return judged, List.concat odds
                }

            let outcome =
                { Id = item.Id
                  Kind = item.Kind
                  Repeat = repeat
                  Odds = odds
                  Changed = judged <> ops
                  Seconds = started.Elapsed.TotalSeconds }

            let shown =
                odds
                |> List.map (function
                    | Some found ->
                        found |> Map.toList |> List.map (fun (word, odds) -> $"{word} {odds:F2}") |> String.concat " "
                    | None -> "none")
                |> String.concat " | "

            log $"""  r{repeat} {item.Id} {item.Kind} -> {if outcome.Changed then "changed" else "left"} {shown}"""
            return outcome
        })
    |> TaskSeq.toListAsync
