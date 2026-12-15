// Spike (15 Dec, #201 / #30): the stale check. A scene question that the plotter drafted straight after a page is
// stale when that page already settled it (Pip's fall, asked about again after the page on which he fell). The check
// is YES or NO from the first word's odds in two option orders; a draft is dropped when YES reaches the threshold in
// both (Notebook.stale). This script measures the app's own question (Prompts.staleRule, Prompts.staleQuestion).
// Cases: notebook_stale_scene_cases.json, 130 drafted scene questions from the round 3 and round 4 notebook runs,
// each with the page it was drafted after, labelled stale or open by two fresh readers who agree
// (notebook_stale_scene_labels_20261215.txt), frozen before any wording was tried. Halves: tune (4 stale, 62 open)
// and confirm (3 stale, 61 open).
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase6/notebook_stale_scene.fsx [dry] [confirm] [scene]
//     dry      print the counts and one question in both orders; no model calls
//     confirm  the confirm half (default: the tune half)
//     scene    the scene check's own words asked about the draft (Prompts.sceneRule, Prompts.sceneQuestion), for a
//              comparison on the same cases
//     happened a second wording ("Has the event that this question waits for already happened on the page?")
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let dry = arguments |> List.contains "dry"
let half = if arguments |> List.contains "confirm" then "confirm" else "tune"
let sceneWords = arguments |> List.contains "scene"
let happenedWords = arguments |> List.contains "happened"

/// A second wording, in the words of Ryan's idea on #30 ("Has this event finished?"), for a comparison.
let happenedRule =
    "You help run a D&D storybook game. After each page a new scene question is written. It must ask about something that has not happened yet."

let happenedQuestion (question: string) (input: string) (beat: string) (order: string list) =
    let options = Map [ "YES", "it has already happened"; "NO", "it has not happened yet" ]

    String.concat
        "\n"
        [ yield $"New scene question: {question}"
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield "Has the event that this question waits for already happened on the page?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

type Case =
    { Id: int
      Run: string
      Scenario: string
      Seed: int
      Page: int
      Input: string
      Beat: string
      Question: string
      Label: string
      Half: string }

let cases =
    JsonSerializer.Deserialize<Case list>(
        File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "notebook_stale_scene_cases.json")),
        JsonSerializerOptions(PropertyNameCaseInsensitive = true)
    )
    |> List.filter (fun case -> case.Half = half)

/// The agent's name, the rule and the question for an option order, built by the app's own functions.
let asked (case: Case) =
    let scene: Scene =
        { Question = case.Question
          Endings = []
          Began = case.Page }

    if sceneWords then
        "scenecheck", Prompts.sceneRule, Prompts.sceneQuestion scene case.Input case.Beat
    elif happenedWords then
        "stalecheck", happenedRule, happenedQuestion case.Question case.Input case.Beat
    else
        "stalecheck", Prompts.staleRule, Prompts.staleQuestion scene case.Input case.Beat

let shorten (length: int) (text: string) =
    if text.Length <= length then text else text.Substring(0, length - 3) + "..."

let count label = cases |> List.filter (fun case -> case.Label = label) |> List.length
printfn $"""{half} half, {(if sceneWords then "the scene check's words" elif happenedWords then "the 'already happened' words" else "the stale check")}: {cases.Length} cases (stale {count "stale"}, open {count "open"})"""

if dry then
    match cases |> List.tryFind (fun case -> case.Label = "stale") with
    | None -> ()
    | Some case ->
        let _, rule, question = asked case
        printfn $"{Environment.NewLine}--- item {case.Id} [{case.Label}]"
        printfn $"SYSTEM: {rule}"

        for order in Prompts.yesNoOrders do
            printfn $"USER ({String.Join('/', order)}):{Environment.NewLine}{question order}"
else
    use http = new HttpClient()

    /// The YES share of YES + NO in one order (None when no odds came back).
    let yesShare (case: Case) (order: string list) =
        let agent, rule, question = asked case

        let odds, _ =
            (Llm.firstWordOdds http Llm.defaults agent rule (question order) [ "YES"; "NO" ] CancellationToken.None)
                .Result

        odds
        |> Option.map (fun answers ->
            let get key = answers.TryFind key |> Option.defaultValue 0.0
            get "YES" / max 1e-9 (get "YES" + get "NO"))

    let measured =
        [ for case in cases ->
              let shares = Prompts.yesNoOrders |> List.map (yesShare case)

              let shown =
                  shares |> List.map (Option.map (sprintf "%.2f") >> Option.defaultValue "none") |> String.concat "/"

              if case.Label = "stale" || shares |> List.exists (fun share -> share |> Option.exists (fun value -> value >= 0.5)) then
                  printfn $"{case.Id, 4} {case.Label, -5} YES {shown} | {shorten 70 case.Question} | {shorten 90 case.Beat}"

              // No odds in an order: never dropped.
              case, shares |> List.map (Option.defaultValue 0.0) |> List.min ]

    printfn ""
    printfn "threshold  stale dropped (right)  open dropped (wrong)"

    for threshold in [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ] do
        let dropped label =
            measured |> List.filter (fun (case, lowest) -> case.Label = label && lowest >= threshold) |> List.length

        printfn $"""{threshold, 9:F2}  {dropped "stale", 4} of {count "stale", -15}  {dropped "open", 4} of {count "open"}"""
