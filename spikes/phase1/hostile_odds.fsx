// Spike (9 Dec): the hostile side question measured with the shipped wording (Prompts.hostileRule /
// hostileQuestion / hostileOrders, Llm.firstWordOdds). Cases: the 59 Hostile non-players created on calm pages of
// four dev story runs (hostile_cases.fsx), labelled by hand in hostile_labelled.json (HOSTILE, NOT, or UNCLEAR,
// which is shown but not scored). Prints each case's NOT share in both orders and the score at several thresholds
// (demote only when every order's NOT share reaches the threshold).
// Build first (dotnet build RPGGen.slnx), then: dotnet fsi spikes/phase1/hostile_odds.fsx [cases.json]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine

let casesFile =
    fsi.CommandLineArgs
    |> Array.tryItem 1
    |> Option.defaultValue (Path.Combine(__SOURCE_DIRECTORY__, "hostile_labelled.json"))

type Case =
    { Name: string
      Concept: string
      Beat: string
      Input: string
      Label: string }

let cases =
    JsonSerializer.Deserialize<Case list>(File.ReadAllText casesFile, JsonSerializerOptions(PropertyNameCaseInsensitive = true))
    // The blind set (hostile_fresh.json) labels foes ENEMY.
    |> List.map (fun case -> if case.Label = "ENEMY" then { case with Label = "HOSTILE" } else case)

let http = new HttpClient()

/// The NOT share of HOSTILE + NOT in one order (0 when no odds came back).
let notShare (case: Case) (order: string list) =
    let odds, _ =
        (Llm.firstWordOdds http Llm.defaults "hostilecheck" Prompts.hostileRule
            (Prompts.hostileQuestion case.Name case.Concept case.Beat order) [ "ENEMY"; "NOT" ] CancellationToken.None)
            .Result

    match odds with
    | Some answers ->
        let get key = answers.TryFind key |> Option.defaultValue 0.0
        get "NOT" / max 1e-9 (get "ENEMY" + get "NOT")
    | None -> 0.0

let measured =
    [ for case in cases ->
          let shares = Prompts.hostileOrders |> List.map (notShare case)
          let shown = shares |> List.map (sprintf "%.2f") |> String.concat "/"
          printfn $"{case.Label,-8} NOT {shown} | {case.Name} ({case.Concept}) | {case.Input}"
          case, List.min shares ]

printfn ""

for threshold in [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ] do
    let demoted label =
        measured |> List.filter (fun (case, share) -> case.Label = label && share >= threshold) |> List.length

    let total label = measured |> List.filter (fun (case, _) -> case.Label = label) |> List.length
    printfn
        $"""threshold {threshold:F2}: NOT demoted {demoted "NOT"}/{total "NOT"}, HOSTILE demoted (wrong) {demoted "HOSTILE"}/{total "HOSTILE"}, UNCLEAR demoted {demoted "UNCLEAR"}/{total "UNCLEAR"}"""
