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
//   dotnet fsi spikes/phase6/notebook_odds.fsx [dry] [scene|clue|hinder] [confirm] [old]
//     dry      load the cases and print counts and each question once; no model calls
//     kind     only that kind's cases
//     confirm  the scene confirmation set (12 Dec): notebook_scene_confirm.json, 71 real pages of
//              20261212-192721-nb-dev-new and 20261212-184303-nb-long-new with the scene the plotter wrote for them
//              and its endings, labelled by hand before any model run (not blind: the new wording was written by the
//              same hand after reading these pages; 8 debatable pages were then set to UNCLEAR). 41 are pages 4 and 9 of
//              seeds 2 and 3 (dev) and pages 6, 12, 18, 24 of seed 2 (long); 30 are pages on which the party moved
//              while a scene was open (chosen to find finished scenes). The 17 scene cases of notebook_cases.json
//              are the tuning set from now on.
//     old      the scene check as it was until 12 Dec (kept below), for a comparison on the same cases. Since the
//              rewording lost (notebook_scene_odds_20261212.txt) the app asks this wording again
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
let confirm = arguments |> List.contains "confirm"
let old = arguments |> List.contains "old"
let kinds = [ "scene"; "clue"; "hinder" ]

let wanted =
    match arguments |> List.filter (fun argument -> List.contains argument kinds) with
    | [] -> kinds
    | chosen -> chosen

type Case =
    { Kind: string
      Source: string
      Fact: string
      /// A scene's endings (the confirmation set); absent in notebook_cases.json.
      Endings: string list
      Next: string
      Input: string
      Beat: string
      Label: string
      Why: string }

let cases =
    JsonSerializer.Deserialize<Case list>(
        File.ReadAllText(
            Path.Combine(
                __SOURCE_DIRECTORY__,
                (if confirm then "notebook_scene_confirm.json" else "notebook_cases.json")
            )
        ),
        JsonSerializerOptions(PropertyNameCaseInsensitive = true)
    )
    |> List.filter (fun case -> List.contains case.Kind wanted)

/// A missing Endings field reads as null: an empty list.
let endingsOf (case: Case) = case.Endings |> box |> Option.ofObj |> Option.map unbox<string list> |> Option.defaultValue []

/// The scene check as it was until 12 Dec (Prompts.sceneRule and sceneQuestion at cf34005), for `old`.
let oldSceneRule =
    "You help run a D&D storybook game. A scene's question is answered only when the story plainly settles it, one way or the other; progress, plans and hints are not an answer."

let oldSceneQuestion (question: string) (input: string) (beat: string) (order: string list) =
    let options =
        Map [ "YES", "what happened plainly settles the question"; "NO", "the question is still open" ]

    String.concat
        "\n"
        [ yield $"Scene question: {question}"
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield "Is the scene's question answered now?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The agent's name, the rule and the question for an option order, built by the app's own functions.
let asked (case: Case) =
    match case.Kind with
    | "scene" when old -> "scenecheck", oldSceneRule, oldSceneQuestion case.Fact case.Input case.Beat
    | "scene" ->
        let scene: Scene =
            { Question = case.Fact
              Endings = endingsOf case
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
