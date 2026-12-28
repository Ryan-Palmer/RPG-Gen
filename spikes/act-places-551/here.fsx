// #551: the sheet of events that the rule by words leaves, with where the party stands. No model. Writes .run/551/here.txt and here-key.tsv.
#load "words.fsx"
open System
open System.IO
open System.Security.Cryptography
open RPGGen.Core
open RPGGen.Eval
let hash (text: string) = SHA256.HashData(Text.Encoding.UTF8.GetBytes text) |> Convert.ToHexString
let placesOf (world: World) (arc: Arc) = [ yield! world.Locations.Values |> Seq.map _.Name; yield! arc.Cast |> List.filter (fun entry -> entry.Kind = CastPlace) |> List.map _.Name ] |> List.distinctBy (Words.bare >> _.ToLowerInvariant())
let card (world: World) (arc: Arc) (beat: Beat) =
    let here = world.Locations[world.PartyLocation]
    String.concat "\n"
        [ $"STORY: {arc.Throughline}"
          $"HERE: {here.Name}. {here.Description}"
          "OTHER PLACES: " + String.Join(", ", placesOf world arc |> List.filter ((<>) here.Name))
          "PEOPLE AND THINGS: " + String.Join("; ", arc.Cast |> List.filter (fun entry -> entry.Kind <> CastPlace) |> List.map (fun entry -> $"{entry.Name} ({entry.Role})"))
          $"EVENT: {beat.What}" ]
/// The same card for the question (ask.fsx): the places in the order the page fixes: here, next to here, the plan's, the rest of the world's.
let forQuestion (world: World) (arc: Arc) (beat: Beat) =
    let here = world.Locations[world.PartyLocation]
    {| Story = arc.Throughline; Here = here.Name; There = here.Description
       Cast = arc.Cast |> List.filter (fun entry -> entry.Name <> here.Name) |> List.map (fun entry -> $"{entry.Name}: {entry.Role}")
       Places =
        [ here.Name
          yield! here.Exits |> List.choose (fun way -> world.Locations.TryFind way.To |> Option.map _.Name)
          yield! arc.Cast |> List.filter (fun entry -> entry.Kind = CastPlace) |> List.map _.Name
          yield! world.Locations.Values |> Seq.map _.Name ]
        |> List.distinctBy (Words.bare >> _.ToLowerInvariant())
       What = beat.What |}
    |> fun row ->
        // The app's own list must be the one that was asked over.
        if StoryArc.placesFromHere world arc.Cast <> row.Places then printfn "OTHER LIST: %s" beat.What
        Text.Json.JsonSerializer.Serialize row
let left (world: World) (arc: Arc) (beat: Beat) = (StoryArc.placeNeed arc.Cast beat).IsNone && (Words.byWords (placesOf world arc) beat.What).IsNone
let stories =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(run, "pages.jsonl")
          if Path.GetFileName run >= "20261217" && Path.GetFileName run < "20261227-2330" && File.Exists file then
              yield! (try (match Images.readSet file with Ok found -> found |> List.map (fun (_, _, pages) -> List.ofSeq pages) | Error _ -> []) with _ -> []) ]
/// The events of acts 2 and 3 as play wrote them, and the turning points of stories of 20 pages or more. The last come first, as they were read.
let played =
    [ for pages in stories do
          for page, world in List.zip pages (Pacing.worldsOf pages) do
              for event in Evolve.pageEvents page do
                  match event, world.Arc with
                  | ActDetailed(number, beats, _), Some arc when number > 1 ->
                      for beat in beats do if left world arc beat then beat.What, "played", (card world arc beat, forQuestion world arc beat)
                  | _ -> () ]
    |> List.rev
let turns =
    [ for pages in stories do
          let world = Evolve.ofPages pages
          match world.Arc with
          | Some arc when pages.Length >= 20 ->
              for beat in arc.Beats do
                  if beat.Turn && beat.Act > 1 && left world arc beat then beat.What, "turn", (card world arc beat, forQuestion world arc beat)
          | _ -> () ]
    |> List.rev
let first (what, _, _) = what
let ofPlay = played |> List.distinctBy first
let rest = turns |> List.distinctBy first |> List.filter (fun row -> not (ofPlay |> List.exists (fun other -> first other = first row))) |> List.sortBy (first >> hash)
let shuffled = List.sortBy (fun row -> hash ("s" + first row))
let cards = ofPlay @ List.truncate (40 - ofPlay.Length) rest |> shuffled
/// The turning points that no reader has seen: the blind set for the question.
let blind = rest |> List.skip (40 - ofPlay.Length) |> shuffled
for name, some in [ "here", cards; "blind", blind ] do
    File.WriteAllText($".run/551/{name}.txt", some |> List.mapi (fun index (_, _, (text, _)) -> $"##### CARD {index + 1}\n{text}\n") |> String.concat "\n")
    File.WriteAllLines($".run/551/{name}-key.tsv", some |> List.mapi (fun index (what, kind, _) -> $"{index + 1}\t{kind}\t{what}"))
for name, some in [ "here", cards; "blind", blind ] do File.WriteAllLines($".run/551/{name}.jsonl", some |> List.map (fun (_, _, (_, row)) -> row))
printfn "played %d, turning points %d, cards %d" ofPlay.Length rest.Length cards.Length
printfn "blind %d" blind.Length
