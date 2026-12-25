/// #287: the question on the saved promises it was never asked about (docs/design/ask-or-pay.md). Needs Gemma (eval mode, the GPU queue and
/// the coordinator's yes); `--check` needs no model.
///   dotnet fsi spikes/ask-price-287/unseen-ask.fsx <unseen.json, from unseen.fsx> <label | --check>
/// unseen-set.tsv: id, PRICE or REWARD (both blind readers) or MIXED (they differ, or one could not say), run, page, person. No page text.
/// It asks as play does, with PricedPromise and QuestionPrompts.whoRule: in v2 since 25 December by Ryan's word, though `blind3` failed.
#load "../refs.fsx"

open System.Globalization
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let texts =
    (JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1])).RootElement.EnumerateArray()
    |> Seq.map (fun row -> string (row.GetProperty "Id"), row)
    |> Map.ofSeq

type Case = { Id: string; Label: string; Name: string; Input: string; Beat: string; Reason: string }

let cases =
    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "unseen-set.tsv")) do
          let row = line.Split '\t'
          let saved = texts[row[0]]
          let text (name: string) = string (saved.GetProperty name)

          if text "Run" <> row[2] || text "Page" <> row[3] || text "Who" <> row[4] then
              failwith $"{row[0]}: not the promise that was labelled"

          { Id = row[0]
            Label = row[1]
            Name = CultureInfo.InvariantCulture.TextInfo.ToTitleCase((text "Who").Replace('-', ' '))
            Input = text "Input"
            Beat = text "Beat"
            Reason = text "Reason" } ]

let labelled label = cases |> List.filter (fun case -> case.Label = label)
let prices = (labelled "PRICE").Length
let least = (prices * 7 + 9) / 10
printfn "%A; at least %d prices to drop" (cases |> List.countBy _.Label) least

let ask (engine: Shared.Engine) (case: Case) =
    task {
        let! answers =
            Shared.askClosed engine "whocheck" QuestionPrompts.whoRule PricedPromise.whoWords Shared.everyOrder (QuestionPrompts.whoQuestion case.Name case.Input case.Beat case.Reason) QuestionPrompts.yesNoOrders CancellationToken.None

        let odds = List.map fst answers
        return {| Id = case.Id; Label = case.Label; Dropped = PricedPromise.isTheirs odds; Odds = odds; Reason = case.Reason |}
    }

match fsi.CommandLineArgs[2] with
| "--check" -> if prices < 12 then printfn "STOP: too few prices to judge"
| label ->
    let work =
        task {
            let! run = SetRun.start "price or promise, saved" "unseen-set" $"{cases.Length} cases" 1 label
            let! outcomes = SetRun.ask run (fun _ case -> ask run.Engine case) cases
            let dropped label = outcomes |> List.filter (fun outcome -> outcome.Label = label && outcome.Dropped) |> List.length

            for outcome in outcomes |> List.sortBy (fun outcome -> outcome.Label, outcome.Id) do
                let yes = outcome.Odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue nan >> sprintf "%.2f") |> String.concat "/"
                printfn "   %s %-6s %s YES %s | %s" outcome.Id outcome.Label (if outcome.Dropped then "DROPPED" else "kept   ") yes outcome.Reason

            let mark passed text = printfn "%s %s" (if passed then "GO  " else "STOP") text
            let droppedPrices, droppedRewards, rewards = dropped "PRICE", dropped "REWARD", (labelled "REWARD").Length
            mark (droppedPrices >= least) $"4a prices dropped, at least {least} of {prices}: {droppedPrices}"
            mark (droppedRewards = 0) $"4b rewards dropped, none of {rewards}: {droppedRewards}"
            return SetRun.finish run [ "4a", droppedPrices; "4b", droppedRewards ] "see the output"
        }

    exit (work.GetAwaiter().GetResult())
