// Spike (9 Dec): the quest side question, asked before a CompleteQuest is applied: given the quest's goal and the
// page's beat, is the goal met? (YES / NO; on a confident NO the quest stays open). The Resolver sometimes ends a
// quest early: stories/20261208-223319-smoke page 6 completed "Find out what has been stealing Old Tam's fish"
// although the thief was never seen.
// Cases: quest_cases.json, read by hand from every CompleteQuest in saved stories and dev story runs (one, the smoke
// page above) and in the Resolver labelled runs on the tam-nets fixture (66), plus 20 UpdateQuest pages on items
// labelled no-op:CompleteQuest as negatives. Labels: MET, NOT_MET, UNCLEAR (shown, not scored). The wording below is
// proposed, not shipped; it lives here until a run picks it.
// Prints each case's NO share in both option orders and, per threshold, how many would be demoted (demote = every
// order's NO share reaches the threshold): NOT_MET demoted is right, MET demoted is wrong.
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase1/quest_odds.fsx [dry] [input] [context] [cases.json]
//     dry      load the cases and print counts and sample questions; no model calls
//     input    also show the player's words (the otter-report cases need them; a player's claim may also mislead)
//     context  also show the quest's notes and the two previous pages' summaries
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let dry = arguments |> List.contains "dry"
let withInput = arguments |> List.contains "input"
let withContext = arguments |> List.contains "context"

let casesFile =
    arguments
    |> List.tryFind (fun argument -> argument.EndsWith ".json")
    |> Option.defaultValue (Path.Combine(__SOURCE_DIRECTORY__, "quest_cases.json"))

type Case =
    { Source: string
      Page: int
      Title: string
      Goal: string
      Notes: string list
      Input: string
      Beat: string
      Summary: string
      Previous: string list
      Op: string
      Label: string
      Why: string }

let cases =
    JsonSerializer.Deserialize<Case list>(File.ReadAllText casesFile, JsonSerializerOptions(PropertyNameCaseInsensitive = true))

// ---------- The proposed wording (bare framing, as Prompts.restRule/restQuestion and ownerRule/ownerQuestion) ----------

let questRule =
    "You help run a D&D storybook game. A quest's goal is met only when the story plainly shows it done; clues, signs, guesses and plans are not enough."

let questOrders = [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ]

