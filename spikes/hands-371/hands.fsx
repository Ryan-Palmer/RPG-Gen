// #371 the hands question (docs/design/portraits.md): does Gemma see whether a portrait's hands are empty? The app's own call for
// a question about a picture (Vision.ask, both option orders), on 60 saved portraits two readers labelled first.
//   dotnet build src/RPGGen.Eval
//   dotnet fsi spikes/hands-371/hands.fsx ask <runs folder> <answers.json>   asks (LM Studio)
//   dotnet fsi spikes/hands-371/hands.fsx score <answers.json>              no model
// labels.json: the portraits (eval runs only) and both readers' labels. The mark is on those the readers agree on; the rest are
// shown apart. `Orders`: P(YES) with YES first, then with NO first.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open FSharp.Control
open RPGGen.Engine
open RPGGen.Eval

type Label = { N: int; File: string; A: string; B: string }

type Asked =
    { N: int
      Empty: float option
      Orders: Map<string, float> list
      Seconds: float }

let read<'T> path = JsonSerializer.Deserialize<'T>(File.ReadAllText path, Json.options)
let labels = read<Label list> (Path.Combine(__SOURCE_DIRECTORY__, "labels.json"))

let question (order: string list) =
    let options =
        Map
            [ "YES", "neither hand holds or grips anything; a hand out of sight counts as empty"
              "NO", "a hand holds or grips something, such as a weapon, a shield, a staff, a strap or a tool" ]

    String.Join(
        "\n",
        [ yield "Look at each hand of the person in this picture. Are both hands empty?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

let ask (runs: string) (out: string) =
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)

    let askOne (label: Label) =
        task {
            let asked: Vision.Question =
                { Scenario = "hands"
                  Story = ""
                  Image = label.File
                  Page = None
                  Character = None
                  Name = None
                  Attribute = None
                  Control = false
                  Kind = Vision.Present
                  Asked = QuestionPrompts.yesNoOrders |> List.map question
                  Answers = [ "YES"; "NO" ] }

            let! judged = Vision.ask http Llm.defaults runs 1 asked CancellationToken.None

            for error in judged.Errors do
                eprintfn "%s: %s" asked.Image error

            // The first answer shows whether the odds are on the two words at all: stop there if not.
            if label.N = 1 then
                printfn "first answer: %A" judged.Odds

                if judged.P.IsNone then
                    failwith "the first question came back unanswered"

            return
                { N = label.N
                  Empty = judged.P
                  Orders = judged.Odds
                  Seconds = judged.Seconds }
        }

    let answers =
        labels |> TaskSeq.ofList |> TaskSeq.mapAsync askOne |> TaskSeq.toListAsync |> _.GetAwaiter().GetResult()

    File.WriteAllText(out, JsonSerializer.Serialize(answers, Json.options))
    let seconds = answers |> List.map _.Seconds
    printfn "%d asked, %d unanswered, p50 %.2f s" answers.Length (answers |> List.filter _.Empty.IsNone |> List.length) (Stats.percentile 0.5 seconds)

let score (answers: string) =
    let saysFull (asked: Asked) = asked.Empty |> Option.exists (fun p -> p < 0.5)
    let byNumber = labels |> List.map (fun label -> label.N, label) |> Map.ofList
    let asked = read<Asked list> answers
    let agreed, split = asked |> List.partition (fun one -> byNumber[one.N].A = byNumber[one.N].B)
    let isFull (one: Asked) = byNumber[one.N].A = "FULL"
    let full, empty = agreed |> List.partition isFull
    let found = full |> List.filter saysFull |> List.length
    let cleared = empty |> List.filter (fun one -> one.Empty.IsSome && not (saysFull one)) |> List.length
    let yes (odds: Map<string, float>) = (odds |> Map.tryFind "YES" |> Option.defaultValue 0.0) > (odds |> Map.tryFind "NO" |> Option.defaultValue 0.0)
    let turned = asked |> List.filter (fun one -> one.Orders |> List.map yes |> List.distinct |> List.length > 1)
    printfn "agrees on %d of %d (mark: 80%%)" (found + cleared) agreed.Length
    printfn "full hands found: %d of %d (mark: 2 in 3)" found full.Length
    printfn "empty hands said empty: %d of %d" cleared empty.Length
    printfn "unanswered: %A" (asked |> List.filter _.Empty.IsNone |> List.map _.N)
    printfn "the two orders answer differently: %A" (turned |> List.map _.N)
    printfn "readers differ, apart: %A" (split |> List.map (fun one -> one.N, one.Empty))
    printfn "wrong: %A" (agreed |> List.filter (fun one -> saysFull one <> isFull one) |> List.map (fun one -> one.N, byNumber[one.N].A, one.Empty))

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ "ask"; runs; out ] -> ask runs out
| [ "score"; answers ] -> score answers
| _ -> eprintfn "see the head of this file"
