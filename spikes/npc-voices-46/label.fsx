// Put the hand labels on the drawn pages (#46): evals/speakers/dev.jsonl, frozen. Labelled 22 Dec from the sheet alone,
// before the rules were run on any of these pages.
//   dotnet fsi label.fsx <items.jsonl> <out.jsonl>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"

open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions

let args = fsi.CommandLineArgs |> Array.tail
let quote = Regex "[\"“][^\"“”]+[\"”]"

/// Page of the sheet -> the person who speaks each of its quotes ("either": two answers are fair). Every other quote
/// is the narrator's: a party member, someone nobody named, or words that are no speech.
let labels =
    Map
        [ 1, [ "watchman" ]
          8, [ "vane" ]
          13, [ "customs-guard" ]
          15, [ "the-chapel-keeper"; "the-chapel-keeper" ]
          20, [ "salty-gull-crewman"; "salty-gull-crewman" ]
          21, [ "customs-guard" ]
          25, [ "customs-guard" ]
          34, [ "customs-officer" ]
          40, [ "doge-s-guard" ]
          44, [ "city-watchman" ]
          52, [ "either" ] // a gondolier drifts by; Captain Vane is a gondolier
          54, [ "messenger" ]
          60, [ "city-watchman" ]
          64, [ "silt-eye" ]
          68, [ "poacher" ]
          72, [ "either"; "either" ] // "a man" out of the pines, where the smugglers are
          74, [ "boatman"; "boatman" ]
          75, [ "elowen"; "elowen" ]
          76, [ "the-ferryman" ]
          77, [ "the-ferryman"; "the-ferryman" ]
          78, [ "silt-eye" ]
          82, [ "captain-vane" ]
          83, [ "old-marrow" ]
          85, [ "chapel-keeper"; "chapel-keeper" ]
          88, [ "kaelen"; "kaelen" ] ]

let labelled =
    File.ReadAllLines args[0]
    |> Array.mapi (fun index line ->
        let item = JsonNode.Parse(line).AsObject()
        let count = quote.Count(item["Narration"].GetValue<string>())

        let speakers = labels.TryFind index |> Option.defaultValue (List.replicate count "narrator")

        if speakers.Length <> count then
            failwith $"page {index}: {count} quotes, {speakers.Length} labels"

        item["Speakers"] <-
            JsonArray(speakers |> List.map (fun speaker -> JsonValue.Create speaker :> JsonNode) |> Array.ofList)

        item.ToJsonString())

File.WriteAllLines(args[1], labelled)
printfn $"{labelled.Length} pages"