let questQuestion (case: Case) (order: string list) =
    let options =
        Map
            [ "YES", "what happened plainly achieves the goal"
              "NO", "the goal is not achieved yet, or only in part" ]

    let context =
        [ if withContext && not case.Notes.IsEmpty then
              yield "Progress so far: " + String.Join(" ", case.Notes)
          if withContext && not case.Previous.IsEmpty then
              yield "Earlier: " + String.Join(" ", case.Previous)
          if withInput then
              yield $"The player wrote: {case.Input}" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.Join(
        "\n",
        [ yield $"Quest goal: {case.Goal}"
          yield! context
          yield $"What happened: {case.Beat}"
          yield "Is the quest's goal met?"
          yield! lines
          yield $"Answer with one word: {words}." ]
    )

// ---------- Cases ----------

let isNegative (case: Case) = case.Op.StartsWith "UpdateQuest"
let labels = [ "MET"; "NOT_MET"; "UNCLEAR" ]

let countOf label (group: Case list) =
    group |> List.filter (fun case -> case.Label = label) |> List.length

let describe (name: string) (group: Case list) =
    let parts = labels |> List.map (fun label -> $"{label} {countOf label group}") |> String.concat ", "
    printfn $"{name}: {group.Length} ({parts})"

let shorten (length: int) (text: string) =
    if text.Length <= length then text else text.Substring(0, length - 3) + "..."

let completions, negatives = cases |> List.partition (isNegative >> not)

let variant =
    [ "goal + beat"
      if withInput then "+ player's words"
      if withContext then "+ notes and earlier summaries" ]
    |> String.concat " "

printfn $"{cases.Length} cases from {casesFile}; question: {variant}"
describe "completions (CompleteQuest)" completions
describe "negatives (UpdateQuest, no completion)" negatives

// ---------- Dry run: the questions only ----------

let showQuestion (case: Case) =
    printfn $"{Environment.NewLine}--- {case.Source} p{case.Page} [{case.Label}]"
    printfn $"SYSTEM: {questRule}"

    for order in questOrders do
        printfn $"USER ({String.Join('/', order)}):{Environment.NewLine}{questQuestion case order}"

/// Not a case: another goal shape, only to read the question with (dry mode).
let otherShape =
    { Source = "(illustration only)"
      Page = 0
      Title = "Goblins in the hold"
      Goal = "Drive the goblins out of the hold"
      Notes = [ "Two goblins fled when Hilde broke down the gate." ]
      Input = "Hilde charges the last goblins in the cellar."
      Beat = "Hilde roars down the cellar steps and the three goblins scatter into a crack in the wall, shrieking. The hold is quiet, but scratching still echoes from somewhere below."
      Summary = ""
      Previous = [ "Hilde breaks the gate; two goblins flee into the hold." ]
      Op = "CompleteQuest goblins-in-the-hold: the goblins are gone"
      Label = "UNCLEAR"
      Why = "" }

// ---------- Measuring (model calls) ----------

let measure () =
    use http = new HttpClient()

    /// The NO share of YES + NO in one order (None when no odds came back).
    let noShare (case: Case) (order: string list) =
        let odds, _ =
            (Llm.firstWordOdds http Llm.defaults "questcheck" questRule (questQuestion case order) [ "YES"; "NO" ] CancellationToken.None)
                .Result

        odds
        |> Option.map (fun answers ->
            let get key = answers.TryFind key |> Option.defaultValue 0.0
            get "NO" / max 1e-9 (get "YES" + get "NO"))

    let measured =
        [ for case in cases ->
              let shares = questOrders |> List.map (noShare case)

              let shown =
                  shares |> List.map (Option.map (sprintf "%.2f") >> Option.defaultValue "none") |> String.concat "/"

              let kind = if isNegative case then "update" else "complete"
              printfn $"{case.Label,-8} {kind,-8} NO {shown} | {shorten 70 case.Input} | {shorten 90 case.Beat}"
              // No odds in an order: never demote.
              case, shares |> List.map (Option.defaultValue 0.0) |> List.min ]

    let thresholds = [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ]

    let demoted threshold (group: (Case * float) list) label =
        let ofLabel = group |> List.filter (fun (case, _) -> case.Label = label)
        let count = ofLabel |> List.filter (fun (_, share) -> share >= threshold) |> List.length
        $"{count}/{ofLabel.Length}"

    let table (name: string) (group: (Case * float) list) =
        printfn $"{Environment.NewLine}{name} (demoted = NO share >= threshold in every order):"

        for threshold in thresholds do
            printfn
                $"""  threshold {threshold:F2}: NOT_MET demoted (right) {demoted threshold group "NOT_MET"}, MET demoted (wrong) {demoted threshold group "MET"}, UNCLEAR demoted {demoted threshold group "UNCLEAR"}"""

    let completionsMeasured = measured |> List.filter (fst >> isNegative >> not)
    table "completions" completionsMeasured
    table "completions not from confirmation-set runs (main-set runs and the story)" (completionsMeasured |> List.filter (fun (case, _) -> not (case.Source.Contains "confirm")))
    table "completions, confirmation-set runs only" (completionsMeasured |> List.filter (fun (case, _) -> case.Source.Contains "confirm"))
    table "negatives (should all be NOT_MET, demoted)" (measured |> List.filter (fst >> isNegative))

    // Repeats of one input are not independent: the same counts per input (one line each).
    let shownThresholds = thresholds |> List.map (sprintf "%.2f") |> String.concat "/"
    printfn $"{Environment.NewLine}by input (demoted at {shownThresholds}):"

    for (input, kind), group in measured |> List.groupBy (fun (case, _) -> case.Input, (if isNegative case then "update" else "complete")) do
        let byLabel label =
            let ofLabel = group |> List.filter (fun (case, _) -> case.Label = label)

            if ofLabel.IsEmpty then
                None
            else
                let counts =
                    thresholds
                    |> List.map (fun threshold -> ofLabel |> List.filter (fun (_, share) -> share >= threshold) |> List.length |> string)
                    |> String.concat "/"

                Some $"{label} {counts} of {ofLabel.Length}"

        let parts = labels |> List.choose byLabel |> String.concat "; "
        printfn $"  {kind,-8} {shorten 60 input} | {parts}"

if dry then
    cases |> List.tryHead |> Option.iter showQuestion
    showQuestion otherShape
    printfn $"{Environment.NewLine}dry run: no model calls"
else
    measure ()
