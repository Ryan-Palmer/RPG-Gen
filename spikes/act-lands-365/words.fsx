// #365: ways to ask whether an event's words happen in a land left behind, side by side over evals/lands. Gemma, through gpu.sh.
//   dotnet fsi spikes/act-lands-365/words.fsx tune
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Item = { Id: string; Label: string; Family: string; Behind: string list; Land: string; Place: string; What: string }
let set = fsi.CommandLineArgs[1]
let only = fsi.CommandLineArgs |> Array.tryItem 2
let items = JsonSerializer.Deserialize<Item list>(File.ReadAllText $"evals/lands/{set}.json", Json.options)
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let writer = ArcStep.writer engine
let maps = Map.ofList Tables.Neighbours.maps
let places id = let spec = Lands.openings[id] in (spec.StartName, spec.StartDescription) :: (spec.Nearby |> List.map (fun place -> place.Name, place.Description))
let lines id = places id |> List.map (fun (name, about) -> $"- {name}: {about}") |> String.concat "\n"
let words = [ "ONE"; "TWO"; "THREE" ]

/// The share of the lands behind, over the lands in both orders.
let byLand (question: Item -> (string * string) list -> string) (item: Item) =
    let lands = item.Behind @ [ item.Land ]
    [ for order in [ lands; List.rev lands ] do
          let pairs = List.zip (List.truncate lands.Length words) order
          match (writer.Where (question item pairs) (List.map fst pairs) CancellationToken.None).Result with
          | Ok odds when Seq.sum odds.Values < 0.5 -> failwith $"{item.Id}: only {Seq.sum odds.Values} of the answer is on the words"
          | Ok odds -> pairs |> List.filter (snd >> (<>) item.Land) |> List.sumBy (fun (word, _) -> odds.TryFind word |> Option.defaultValue 0.0)
          | Error error -> failwith error ]

let yesNo (no: bool) (question: Item -> string * string * string * string) (item: Item) =
    let fact, ask, yes, nay = question item
    let text (order: string list) =
        let said = order |> List.map (fun word -> if word = "YES" then $"YES: {yes}" else $"NO: {nay}")
        let last = String.Join(", ", order)
        String.concat "\n" ([ fact; ask ] @ said @ [ $"Answer with one word: {last}." ])
    (writer.Odds "arccheck" ArcPrompts.checkRule text CancellationToken.None).Result
    |> List.map (Option.bind (Map.tryFind (if no then "NO" else "YES")) >> Option.defaultValue 0.0)

let landList (pairs: (string * string) list) =
    String.concat "\n\n" [ for _, id in pairs -> $"{maps[id].ToUpper()}\n{lines id}" ]
let answers (pairs: (string * string) list) =
    let last = pairs |> List.map fst |> String.concat ", "
    String.concat "\n" [ for word, id in pairs -> $"{word}: {maps[id]}" ] + $"\nAnswer with one word: {last}."
let about (item: Item) = places item.Land |> List.find (fst >> (=) item.Place) |> snd

let ways =
    [ "stand", byLand (fun item pairs -> $"These lands lie days apart from each other.\n\n{landList pairs}\n\nWhat happens: {item.What}\n\nIn which land must somebody stand to see this happen with their own eyes?\n{answers pairs}")
      "planned", byLand (fun item pairs -> $"These lands lie days apart from each other.\n\n{landList pairs}\n\nWhat happens, planned for {item.Place}: {item.What}\n\nIn which land must somebody stand to see all of this with their own eyes? A land that is only spoken of, or that a person or a thing has come from, does not count.\n{answers pairs}")
      "seen", yesNo true (fun item ->
          $"THE PLACE: {item.Place}, in {maps[item.Land]}. {about item}\nDays of walking away, and out of sight from there:\n" + String.concat "\n" [ for id in item.Behind -> $"{maps[id]}:\n{lines id}" ] + $"\n\nWhat happens: {item.What}",
          $"Can somebody who stands at {item.Place} see or hear all that happens in these words? People may speak of other lands, and things may have come from there.",
          "all of it can be seen or heard there",
          "some of it happens days away")
      "short", yesNo true (fun item ->
          $"A storyteller shows this scene to people who stand at {item.Place}, in {maps[item.Land]}. {about item}\nThe scene: {item.What}",
          $"Does the scene show only what could be at {item.Place}, or right beside it? What people say about far places does not count.",
          "only what could be there",
          "it shows some other place") ]

for name, ask in ways |> List.filter (fun (name, _) -> only.IsNone || only = Some name) do
    let judged = [ for item in items -> item, ask item ]
    for item, odds in judged do
        printfn $"""{name} {item.Id} {item.Label} {item.Family}: {odds |> List.map (sprintf "%.3f") |> String.concat " "}"""
    for rule, share in [ "both", List.min; "mean", List.average ] do
        for least in [ 0.3; 0.5; 0.7; 0.9 ] do
            let caught label = judged |> List.filter (fun (item, odds) -> item.Label = label && share odds >= least) |> List.length
            printfn $"""  {name} {rule} {least}: found {caught "BACK"}, refused {caught "HERE"}"""
