/// #455, #450, offline: the things play would ask about, each with its world, line and plan, for ask.fsx. No model.
///   dotnet fsi prep.fsx pages <since> <out.jsonl>              saved story pages (mark 6)
///   dotnet fsi prep.fsx lost <run>=<set>,... <out.jsonl>       saved answers of the lost sets (mark 5)
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let row (key: string) (world: World) (thing: Item) (input: string) (beat: string) (narration: string) =
    {| Key = key; World = world; Thing = Id.item thing.Id; Input = input; Beat = beat; Narration = narration |}

let pages (since: string) =
    load (fun name -> name.StartsWith "2026" && String.CompareOrdinal(name, since) >= 0 && not (name.Contains "blind3" || name.Contains "-b3-"))
    |> List.filter _.Page.Round.IsNone
    |> List.distinctBy (fun turn -> turn.Scenario, turn.Page.Narration, turn.Page.Beat)
    |> List.collect (fun turn ->
        Placed.asked turn.Before turn.Page.Actions turn.Page.Input turn.Page.Requested
        |> List.map (fun thing -> row $"{turn.Run}/{turn.Scenario}/s{turn.Seed}/p{turn.Page.Number}" turn.Before thing turn.Page.Input turn.Page.Beat turn.Page.Narration))

/// Each saved answer: its thing (the label's, or on a mishap whatever play would ask about), and whether an op moved it.
let lost (pairs: string) =
    [ for pair in pairs.Split ',' do
          let run, set = let parts = pair.Split '=' in parts[0], parts[1]
          use file = JsonDocument.Parse(File.ReadAllText(SetRun.labelled set))
          let groups =
              [ for item in file.RootElement.GetProperty("items").EnumerateArray() -> string (item.GetProperty("input").GetString()), string (item.GetProperty("group").GetString()) ]
              |> Map.ofList

          for line in File.ReadAllLines(Path.Combine(runs, run, "outcomes.jsonl")) do
              use outcome = JsonDocument.Parse line
              let root = outcome.RootElement
              let item = root.GetProperty "Item"
              let read name = match Json.deserialize (root.GetProperty(name: string).GetRawText()) with Ok value -> value | Error error -> failwith error
              let input = string (item.GetProperty("Input").GetString())
              let world = Fixtures.world (string (item.GetProperty("Fixture").GetString()))
              let actions: PlannedAction list = match Json.deserialize (item.GetProperty("Actions").GetRawText()) with Ok value -> value | Error error -> failwith error
              let ops: Op list = read "Ops"
              let labels = [ for label in item.GetProperty("Labels").EnumerateArray() -> string (label.GetString()) ]
              let ok = [ for result in root.GetProperty("Results").EnumerateArray() -> result[1].GetBoolean() ] |> List.forall id
              let asked = Placed.asked world actions input ops
              let label = String.Join("+", labels)
              printfn "%s | %s | r%d | %s | op right %b | asked %s" set groups[input] (root.GetProperty("Repeat").GetInt32()) label ok (asked |> List.map (_.Id >> Id.item) |> String.concat ",")
              for thing in asked do
                  yield row $"{set}/{groups[input]}/{label}/{ok}" world thing input (string (root.GetProperty("Beat").GetString())) "" ]

let rows = match fsi.CommandLineArgs[1] with "pages" -> pages fsi.CommandLineArgs[2] | _ -> lost fsi.CommandLineArgs[2]
File.WriteAllLines(fsi.CommandLineArgs[3], rows |> List.map Json.serialize)
printfn "%d things" rows.Length
