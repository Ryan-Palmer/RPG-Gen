// Spike (15 Dec, #30 round 5): the fit question. On a page where a failed roll has a cost, the Resolver may put a
// condition on a party member. The question asks whether what happened leaves them in it, from the page's beat and the
// SRD's text of the condition only (Ryan's idea of 13 Dec, in the roll check's framing). YES or NO from the first
// word's odds in two option orders; the condition is kept only on a YES in both at the threshold (Rulings.fitKept).
// This script measures the app's own question (Prompts.fitRule, Prompts.fitQuestion).
// Cases: cost_condition_fit_cases.json: conditions that cost pages of the round 4 runs put on party members, each
// with its page's beat, labelled fits or not by two fresh readers who agree (cost_condition_fit_labels_20261215.txt),
// frozen before any wording was tried. Halves: tune and confirm.
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase6/cost_condition_fit.fsx [dry] [confirm] [all] [<wording>]
//     dry      print the counts and one question in both orders; no model calls
//     confirm  the confirm half (default: the tune half)
//     all      print every case's odds (default: only the errors at 0.8)
//     wording  one of the other wordings kept below, for a comparison on the same cases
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
let everything = arguments |> List.contains "all"
let half = if arguments |> List.contains "confirm" then "confirm" else "tune"

type Case =
    { Id: int
      Run: string
      Scenario: string
      Seed: int
      Page: int
      Kind: string
      Who: string
      Condition: string
      Input: string
      Beat: string
      Label: string
      Half: string }

let conditions =
    [ Blinded
      Charmed
      Deafened
      Frightened
      Grappled
      Incapacitated
      Invisible
      Paralyzed
      Petrified
      Poisoned
      Prone
      Restrained
      Stunned
      Unconscious ]
    |> List.map (fun condition -> $"{condition}", condition)
    |> Map.ofList

let cases =
    JsonSerializer.Deserialize<Case list>(
        File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "cost_condition_fit_cases.json")),
        JsonSerializerOptions(PropertyNameCaseInsensitive = true)
    )
    |> List.filter (fun case -> case.Half = half)

/// Other wordings tried on the tune half (see cost_condition_fit_20261215.txt): name -> rule and question.
let wordings: Map<string, (Condition -> string) * (string -> Condition -> string -> string list -> string)> =
    Map.empty

let wording = arguments |> List.tryFind wordings.ContainsKey

/// The rule and the question for an option order: the app's own, or a kept wording.
let asked (case: Case) =
    let condition = conditions[case.Condition]

    match wording |> Option.map (fun name -> wordings[name]) with
    | Some(rule, question) -> rule condition, question case.Who condition case.Beat
    | None -> Prompts.fitRule condition, Prompts.fitQuestion case.Who condition case.Beat

let shorten (length: int) (text: string) =
    if text.Length <= length then text else text.Substring(0, length - 3) + "..."

let count label = cases |> List.filter (fun case -> case.Label = label) |> List.length
printfn $"""{half} half, {wording |> Option.defaultValue "the app's wording"}: {cases.Length} cases (fits {count "fits"}, not {count "not"})"""

if dry then
    match cases |> List.tryHead with
    | None -> ()
    | Some case ->
        let rule, question = asked case
        printfn $"{Environment.NewLine}--- item {case.Id} [{case.Label}]"
        printfn $"SYSTEM: {rule}"

        for order in Prompts.yesNoOrders do
            printfn $"USER ({String.Join('/', order)}):{Environment.NewLine}{question order}"
else
    use http = new HttpClient()

    /// The YES share of YES + NO in one order (None when no odds came back).
    let yesShare (case: Case) (order: string list) =
        let rule, question = asked case

        let odds, _ =
            (Llm.firstWordOdds http Llm.defaults "fitcheck" rule (question order) [ "YES"; "NO" ] CancellationToken.None)
                .Result

        odds
        |> Option.map (fun answers ->
            let get key = answers.TryFind key |> Option.defaultValue 0.0
            get "YES" / max 1e-9 (get "YES" + get "NO"))

    let measured =
        [ for case in cases ->
              let shares = Prompts.yesNoOrders |> List.map (yesShare case)
              // No odds in an order: counted as not kept here (in play a failed call keeps the condition).
              let lowest = shares |> List.map (Option.defaultValue 0.0) |> List.min
              let kept = lowest >= Rulings.fitThreshold

              let shown =
                  shares |> List.map (Option.map (sprintf "%.2f") >> Option.defaultValue "none") |> String.concat "/"

              if everything || kept <> (case.Label = "fits") then
                  let mark = if kept = (case.Label = "fits") then "  " else "!!"
                  printfn $"{mark} {case.Id, 4} {case.Label, -4} {case.Condition, -11} YES {shown} | {case.Who}: {shorten 150 case.Beat}"

              case, lowest ]

    printfn ""
    printfn "threshold  fits kept (right)  not kept (wrong)   kept that fit"

    for threshold in [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ] do
        let kept label =
            measured |> List.filter (fun (case, lowest) -> case.Label = label && lowest >= threshold) |> List.length

        let all = kept "fits" + kept "not"
        let share = if all = 0 then 0.0 else 100.0 * float (kept "fits") / float all
        printfn $"""{threshold, 9:F2}  {kept "fits", 4} of {count "fits", -11}  {kept "not", 4} of {count "not", -11}  {share, 5:F0}%%"""

    printfn ""
    printfn "by condition at %.2f: kept of fits, kept of not" Rulings.fitThreshold

    for name in measured |> List.map (fun (case, _) -> case.Condition) |> List.distinct |> List.sort do
        let group = measured |> List.filter (fun (case, _) -> case.Condition = name)

        let kept label =
            group |> List.filter (fun (case, lowest) -> case.Label = label && lowest >= Rulings.fitThreshold) |> List.length

        let total label = group |> List.filter (fun (case, _) -> case.Label = label) |> List.length
        printfn $"""  {name, -11} fits {kept "fits"} of {total "fits"}; not {kept "not"} of {total "not"}"""
