// #469: wordings of the closed question on a story's setting, scored against labels (surrounds-labels.tsv: the sorter's,
// with w03 a ship and w12 a mine counted as shut in; the four seen stories labelled by hand).
// dotnet build RPGGen.slnx, then: dotnet fsi spikes/act-journey/surrounds.fsx <plans.jsonl,...> <variant,...>
// `plans`: draft.fsx outputs, for each story's throughline. Needs Gemma.
#load "../refs.fsx"
#load "openings.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open Openings

let private args = fsi.CommandLineArgs |> Array.skip 1
let private here (name: string) = Path.Combine(__SOURCE_DIRECTORY__, name)
let private root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

let private specs =
    let briefs = RPGGen.Eval.BriefSet.loadTyped (Path.Combine(root, "evals", "briefs", "typed.json"))
    let item = briefs[0]
    let file = File.ReadAllText(here "worlds.json")

    dict
        [ yield! [ for name in [ "compass"; "bell"; "greyhollow" ] -> name, Samples.openings[name] ]
          yield item.Id, { (RPGGen.Eval.BriefSet.opening item).Value with Brief = Some item.Brief }
          for world in JsonDocument.Parse(file).RootElement.EnumerateArray() -> written world ]

let private throughlines =
    dict
        [ for path in args[0].Split ',' do
              for line in File.ReadAllLines path do
                  let item = JsonDocument.Parse(line).RootElement
                  let plan = item.GetProperty("Plan").GetString() |> Option.ofObj |> Option.defaultValue ""
                  let found = Regex.Match(plan, "THROUGHLINE: (.*)")
                  if found.Success then
                      item.GetProperty("Id").GetString() |> Option.ofObj |> Option.defaultValue "", found.Groups[1].Value.Trim() ]

let private closing (options: Map<string, string>) (order: string list) =
    [ yield! order |> List.map (fun word -> $"{word}: {options[word]}")
      yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

let private about (spec: Setup.OpeningSpec) =
    [ yield $"Genre: {spec.Bible.Genre}"
      yield $"It begins at {spec.StartName}: {spec.StartDescription}"
      match spec.Brief with
      | Some brief -> yield $"What it is about: {brief.Premise} {brief.MainQuest}"
      | None -> () ]

let private variants: Map<string, Setup.OpeningSpec -> string -> string list -> string> =
    Map
        [ // As built.
          "built",
          fun spec throughline order ->
              let options =
                  Map
                      [ "ONE", "it stays inside one building or one vessel"
                        "CITY", "it goes about one town or city and its edges"
                        "OPEN", "it goes out into open country, to places a journey away" ]

              String.concat
                  "\n"
                  ([ $"Genre: {spec.Bible.Genre}"
                     $"It begins at {spec.StartName}: {spec.StartDescription}"
                     $"The story: {throughline}"
                     "What lies round the start: where does this story go?" ]
                   @ closing options order)
          // About the start's surroundings, not the story's travels.
          "round",
          fun spec _ order ->
              let options =
                  Map
                      [ "ONE", "the start is inside, or aboard, one closed place: a building, a school, a ship, a train, a mine or a dungeon, and its other rooms or decks are round it"
                        "CITY", "the start is in a town, a city or a village, and its streets, shops and houses are round it"
                        "OPEN", "the start is out in the country or at sea's edge, and open land with places far apart is round it" ]

              String.concat "\n" (about spec @ [ "What lies round the start?" ] @ closing options order)
          // Where a day's walk would take the party.
          "leave",
          fun spec throughline order ->
              let options =
                  Map
                      [ "ONE", "no: the whole story happens within one building, vessel or mine"
                        "CITY", "only about the town: the whole story happens in one town or village and just outside it"
                        "OPEN", "yes: the story needs places half a day or more apart" ]

              String.concat
                  "\n"
                  (about spec
                   @ [ $"The story: {throughline}"; "Does this story need a road out of where it begins?" ]
                   @ closing options order) ]

let private labels =
    [ for line in File.ReadAllLines(here "surrounds-labels.tsv") ->
          let parts = line.Split '\t'

          parts[0],
          match parts[1] with
          | "building" -> Surrounds.Rooms
          | "town" -> Surrounds.Town
          | _ -> Surrounds.Country ]

let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private writer = ArcStep.writer (Shared.create http Llm.defaults)

for name in args[1].Split ',' do
    let answers =
        [ for id, label in labels do
              if throughlines.ContainsKey id then
                  let odds =
                      (writer.Surrounds (variants[name] specs[id] throughlines[id]) CancellationToken.None)
                          .GetAwaiter()
                          .GetResult()

                  id, label, StoryArc.surrounds odds, List.forall Option.isNone odds ]

    let count test = answers |> List.filter test |> List.length
    let right = count (fun (_, label, said, _) -> label = said)
    let costly = count (fun (_, label, said, _) -> label = Surrounds.Rooms && said = Surrounds.Country)
    let failed = count (fun (_, _, _, failed) -> failed)
    printfn "%s: %d of %d right; shut in called open %d; no answer %d" name right answers.Length costly failed

    for id, label, said, _ in answers do
        if label <> said then
            printfn "  %s: is %A, said %A" id label said
