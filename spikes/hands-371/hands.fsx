// #371 mark 3 (docs/design/picture-moment.md): does Gemma see whether a portrait's hands are empty? The app's own call for
// a question about a picture (Vision.ask, both option orders), on 60 saved portraits two readers labelled first.
//   dotnet build src/RPGGen.Eval
//   dotnet fsi spikes/hands-371/hands.fsx <folder of 01.png ...> <answers.json>        asks (LM Studio)
//   dotnet fsi spikes/hands-371/hands.fsx score <answers.json> <reader A> <reader B>   no model
// A label counts only when both readers gave it; the rest are listed, not scored.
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

type Label = { N: int; Hands: string; Held: string }
type Asked = { N: int; Empty: float option; Seconds: float }

let camel = JsonSerializerOptions(Json.options, PropertyNameCaseInsensitive = true)
let read<'T> path = JsonSerializer.Deserialize<'T>(File.ReadAllText path, camel)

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

let ask folder out =
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)

    let answers =
        Directory.GetFiles(folder, "*.png")
        |> Array.sort
        |> List.ofArray
        |> TaskSeq.ofList
        |> TaskSeq.mapAsync (fun path ->
            task {
                let asked: Vision.Question =
                    { Scenario = "hands"
                      Story = ""
                      Image = Path.GetFileName path |> string
                      Page = None
                      Character = None
                      Name = None
                      Attribute = None
                      Control = false
                      Kind = Vision.Present
                      Asked = QuestionPrompts.yesNoOrders |> List.map question
                      Answers = [ "YES"; "NO" ] }

                let! judged = Vision.ask http Llm.defaults folder 1 asked CancellationToken.None

                for error in judged.Errors do
                    eprintfn "%s: %s" asked.Image error

                return
                    { N = int (Path.GetFileNameWithoutExtension path |> string)
                      Empty = judged.P
                      Seconds = judged.Seconds }
            })
        |> TaskSeq.toListAsync
        |> _.GetAwaiter().GetResult()

    File.WriteAllText(out, JsonSerializer.Serialize(answers, Json.options))
    let seconds = answers |> List.map _.Seconds
    printfn "%d asked, %d unanswered, p50 %.2f s" answers.Length (answers |> List.filter _.Empty.IsNone |> List.length) (Stats.percentile 0.5 seconds)

let score answers first second =
    let labels path = read<Label list> path |> List.map (fun label -> label.N, label.Hands) |> Map.ofList
    let a, b = labels first, labels second
    let agreed, split = read<Asked list> answers |> List.partition (fun asked -> a[asked.N] = b[asked.N])
    let saysFull (asked: Asked) = asked.Empty |> Option.exists (fun p -> p < 0.5)
    let full, empty = agreed |> List.partition (fun asked -> a[asked.N] = "FULL")
    let found, cleared = full |> List.filter saysFull |> List.length, empty |> List.filter (saysFull >> not) |> List.length
    printfn "readers differ on %d: %A" split.Length (split |> List.map _.N)
    printfn "agrees on %d of %d (mark: 80%%)" (found + cleared) agreed.Length
    printfn "full hands found: %d of %d (mark: 2 in 3)" found full.Length
    printfn "empty hands called full: %d of %d" (empty.Length - cleared) empty.Length
    printfn "wrong: %A" (agreed |> List.filter (fun asked -> saysFull asked <> (a[asked.N] = "FULL")) |> List.map (fun asked -> asked.N, a[asked.N], asked.Empty))

match fsi.CommandLineArgs |> List.ofArray |> List.tail with
| [ "score"; answers; first; second ] -> score answers first second
| [ folder; out ] -> ask folder out
| _ -> eprintfn "see the head of this file"
