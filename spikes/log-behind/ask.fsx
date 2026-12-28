// #573: where is the person as the page ends? One closed question in both orders.
//   dotnet fsi spikes/log-behind/ask.fsx check <set.json>                     no model
//   dotnet fsi spikes/log-behind/ask.fsx run <set.json> <out.jsonl>           NEEDS THE GPU: only through .run/gpu.sh
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval
let args = fsi.CommandLineArgs |> Array.tail
type Item = { Id: string; Who: string; Heroes: string; Before: string; Page: string }
let items =
    [ for item in (JsonDocument.Parse(File.ReadAllText args[1])).RootElement.EnumerateArray() do
          let text (name: string) = item.GetProperty(name).GetString() |> string
          let told (name: string) =
              match item.GetProperty name with
              | page when page.ValueKind = JsonValueKind.Null -> ""
              | page -> page.GetProperty("Narration").GetString() |> string
          { Id = text "Id"; Who = text "Who"; Heroes = text "Heroes"; Before = told "Before"; Page = told "This" } ]
let rule = "You read a story page and say where one person is when the page ends. Go only by what the pages tell. Answer with one letter."
let answers = [ "A"; "B"; "C" ]
let options (item: Item) =
    [ "with", $"{item.Who} is with {item.Heroes}, or right by them: at the same spot, where they can talk, touch or fight"
      "apart", $"{item.Who} is somewhere else: left behind, gone off, fled, or seen only from afar"
      "told", $"nobody meets {item.Who} on this page: they are only spoken of, thought of, heard of or remembered" ]
let question (item: Item) (order: (string * string) list) =
    let listed = List.zip answers order |> List.map (fun (letter, (_, text)) -> $"{letter}: {text}.") |> String.concat "\n"
    $"THE PAGE BEFORE:\n{item.Before}\n\nTHE PAGE:\n{item.Page}\n\nThe heroes are {item.Heroes}. When THE PAGE ends, where is {item.Who}?\n{listed}\nAnswer A, B or C."
let orders item = [ options item; List.rev (options item) ]
match args[0] with
| "check" ->
    printfn "%A; %d items" (AnswerWords.problems answers) items.Length
    printfn "%s\n%s" rule (question items.Head (orders items.Head).Head)
| _ ->
    AnswerWords.check answers
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the person question").Result
    let clock = Diagnostics.Stopwatch.StartNew()
    for item in items do
        let watch = Diagnostics.Stopwatch.StartNew()
        let odds =
            [ for order in orders item do
                  let found, _ = (askOdds engine "besidecheck" rule (question item order) answers CancellationToken.None).Result
                  found |> Option.map (fun map -> List.zip answers order |> List.map (fun (letter, (key, _)) -> key, map.TryFind letter |> Option.defaultValue 0.0) |> Map.ofList) ]
        File.AppendAllText(args[2], Json.serialize {| id = item.Id; odds = odds; seconds = watch.Elapsed.TotalSeconds |} + "\n")
    printfn "done %A, %d items in %.0f s" mode items.Length clock.Elapsed.TotalSeconds
