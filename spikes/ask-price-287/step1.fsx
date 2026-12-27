/// #287: step 1 of docs/design/ask-or-pay.md: the question alone, on saved answers. Needs Gemma (eval mode, the GPU queue and
/// the coordinator's yes); `--check` needs no model. #490's question, asked here too until commit ef73a471, is out.
///   dotnet fsi spikes/ask-price-287/step1.fsx <promises.tsv> <label | --check>
/// step1-set.tsv holds labels and where each line was saved, no page text. The file is written by promises.fsx (since
/// 20261212) and holds page text: never commit it.
/// It asks as play does, with PricedPromise and QuestionPrompts.whoRule: in v2 since 25 December by Ryan's word, though `blind3` failed.
#load "../refs.fsx"

open System.Globalization
open System.IO
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rows (file: string) = File.ReadAllLines file |> Array.toList |> List.map (fun line -> line.Split '\t')
let promises = rows fsi.CommandLineArgs[1]

type Asked = { Name: string; Input: string; Beat: string; Reason: string }
type Case = { Id: string; Label: string; Asked: Asked }

/// The person's name from their id, which is made of it.
let nameOf (id: string) = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('-', ' '))

let cases =
    rows (Path.Combine(__SOURCE_DIRECTORY__, "step1-set.tsv"))
    |> List.filter (fun row -> row[0] <> "words")
    |> List.map (fun row ->
        let promise = (promises |> List.filter (fun other -> other[1] = row[3] && other[2] = row[4]))[int row[5]]
        { Id = row[1]; Label = row[2]; Asked = { Name = nameOf promise[3]; Input = promise[7]; Beat = promise[15]; Reason = promise[6] } })

printfn "%A" (cases |> List.countBy _.Label)

type Outcome = { Id: string; Label: string; Judged: bool; Odds: Map<string, float> option list; Asked: Asked }

let question (asked: Asked) = QuestionPrompts.whoQuestion asked.Name asked.Input asked.Beat asked.Reason

let ask (engine: Shared.Engine) (case: Case) =
    task {
        let! answers =
            Shared.askClosed engine "whocheck" QuestionPrompts.whoRule PricedPromise.whoWords Shared.everyOrder (question case.Asked) QuestionPrompts.yesNoOrders CancellationToken.None

        let odds = List.map fst answers
        return { Id = case.Id; Label = case.Label; Judged = PricedPromise.isTheirs odds; Odds = odds; Asked = case.Asked }
    }

let marks = [ "1d", "HEROES", 0, 0; "1e", "PERSON", 30, 41 ]

let show (outcome: Outcome) =
    let odds =
        outcome.Odds
        |> List.map (function
            | Some found -> found |> Map.toList |> List.map (fun (word, share) -> $"{word} %.2f{share}") |> String.concat " "
            | None -> "no odds")
        |> String.concat " / "

    $"{outcome.Id} {outcome.Label} [{odds}] {outcome.Asked.Name}: {outcome.Asked.Reason} | {outcome.Asked.Input}"

match fsi.CommandLineArgs[2] with
| "--check" ->
    printfn "%s\n%s" QuestionPrompts.whoRule (question cases.Head.Asked QuestionPrompts.yesNoOrders.Head)
| label ->
    let work =
        task {
            let! run = SetRun.start "ask-or-pay step 1" "step1-set" $"{cases.Length} cases" 1 label
            let! outcomes = SetRun.ask run (fun _ case -> ask run.Engine case) cases
            let judged label = outcomes |> List.filter (fun outcome -> outcome.Label = label) |> List.partition _.Judged

            for name, label, least, most in marks do
                let yes, no = judged label
                let passed = yes.Length >= least && yes.Length <= most
                printfn "%s %s: %d of %d %s judged" (if passed then "GO  " else "STOP") name yes.Length (yes.Length + no.Length) label
                for outcome in (if least = 0 then yes else no) do printfn "      %s" (show outcome)

            return SetRun.finish run (marks |> List.map (fun (name, label, _, _) -> name, (fst (judged label)).Length)) "see the output"
        }

    exit (work.GetAwaiter().GetResult())
