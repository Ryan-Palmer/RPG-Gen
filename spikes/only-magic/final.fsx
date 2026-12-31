// The fresh set, once, with the app's two questions and verdict, as `noMagicCheck` asks them (docs/design/only-magic.md).
//   dotnet fsi spikes/only-magic/final.fsx spikes/only-magic/lines.jsonl <full path of out.jsonl> [saved story folder]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
/// A third argument: the folder of a saved story whose world's Magic line to send, else the sample world's.
let magic =
    match Array.tryItem 3 fsi.CommandLineArgs with
    | Some folder ->
        match Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
        | Ok story -> (Evolve.ofPages story.Pages).Bible.Magic
        | Error error -> failwith $"{error}"
    | None -> Samples.compass.Bible.Magic

let rule = QuestionPrompts.noMagicRule magic

let ask (question: string list -> string) =
    (SideQuestions.noMagicOdds engine rule question CancellationToken.None).Result |> List.map fst

File.WriteAllText(fsi.CommandLineArgs[2], "")

for text in File.ReadAllLines fsi.CommandLineArgs[1] do
    let row = JsonDocument.Parse(text).RootElement
    let get (name: string) = row.GetProperty(name).GetString()
    let act = ask (QuestionPrompts.noMagicQuestion (get "Intent"))
    let before = Mundane.needsMagic act

    let after =
        before
        && Mundane.needsMagic (ask (QuestionPrompts.ownWordsMagicQuestion (get "Input") (get "Hero")))

    File.AppendAllText(
        fsi.CommandLineArgs[2],
        JsonSerializer.Serialize
            {| Id = get "Id"
               Kind = get "Kind"
               Before = before
               After = after |}
        + "\n"
    )

let results =
    [ for text in File.ReadAllLines fsi.CommandLineArgs[2] -> JsonDocument.Parse(text).RootElement ]

for kind, group in results |> List.groupBy _.GetProperty("Kind").GetString() do
    let refused (name: string) =
        group |> List.filter _.GetProperty(name).GetBoolean() |> List.length

    let ids =
        group
        |> List.filter (fun row -> row.GetProperty("After").GetBoolean() = (kind = "plain"))
        |> List.map _.GetProperty("Id").GetString()

    printfn "%s of %d: refused before %d, after %d; wrong after: %A" kind group.Length (refused "Before") (refused "After") ids
