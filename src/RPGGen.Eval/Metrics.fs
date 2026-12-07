/// Story metrics (docs/evals.md), computed by code from a played story's pages.
module RPGGen.Eval.Metrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type StoryMetrics =
    { Pages: int // turns played (excluding the opening)
      TurnFailures: int
      TransportRetries: int
      InvariantViolations: string list
      OpsRequested: int
      OpsRejected: int
      FirstOpsRequested: int // first attempts, including the ones a repair replaced
      FirstOpsRejected: int
      RepairPages: int
      Actions: int
      RollingActions: int
      Checks: int
      ChecksPassed: int
      Dcs: int list
      GameWordPages: int
      LengthOkPages: int
      Words: int list
      EchoRates: float list
      UnknownNamePages: int
      UnknownNames: string list
      Timings: Map<string, float list> }

let private gameWords =
    Regex(
        @"\bDC\s*\d|\bHP\b|\bhit points?\b|\bsaving throw|\bd20\b|\b\d+\s+(points? of\s+)?damage\b|\barmou?r class\b|\blevel\s+\d|\bnatural (1|20|one|twenty)\b",
        RegexOptions.IgnoreCase
    )

let private stop =
    set [ "the"; "a"; "an"; "and"; "of"; "to"; "in"; "on"; "at"; "her"; "his"; "their"; "it"; "as"; "with"; "was"; "is"; "for"; "from"; "into"; "that"; "they"; "she"; "he"; "by"; "but"; "had"; "were" ]

let private words (s: string) =
    Regex.Matches(s.ToLowerInvariant(), @"[a-z']+") |> Seq.map _.Value |> Seq.toArray

let private fourGrams (s: string) =
    words s
    |> Array.windowed 4
    |> Array.filter (Array.exists (stop.Contains >> not))
    |> Array.map (String.concat " ")
    |> Set.ofArray

/// Share of this page's 4-word phrases already used in the previous `window` pages.
let echoRate (previous: string list) (text: string) =
    let mine = fourGrams text
    if mine.IsEmpty then 0.0
    else
        let seen = previous |> List.map fourGrams |> Set.unionMany
        float (Set.intersect mine seen).Count / float mine.Count

let private allow =
    set [ "I"; "Monday"; "Tuesday"; "Wednesday"; "Thursday"; "Friday"; "Saturday"; "Sunday"; "God"; "Gods"; "Lord"; "Lady"; "Sir"; "Mister" ]

/// Capitalised words not at a sentence start and not found anywhere in the state slice: invented names.
let unknownNames (sliceText: string) (text: string) =
    let known = sliceText.ToLowerInvariant()

    // Not after a sentence end, an opening quote or a line break: those capitals are ordinary.
    Regex.Matches(text, @"(?<![.!?]\s)(?<![.!?][""”’]\s)(?<![""“‘'\n—-])(?<![""“‘']\s)(?<!^)\b[A-Z][a-z]{2,}\b")
    |> Seq.map _.Value
    |> Seq.filter (fun w -> not (allow.Contains w) && not (known.Contains(w.ToLowerInvariant())))
    |> Seq.distinct
    |> Seq.toList

let private isRoll (a: PlannedAction) =
    match a.Kind with
    | Check _
    | Contest _
    | Attack _ -> true
    | _ -> false

let ofStory (pages: Page list) (turnFailures: int) (retries: int) =
    let turns = pages |> List.filter (fun p -> p.Number > 0)

    let worlds =
        pages |> List.scan (fun w p -> Evolve.fold w p.Events) Evolve.empty |> List.tail

    let violations =
        List.pairwise worlds
        |> List.collect (fun (a, b) -> Invariants.check a b)
        |> List.distinct

    let narrations = pages |> List.map _.Narration

    let echo =
        [ for i in 1 .. pages.Length - 1 do
              let previous = narrations |> List.take i |> List.rev |> List.truncate 8
              echoRate previous narrations[i] ]

    let unknown =
        [ for i in 1 .. pages.Length - 1 do
              // The state the narrator saw: after this page's events, plus the player's own words.
              let slice = Prompts.stateSlice worlds[i] [] + " " + pages[i].Input
              unknownNames slice narrations[i] ]

    let checks =
        turns
        |> List.collect _.Rolls
        |> List.choose (function
            | Checked(_, _, dc, _, ok) -> Some(dc, ok)
            | _ -> None)

    let wordCounts = turns |> List.map (fun p -> (words p.Narration).Length)

    { Pages = turns.Length
      TurnFailures = turnFailures
      TransportRetries = retries
      InvariantViolations = violations
      OpsRequested = turns |> List.sumBy _.Requested.Length
      OpsRejected = turns |> List.sumBy _.Rejected.Length
      FirstOpsRequested = turns |> List.sumBy (fun p -> p.FirstOps |> Option.map List.length |> Option.defaultValue p.Requested.Length)
      FirstOpsRejected = turns |> List.sumBy (fun p -> p.FirstRejected |> Option.map List.length |> Option.defaultValue p.Rejected.Length)
      RepairPages = turns |> List.filter _.Repaired |> List.length
      Actions = turns |> List.sumBy _.Actions.Length
      RollingActions = turns |> List.sumBy (fun p -> p.Actions |> List.filter isRoll |> List.length)
      Checks = checks.Length
      ChecksPassed = checks |> List.filter snd |> List.length
      Dcs = checks |> List.map fst
      GameWordPages = turns |> List.filter (fun p -> gameWords.IsMatch p.Narration) |> List.length
      LengthOkPages = wordCounts |> List.filter (fun n -> n >= 90 && n <= 160) |> List.length
      Words = wordCounts
      EchoRates = echo
      UnknownNamePages = unknown |> List.filter (List.isEmpty >> not) |> List.length
      UnknownNames = unknown |> List.concat |> List.distinct
      Timings =
        turns
        |> List.collect (fun p -> p.Timings |> Map.toList)
        |> List.groupBy fst
        |> List.map (fun (k, xs) -> k, xs |> List.map snd)
        |> Map.ofList }
