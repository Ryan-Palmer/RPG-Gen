// Spike (10 Dec, #30): the plot step's three side questions, asked about a page just written: is the scene's question
// answered, did the party get this clue, did the party set this plan back? Each is YES or NO from the first word's
// odds in two option orders; a change needs YES in both at the threshold (Notebook.yes). The questions are the app's
// own (Prompts.sceneQuestion, clueQuestion, hinderQuestion): this script only measures them and picks no wording.
// Cases: notebook_cases.json, 50 cases. 46 are real pages (the player's words and the Resolver's beat) from
// 20261210-162243-v2head-dev and 20261210-113627-passive-a, seed 1, with a scene question, clue or plan written by
// hand for each and labelled by hand before any run: YES, NO or UNCLEAR (shown, not scored). 4 hinder cases are
// written by hand, because the saved stories have no page where a party sets a plan back.
// Prints each case's YES share in both orders and, per threshold, how many would be accepted (accept = every order's
// YES share reaches the threshold): YES accepted is right, NO accepted is wrong. Notebook.threshold is 0.8 until this
// run says otherwise.
// Build first (dotnet build RPGGen.slnx), then:
//   dotnet fsi spikes/phase6/notebook_odds.fsx [dry] [scene|clue|hinder]
//     dry    load the cases and print counts and each question once; no model calls
//     kind   only that kind's cases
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
let kinds = [ "scene"; "clue"; "hinder" ]

let wanted =
    match arguments |> List.filter (fun argument -> List.contains argument kinds) with
    | [] -> kinds
    | chosen -> chosen

type Case =
    { Kind: string
      Source: string
      Fact: string
      Next: string
      Input: string
      Beat: string
      Label: string
      Why: string }

let cases =
    JsonSerializer.Deserialize<Case list>(
        File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "notebook_cases.json")),
        JsonSerializerOptions(PropertyNameCaseInsensitive = true)
    )
    |> List.filter (fun case -> List.contains case.Kind wanted)

/// The agent's name, the rule and the question for an option order, built by the app's own functions.
let asked (case: Case) =
    match case.Kind with
    | "scene" ->
        let scene: Scene =
            { Question = case.Fact
              Endings = []
              Began = 0 }

        "scenecheck", Prompts.sceneRule, Prompts.sceneQuestion scene case.Input case.Beat
    | "clue" ->
        let clue: Clue =
            { Text = case.Fact
              Site = Anywhere ""
              FoundOn = None }

        "cluecheck", Prompts.clueRule, Prompts.clueQuestion clue case.Input case.Beat
    | _ ->
        let clock: ProgressClock =
            { Name = case.Fact
              Owner = None
              Steps = [ case.Next ]
              Filled = 0
              Every = 3
              Waited = 0
              Stopped = false }

        "hindercheck", Prompts.hinderRule, Prompts.hinderQuestion clock case.Input case.Beat

let shorten (length: int) (text: string) =
    if text.Length <= length then text else text.Substring(0, length - 3) + "..."

for kind in wanted do
    let group = cases |> List.filter (fun case -> case.Kind = kind)
    let count label = group |> List.filter (fun case -> case.Label = label) |> List.length
    printfn $"""{kind}: {group.Length} cases (YES {count "YES"}, NO {count "NO"}, UNCLEAR {count "UNCLEAR"})"""

if dry then
    for kind in wanted do
        match cases |> List.tryFind (fun case -> case.Kind = kind) with
        | None -> ()
        | Some case ->
            let _, rule, question = asked case
            printfn $"{Environment.NewLine}--- {kind}: {case.Source} [{case.Label}]"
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

              printfn $"{case.Kind, -6} {case.Label, -7} YES {shown} | {shorten 60 case.Fact} | {shorten 80 case.Beat}"
              // No odds in an order: never accepted.
              case, shares |> List.map (Option.defaultValue 0.0) |> List.min ]

    let thresholds = [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ]

    for kind in wanted do
        let group = measured |> List.filter (fun (case, _) -> case.Kind = kind)

        let accepted threshold label =
            let ofLabel = group |> List.filter (fun (case, _) -> case.Label = label)
            let count = ofLabel |> List.filter (fun (_, share) -> share >= threshold) |> List.length
            $"{count}/{ofLabel.Length}"

        printfn $"{Environment.NewLine}{kind}: accepted at each threshold (YES accepted is right, NO accepted is wrong)"

        for threshold in thresholds do
            printfn $"""  {threshold:F2}: YES {accepted threshold "YES"}, NO {accepted threshold "NO"}, UNCLEAR {accepted threshold "UNCLEAR"}"""
