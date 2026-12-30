// #546: the question alone, as play asks it, over the blind lines of evals/spare/<set>.json: `lines` and `lines-2` (spent), `stuns`. Prints ids and odds, never a line's text. Needs Gemma
// in eval mode and the GPU queue; `--check` needs none.
//   dotnet fsi spikes/spare-546/lines.fsx <set> <label | --check>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case = { Id: string; Label: string; Hero: string; Foe: string; Earlier: string list; Line: string }

let set = fsi.CommandLineArgs[1]

let cases =
    let text (name: string) (row: JsonElement) = row.GetProperty(name).GetString()

    [ for row in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, $"../../evals/spare/{set}.json")))).RootElement.EnumerateArray() ->
          { Id = text "id" row; Label = text "label" row; Hero = text "hero" row; Foe = text "foe" row; Line = text "line" row
            Earlier = [ for line in row.GetProperty("earlier").EnumerateArray() -> line.GetString() ] } ]

type Outcome = { Id: string; Label: string; Spared: bool; Odds: Map<string, float> option list }

match Array.last fsi.CommandLineArgs with
| "--check" ->
    printfn "%A" (cases |> List.countBy (fun case -> case.Label, case.Earlier.IsEmpty))
    printfn "%s\n%s" QuestionPrompts.spareRule (QuestionPrompts.spareQuestion [ "(earlier)" ] "(line)" "Cob" Spare.words)
| label ->
    let work =
        task {
            let! run = SetRun.start "spare question" "lines" $"{cases.Length} lines" 1 label

            let! outcomes =
                SetRun.ask run (fun _ case ->
                    task {
                        let! answers =
                            Shared.askClosed run.Engine "sparecheck" QuestionPrompts.spareRule Spare.words Shared.everyOrder
                                (QuestionPrompts.spareQuestion case.Earlier case.Line case.Foe) QuestionPrompts.spareOrders CancellationToken.None

                        let odds = List.map fst answers
                        return { Id = case.Id; Label = case.Label; Spared = Spare.isSure odds; Odds = odds }
                    }) cases

            for label, group in outcomes |> List.groupBy _.Label do
                printfn "%s: spared %d of %d" label (group |> List.filter _.Spared |> List.length) group.Length

            for outcome in outcomes do
                if outcome.Spared <> (outcome.Label = "spare") then
                    printfn "  not as labelled: %s %A" outcome.Id (outcome.Odds |> List.map (Option.bind (Map.tryFind "YES")))
        }

    work.GetAwaiter().GetResult()
