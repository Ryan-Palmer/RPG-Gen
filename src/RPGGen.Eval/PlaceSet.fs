/// The place sets (#349, docs/design/map.md section 9): is each saved place's kind told as a reader would? The items come from
/// eval runs, never from anybody's own stories. Ids and kinds only are printed. The set files are frozen.
module RPGGen.Eval.PlaceSet

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        Name: string
        Description: string
        /// The places its ways led to when it was made: name and description.
        Near: (string * string) list
        /// The kinds a reader accepts, the best first.
        Kinds: PlaceKind list
        /// The blind set's first key, by a reader who did not see `Near`: reported beside the new one, which decides.
        KindsBefore: PlaceKind list option
    }

/// The sets name a kind by its case, so that a change of the question's answer words leaves the files alone.
let private kindNamed =
    PlacePrompts.kindOf
    |> Map.toList
    |> List.map (fun (_, kind) -> (string kind).ToUpperInvariant(), kind)
    |> Map.ofList

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    let kinds (words: JsonElement) = [ for word in words.EnumerateArray() -> kindNamed[string (word.GetString())] ]

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = string (entry.GetProperty(name).GetString())

          { Id = text "id"
            Name = text "name"
            Description = text "description"
            Near =
              [ for near in entry.GetProperty("near").EnumerateArray() ->
                    string (near.GetProperty("name").GetString()), string (near.GetProperty("description").GetString()) ]
            Kinds = kinds (entry.GetProperty "kinds")
            KindsBefore =
              match entry.TryGetProperty "kindsBefore" with
              | true, words -> Some(kinds words)
              | _ -> None } ]

let setName =
    function
    | None -> Ok "kinds"
    | Some "blind" -> Ok "kinds-blind"
    | Some other -> Error $"unknown place set '{other}' (use blind, or no --set for the tuning set)"

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

type Outcome =
    {
        Id: string
        Repeat: int
        Wanted: PlaceKind list
        /// None: a call failed.
        Said: PlaceKind option
        Odds: Map<string, float> option list
    }

/// The map would draw something else than a reader accepts. Other draws the plain mark, so it is never wrong, only plain.
let wrong (outcome: Outcome) =
    outcome.Said
    |> Option.exists (fun kind -> not kind.IsOther && not (List.contains kind outcome.Wanted))

/// The map would draw what a reader accepts; for a thing that is no place, the plain mark is right.
let right (outcome: Outcome) = outcome.Said |> Option.exists (fun kind -> List.contains kind outcome.Wanted)

/// Drawn under the ground when it is not, or above it when it is under.
let underWrong (outcome: Outcome) =
    wrong outcome && (outcome.Said = Some PlaceKind.Under || outcome.Wanted = [ PlaceKind.Under ])

type Mark =
    { Name: string
      Found: string
      Passed: bool }

/// K1 to K3, each on the worst repeat.
let marks (outcomes: Outcome list) =
    let repeats = outcomes |> List.groupBy _.Repeat |> List.map snd
    let worst pick holds = repeats |> List.map (List.filter holds >> List.length) |> pick
    let places = outcomes |> List.map _.Id |> List.distinct |> List.length
    let right, wrong, under = worst List.min right, worst List.max wrong, worst List.max underWrong

    [ { Name = "K1: right, at least 80%"
        Found = $"{right} of {places}"
        Passed = 100 * right >= 80 * places }
      { Name = "K2: drawn wrong, at most 6%"
        Found = $"{wrong} of {places}"
        Passed = 100 * wrong <= 6 * places }
      { Name = "K3: under the ground against above it, at most 1"
        Found = string under
        Passed = under <= 1 } ]

/// The question for one item and for each place next to it, then the rules of play.
let ask (engine: Shared.Engine) (repeat: int) (item: Item) =
    task {
        let ask agent rule question words =
            task {
                let! odds, _ = Shared.askOdds engine agent rule question words CancellationToken.None
                return odds
            }

        let! odds = PlaceStep.askKind ask item.Name item.Description

        let! ways =
            item.Near
            |> Shared.inOrder (fun (name, description) ->
                task {
                    let! odds = PlaceStep.askKind ask name description
                    return PlaceStep.kind odds
                })

        return
            { Id = item.Id
              Repeat = repeat
              Wanted = item.Kinds
              Said = PlaceStep.kind odds |> Option.map (PlaceStep.settle ways)
              Odds = odds }
    }
