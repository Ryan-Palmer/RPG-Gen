// The spoken-to question as the app words it, on lines whose hero is the one who speaks: none may be read as only spoken to. Needs Gemma.
//   dotnet fsi spikes/spoken-to/speakers.fsx <file.jsonl>
#load "../refs.fsx"

open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { Id: string; Kind: string; Scene: string; Friend: string; Line: string }

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

let lines =
    match Jsonl.read<Line> fsi.CommandLineArgs[1] with
    | Ok lines -> lines
    | Error error -> failwith error

/// The same with speech named as an act.
let says (hero: string) input order =
    (QuestionPrompts.spokenQuestion hero input order).Replace($"{hero} does something in these words", $"{hero} does or says something in these words")

for name, wording in [ "app", QuestionPrompts.spokenQuestion; "says", says ] do
    for line in lines do
        let hero = string (System.Char.ToUpper line.Friend[0]) + line.Friend.Substring 1

        let odds =
            [ for order in QuestionPrompts.spokenOrders ->
                  (Shared.askOdds engine "spokencheck" QuestionPrompts.spokenRule (wording hero line.Line order) order CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()
                  |> fst ]

        let none = odds |> List.map (Option.bind (Map.tryFind "NONE") >> Option.defaultValue 0.0) |> List.map (sprintf "%.2f") |> String.concat " "
        printfn $"{name} {line.Id} {none} {SpokenTo.isOnlySpokenTo odds}"
