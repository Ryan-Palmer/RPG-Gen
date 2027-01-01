// Runs on commit 956f2fce3 only: the gate `OnlyAsks.asksPrice` missed its marks and is no longer in the code.
// The price question on lines that pay and lines that only ask. Marks: marks.md. Prints ids and odds. Needs Gemma in eval mode and the GPU queue;
// `--check` needs none. The saved lines are Ryan's own stories: their text is in the ignored .run/saved-lines.json.
//   dotnet fsi spikes/coin-unasked/question.fsx <label | --check>
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { id: string; input: string; kind: string; page: string option }

let neutral =
    "The party came in out of the rain. A few people were at their work here, and the one nearest to them looked up and nodded. It was warm, and it smelled of wood smoke and bread."

let read (file: string) =
    Json.deserialize<Line list> (File.ReadAllText file) |> Result.defaultWith (failwithf "%s: %A" file)

let here name = Path.Combine(__SOURCE_DIRECTORY__, name)

let sets =
    [ "seen", read (here "blind.json") @ read (here "blind-2.json")
      "new", read (here "blind-3.json")
      "saved", read (here "../../.run/saved-lines.json") ]

let cases = [ for set, lines in sets do for line in lines -> set, line ]

type Outcome =
    { Set: string
      Id: string
      Kind: string
      Reached: bool
      Sure: bool
      Odds: Map<string, float> option list }

let ask (engine: Shared.Engine) (set: string, line: Line) =
    task {
        let page = line.page |> Option.defaultValue neutral

        let! answers =
            Shared.askClosed engine "pricecheck" AskedPrompts.priceRule OnlyAsks.words Shared.everyOrder (AskedPrompts.priceQuestion page line.input) AskedPrompts.priceOrders CancellationToken.None

        let odds = answers |> List.map fst
        return { Set = set; Id = line.id; Kind = line.kind; Reached = OnlyAsks.asksPrice line.input; Sure = OnlyAsks.isSure odds; Odds = odds }
    }

match Array.last fsi.CommandLineArgs with
| "--check" ->
    for key, count in cases |> List.countBy (fun (set, line) -> set, line.kind, OnlyAsks.asksPrice line.input) do
        printfn "%A: %d" key count
| label ->
    let work =
        task {
            let! run = SetRun.start "price question" "coin-unasked" $"{cases.Length} lines" 1 label
            let! outcomes = SetRun.ask run (fun _ case -> ask run.Engine case) cases
            let least outcome = outcome.Odds |> List.map (Option.bind (Map.tryFind "NOT") >> Option.defaultValue 0.0) |> List.min
            let count what test = printfn "%s: %d of %d" what (outcomes |> List.filter (fun o -> fst (test o) && snd (test o)) |> List.length) (outcomes |> List.filter (test >> fst) |> List.length)

            count "1. paying lines judged NOT" (fun o -> o.Kind = "pays", o.Sure)
            count "   of them, new" (fun o -> o.Kind = "pays" && o.Set = "new", o.Sure)
            count "   of them, that the gate reaches" (fun o -> o.Kind = "pays" && o.Reached, o.Sure)
            count "2a. new asking lines reached and sure" (fun o -> o.Kind = "asks" && o.Set = "new", o.Reached && o.Sure)
            count "2b. asking lines that are reached, sure" (fun o -> o.Kind = "asks" && o.Reached, o.Sure)
            count "asking lines reached" (fun o -> o.Kind = "asks", o.Reached)
            count "others judged NOT" (fun o -> o.Kind = "other", o.Sure)

            for outcome in outcomes do
                if outcome.Sure <> (outcome.Kind = "asks") then
                    printfn "      %s %s %s reached %b NOT %.2f" outcome.Set outcome.Id outcome.Kind outcome.Reached (least outcome)

            return SetRun.finish run [ "sure", (outcomes |> List.filter _.Sure).Length ] "see the output"
        }

    exit (work.GetAwaiter().GetResult())
