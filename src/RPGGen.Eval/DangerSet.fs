/// The danger questions' sets (#286, docs/design/dangers.md section 6), asked through the code play uses (`DangerStep`):
/// does a filled clock bring a foe on the party, did a page show a foe threatening them, did they leave a warned
/// danger unanswered. `tune` was used to word the questions; `gate` was written and labelled blind.
module RPGGen.Eval.DangerSet

open System.IO
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// A filled clock. `Foe`: it brings a creature or people on the party, where they are.
type ClockItem =
    { Id: string
      Name: string
      Steps: string list
      Place: string
      PlaceText: string
      LastPage: string
      Foe: bool }

/// A page of a saved eval story and a Hostile foe of its world. `Threatens`: the page shows it threatening the party.
type ThreatItem =
    { Id: string
      Story: string
      Page: int
      Foe: string
      Concept: string
      Beat: string
      Narration: string
      Threatens: bool }

/// A page after a warning. `Answered`: the party dealt with the foe or got away.
type AnswerItem =
    { Id: string
      Foe: string
      Kind: string
      Input: string
      Beat: string
      Answered: bool }

type Set =
    { Clocks: ClockItem list
      Threats: ThreatItem list
      Answers: AnswerItem list }

let load (folder: string) (set: string) : Set =
    let read name =
        let path = Path.Combine(folder, $"{name}-{set}.json")

        match Json.deserialize<'item list>(File.ReadAllText path) with
        | Ok items -> items
        | Error error -> failwith $"{path}: {error}"

    { Clocks = read "clocks"
      Threats = read "threats"
      Answers = read "answers" }

/// Anyone at all, to carry an item's name and concept into the questions.
let private someone =
    match Setup.opening Samples.compass with
    | Ok events -> (Evolve.fold Evolve.empty events).Characters.Values |> Seq.head
    | Error errors -> failwithf "the compass opening: %A" errors

let private called name concept =
    { someone with
        Name = name
        Concept = concept }

/// One item as asked: `Want` is the answer that sets a danger moving (a foe comes, a threat was shown, the party left
/// it unanswered), so a yes that should be a no is always the costly side.
type Asked =
    { Part: string
      Id: string
      Want: bool
      Ask: DangerStep.Calls -> Task<bool> }

let asked (set: Set) : Asked list =
    [ for item in set.Clocks ->
          { Part = "clock"
            Id = item.Id
            Want = item.Foe
            Ask = fun calls -> DangerStep.brings calls item.Name item.Steps item.Place item.PlaceText item.LastPage }
      for item in set.Threats ->
          { Part = "threat"
            Id = item.Id
            Want = item.Threatens
            Ask =
              fun calls ->
                  Dangers.Threatens(called item.Foe item.Concept, true)
                  |> DangerStep.sure calls "" item.Beat item.Narration }
      for item in set.Answers ->
          { Part = "answer"
            Id = item.Id
            Want = not item.Answered
            Ask = fun calls -> Dangers.Answered(called item.Foe "") |> DangerStep.sure calls item.Input item.Beat "" } ]

type Outcome =
    {
        Part: string
        Id: string
        Repeat: int
        Want: bool
        Said: bool
        /// Each question asked and its odds in each order.
        Odds: (string * Map<string, float> option list) list
    }

/// Every item `repeats` times, in order. `odds` asks one question in both orders; `record` is given each outcome.
let run
    (odds: string -> string -> (string list -> string) -> Task<Map<string, float> option list>)
    (items: Asked list)
    (repeats: int)
    (record: Outcome -> unit)
    =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            let seen = System.Collections.Concurrent.ConcurrentQueue<string * Map<string, float> option list>()

            let calls: DangerStep.Calls =
                { Ask =
                    fun accepted agent rule question ->
                        task {
                            let! found = odds agent rule question
                            seen.Enqueue(agent, found)
                            return accepted found
                        }
                  Foe = fun _ _ -> Task.FromResult(Error "not asked here") }

            let! said = item.Ask calls

            let outcome =
                { Part = item.Part
                  Id = item.Id
                  Repeat = repeat
                  Want = item.Want
                  Said = said
                  Odds = List.ofSeq seen }

            record outcome
            return outcome
        })
    |> TaskSeq.toListAsync

/// One mark: for a part, the items that should be yes and were, or should be no and were yes (by majority).
type Mark =
    { Name: string
      Found: Stats.Ratio
      Passed: bool
      Misses: string list }

/// The design's marks for part A: each question says a wrong yes at most once, and a right yes at least 12 times in 15.
let marks (outcomes: Outcome list) : Mark list =
    let verdicts =
        outcomes
        |> List.groupBy (fun outcome -> outcome.Part, outcome.Id)
        |> List.map (fun ((part, id), group) ->
            let yes = group |> List.filter _.Said |> List.length
            part, id, group.Head.Want, 2 * yes > group.Length)

    [ for part, group in verdicts |> List.groupBy (fun (part, _, _, _) -> part) do
          let wanted, unwanted = group |> List.partition (fun (_, _, want, _) -> want)
          let said, missed = wanted |> List.partition (fun (_, _, _, said) -> said)
          let wrong = unwanted |> List.filter (fun (_, _, _, said) -> said)
          let ids = List.map (fun (_, id, _, _) -> id)

          { Name = $"{part}: a wrong yes, at most 1"
            Found = Stats.ratio wrong.Length unwanted.Length
            Passed = not unwanted.IsEmpty && wrong.Length <= 1
            Misses = ids wrong }

          { Name = $"{part}: a right yes, at least 12 in 15"
            Found = Stats.ratio said.Length wanted.Length
            Passed = not wanted.IsEmpty && 15 * said.Length >= 12 * wanted.Length
            Misses = ids missed } ]
