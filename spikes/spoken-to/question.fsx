// The spoken-to question alone, on the lines of a file: the odds of NONE in each order, with a wording or two side by side. Needs Gemma.
//   dotnet fsi spikes/spoken-to/question.fsx <seen.jsonl> <blind.jsonl>
// "second" is the wording in the app since. The wording that keeps every act and hold line and frees the most of the others on the seen lines is asked once on the blind ones.
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { Id: string; Kind: string; Scene: string; Friend: string; Line: string }

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults

let shouts =
    match MechanicsSheet.load (Path.Combine("evals", "mechanics", "shouts.json")) with
    | Ok lines ->
        [ for id, friend in [ "shout-b3", "pip"; "shout-b8", "ysolde"; "shout-b11", "lisk"; "shout-b12", "torva" ] do
              let line = lines |> List.find (fun line -> line.Id = id)
              { Id = id; Kind = "words"; Scene = line.Scene; Friend = friend; Line = line.Inputs.Head } ]
    | Error errors -> failwithf "%A" errors

let lines =
    match Jsonl.read<Line> fsi.CommandLineArgs[1] with
    | Ok lines -> shouts @ lines
    | Error error -> failwith error

let worded (warnings: string) (hero: string) (input: string) (order: string list) =
    let options =
        Map
            [ "ACT",
              $"{hero} does something in these words, or is told to do one certain thing in place of fighting on, or not to fight: duck, hide, run, guard somebody, help, search, take hold of something, strike, wait, stay back, leave somebody alone. A short call counts. So do words that say {hero} does nothing or stands back"
              "NONE",
              $"{hero} may fight on as before: somebody only speaks to {hero} or of {hero}. A general warning counts as this ({warnings}), and so do a comfort, praise, a joke, thanks, a complaint, a fact, and a plan for later" ]

    let given = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"
    let words = String.concat " or " order
    $"The player writes: {input}\nWhat do these words give {hero} to do?\n{given}\nAnswer with one word: {words}."

let second = worded "\"be careful\", \"watch your step\""
let third = worded "\"be careful\", \"mind the edge\", \"watch your back\", \"keep your head\""

let ask name wording lines =
    [ for line in lines do
          let hero = string (System.Char.ToUpper line.Friend[0]) + line.Friend.Substring 1

          let odds =
              [ for order in QuestionPrompts.spokenOrders do
                    let odds, _ =
                        (Shared.askOdds engine "spokencheck" QuestionPrompts.spokenRule (wording hero line.Line order) order CancellationToken.None)
                            .GetAwaiter()
                            .GetResult()

                    odds ]

          let none = odds |> List.map (Option.bind (Map.tryFind "NONE") >> Option.defaultValue 0.0) |> List.map (sprintf "%.2f") |> String.concat " "
          let isOnly = SpokenTo.isOnlySpokenTo odds
          printfn $"{name} {line.Kind} {line.Id} {none} {isOnly}"
          line.Kind = "words", isOnly ]

/// Lines wrongly read as only spoken to (fewer is better), then those rightly read so.
let score results =
    let count isWords = results |> List.filter (fun (kind, isOnly) -> kind = isWords && isOnly) |> List.length
    -(count false), count true

let blind =
    match Jsonl.read<Line> fsi.CommandLineArgs[2] with
    | Ok lines -> lines
    | Error error -> failwith error

let two = score (ask "second" second lines)
let three = score (ask "third" third lines)
let name, wording = if three > two then "third", third else "second", second
printfn $"second {two}, third {three}: {name}"
let result = score (ask "blind" wording blind)
printfn $"blind {name}: {result}"
