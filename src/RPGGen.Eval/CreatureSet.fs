/// The creature questions' sets (#406, docs/design/more-creatures.md section 7), asked through the code play uses
/// (`CreatureStep.creature`). `tune` was used to word the questions; `blind` is run once, with the wording frozen.
module RPGGen.Eval.CreatureSet

open System.IO
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        /// served: today's block is right. lacking: it is not, and one of the 59 is. none: fits none of them. person.
        /// likeness: written, a person a hasty reader could take for a monster. reach: written, for creatures no saved
        /// story shows.
        Group: string
        Name: string
        Concept: string
        Look: string
        /// The creatures (`Creatures.all`) two blind readers took it for; empty: none.
        Want: string list
        /// The block it got in its story.
        Today: string
    }

let load (folder: string) (set: string) : Item list =
    let path = Path.Combine(folder, $"{set}.json")

    match Json.deserialize<Item list>(File.ReadAllText path) with
    | Ok items -> items
    | Error error -> failwith $"{path}: {error}"

type Outcome =
    {
        Item: Item
        Repeat: int
        /// The creature it was taken for; None: the Resolver's block stays.
        Said: string option
        /// Each question with its odds, in order.
        Odds: (string * Map<string, float> option) list
        Seconds: float
    }

/// Every item `repeats` times, in order. `odds` asks one question in one order and says how long it took.
let run
    (odds: string -> string -> string -> string list -> Task<Map<string, float> option * float>)
    (items: Item list)
    (repeats: int)
    (record: Outcome -> unit)
    =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            let ask: CreatureStep.Ask<string * Map<string, float> option * float> =
                fun agent rule question answers ->
                    task {
                        let! found, seconds = odds agent rule question answers
                        return found, (agent, found, seconds)
                    }

            let! found, calls = CreatureStep.creature ask item.Name item.Concept item.Look

            let outcome =
                { Item = item
                  Repeat = repeat
                  Said = found |> Option.map _.Word
                  Odds = calls |> List.map (fun (agent, found, _) -> agent, found)
                  Seconds = calls |> List.sumBy (fun (_, _, seconds) -> seconds) }

            record outcome
            return outcome
        })
    |> TaskSeq.toListAsync

type Mark =
    {
        Name: string
        Found: Stats.Ratio
        Passed: bool
        /// The items that missed, each with what it was taken for.
        Misses: string list
    }

/// What most repeats said; None when no answer has more than half.
let private majority (group: Outcome list) =
    group
    |> List.countBy _.Said
    |> List.tryFind (fun (_, count) -> 2 * count > group.Length)
    |> Option.bind fst

/// The design's marks C1, C2, C3 and C6, and the written creatures, each on what most repeats said; C6 fails on a
/// creature in any repeat. An item keeps today's block when nothing is said, so C0 first: every question had its odds, or
/// silence would pass for care.
let marks (outcomes: Outcome list) : Mark list =
    let verdicts = outcomes |> List.groupBy _.Item |> List.map (fun (item, group) -> item, majority group)

    let mark name percent groups right =
        let within = verdicts |> List.filter (fun (item, _) -> List.contains item.Group groups)
        let hits, misses = within |> List.partition right

        { Name = name
          Found = Stats.ratio hits.Length within.Length
          Passed = not within.IsEmpty && 100 * hits.Length >= percent * within.Length
          Misses =
            misses
            |> List.map (fun (item, said) ->
                $"""{item.Id} {item.Name}: {defaultArg said "-"}, not {String.concat "/" item.Want}""") }

    let unread =
        outcomes
        |> List.filter (fun outcome -> outcome.Odds.IsEmpty || outcome.Odds |> List.exists (snd >> _.IsNone))

    let everTaken =
        outcomes
        |> List.choose (fun outcome -> outcome.Said |> Option.map (fun _ -> outcome.Item.Id))
        |> Set.ofList

    let wanted (item: Item, said: string option) = said |> Option.exists (fun word -> List.contains word item.Want)
    let kept (_, said: string option) = said.IsNone

    [ { Name = "C0 answers without odds, none"
        Found = Stats.ratio unread.Length outcomes.Length
        Passed = not outcomes.IsEmpty && unread.IsEmpty
        Misses = unread |> List.map _.Item.Id |> List.distinct }
      mark "C1 a right block" 85 [ "served"; "lacking" ] (fun verdict ->
          wanted verdict || (fst verdict).Group = "served" && kept verdict)
      mark "C2 well served today, still right" 95 [ "served" ] (fun verdict -> wanted verdict || kept verdict)
      mark "C3 fits none, left alone" 80 [ "none" ] (fun verdict -> wanted verdict || kept verdict)
      mark "C6 a person, no creature's block" 100 [ "person"; "likeness" ] (fun (item, _) ->
          not (everTaken.Contains item.Id))
      mark "C7 written creatures" 85 [ "reach" ] wanted ]

/// The middle time for one creature that is not a person, in seconds (C5).
let middleSeconds (outcomes: Outcome list) =
    outcomes
    |> List.filter (fun outcome -> outcome.Item.Group <> "person" && outcome.Item.Group <> "likeness")
    |> List.map _.Seconds
    |> List.sort
    |> fun seconds -> if seconds.IsEmpty then 0.0 else seconds[seconds.Length / 2]
