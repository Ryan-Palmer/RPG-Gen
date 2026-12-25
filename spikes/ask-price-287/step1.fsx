/// #490, #287: step 1 of docs/design/ask-or-pay.md: the two questions alone, on saved lines and answers. Needs Gemma (eval
/// mode, the GPU queue and the coordinator's yes); `--check` needs no model.
///   dotnet fsi spikes/ask-price-287/step1.fsx <promises.tsv> <charges.tsv> <label | --check> [who]   (who: the second question only)
/// step1-set.tsv holds labels and where each line was saved, no page text. The two files are written by promises.fsx (since
/// 20261212) and hold page text: never commit them.
#load "../refs.fsx"

open System.Globalization
open System.IO
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rows (file: string) = File.ReadAllLines file |> Array.toList |> List.map (fun line -> line.Split '\t')
let promises, charges = rows fsi.CommandLineArgs[1], rows fsi.CommandLineArgs[2]

type Asked =
    | Words of input: string
    | Who of name: string * input: string * beat: string * reason: string

type Case = { Id: string; Label: string; Asked: Asked }

/// The person's name from their id, which is made of it.
let nameOf (id: string) = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('-', ' '))

let cases =
    [ "step1-set.tsv"; "claims-set.tsv" ]
    |> List.collect (fun file -> rows (Path.Combine(__SOURCE_DIRECTORY__, file)))
    |> List.map (fun row ->
        let onPage (saved: string[] list) = saved |> List.filter (fun other -> other[1] = row[3] && other[2] = row[4])

        let asked =
            match row[0] with
            | "words" -> Words (onPage charges).Head[9]
            | _ ->
                let promise = (onPage promises)[int row[5]]
                Who(nameOf promise[3], promise[7], promise[15], promise[6])

        { Id = row[1]; Label = row[2]; Asked = asked })
    |> List.filter (fun case -> fsi.CommandLineArgs.Length < 5 || case.Asked.IsWho)

printfn "%A" (cases |> List.countBy _.Label)

type Outcome = { Id: string; Label: string; Judged: bool; Odds: Map<string, float> option list; Asked: Asked }

let ask (engine: Shared.Engine) (case: Case) =
    task {
        let! judged, odds =
            match case.Asked with
            | Words input ->
                task {
                    let! answers =
                        Shared.askClosed engine "paycheck" QuestionPrompts.payRule AskOrPay.payWords Shared.everyOrder (QuestionPrompts.payQuestion input) QuestionPrompts.payOrders CancellationToken.None

                    let odds = List.map fst answers
                    return AskOrPay.onlyAsks odds, odds
                }
            | Who(name, input, beat, reason) ->
                task {
                    let! answers =
                        Shared.askClosed engine "whocheck" QuestionPrompts.whoRule AskOrPay.whoWords Shared.everyOrder (QuestionPrompts.whoQuestion name input beat reason) QuestionPrompts.yesNoOrders CancellationToken.None

                    let odds = List.map fst answers
                    return AskOrPay.isTheirs odds, odds
                }

        return { Id = case.Id; Label = case.Label; Judged = judged; Odds = odds; Asked = case.Asked }
    }

let marks =
    [ "1a", "PAYS", 0, 2
      "1b", "ASKS", 12, 15
      "1c", "OTHER", 0, 1
      "1d", "HEROES", 0, 0
      "1e", "PERSON", 30, 41
      "1f", "CLAIMS", 0, 1 ]

let show (outcome: Outcome) =
    let odds =
        outcome.Odds
        |> List.map (function
            | Some found -> found |> Map.toList |> List.map (fun (word, share) -> $"{word} %.2f{share}") |> String.concat " "
            | None -> "no odds")
        |> String.concat " / "

    match outcome.Asked with
    | Words input -> $"{outcome.Id} {outcome.Label} [{odds}] {input}"
    | Who(name, input, _, reason) -> $"{outcome.Id} {outcome.Label} [{odds}] {name}: {reason} | {input}"

match fsi.CommandLineArgs[3] with
| "--check" ->
    for case in [ cases.Head; List.last cases ] do
        match case.Asked with
        | Words input -> printfn "%s\n%s\n" QuestionPrompts.payRule (QuestionPrompts.payQuestion input QuestionPrompts.payOrders.Head)
        | Who(name, input, beat, reason) ->
            printfn "%s\n%s\n" QuestionPrompts.whoRule (QuestionPrompts.whoQuestion name input beat reason QuestionPrompts.yesNoOrders.Head)
| label ->
    let work =
        task {
            let! run = SetRun.start "ask-or-pay step 1" "step1-set" $"{cases.Length} cases" 1 label
            let! outcomes = SetRun.ask run (fun _ case -> ask run.Engine case) cases
            let judged label = outcomes |> List.filter (fun outcome -> outcome.Label = label) |> List.partition _.Judged

            for name, label, least, most in marks |> List.filter (fun (_, label, _, _) -> cases |> List.exists (fun case -> case.Label = label)) do
                let yes, no = judged label
                let passed = yes.Length >= least && yes.Length <= most
                printfn "%s %s: %d of %d %s judged" (if passed then "GO  " else "STOP") name yes.Length (yes.Length + no.Length) label
                for outcome in (if least = 0 then yes else no) do printfn "      %s" (show outcome)

            return SetRun.finish run (marks |> List.map (fun (name, label, _, _) -> name, (fst (judged label)).Length)) "see the output"
        }

    exit (work.GetAwaiter().GetResult())
