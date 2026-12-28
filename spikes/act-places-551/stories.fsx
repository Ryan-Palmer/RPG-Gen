// #551: the marks of the four stories, and the blind cards of their events. No model.
// dotnet fsi spikes/act-places-551/stories.fsx <run folder's name>
#load "../refs.fsx"
open System
open System.IO
open System.Security.Cryptography
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval
let run = Path.Combine("I:/Repos/RPGGen/evals/runs", fsi.CommandLineArgs[1])
let hash (text: string) = SHA256.HashData(Text.Encoding.UTF8.GetBytes text) |> Convert.ToHexString
/// The events that the question was asked about, from the saved calls.
let asked =
    [ for file in Directory.GetFiles(Path.Combine(run, "stories"), "calls.jsonl", SearchOption.AllDirectories) do
          for line in File.ReadLines file do
              if line.Contains "WHERE THE PARTY STANDS NOW" then
                  let question = JsonDocument.Parse(line).RootElement.GetProperty("Question").GetString()
                  let after = question.Substring(question.IndexOf "THE EVENT: " + 11)
                  after.Substring(0, after.IndexOf '\n').Trim() ]
    |> Set.ofList
let stories =
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Ok found -> found |> List.map (fun (scenario, _, pages) -> scenario, List.ofSeq pages)
    | Error error -> failwith $"%A{error}"
let rows =
    [ for scenario, pages in stories do
          let events = [ for page in pages do for event in Evolve.pageEvents page do page, event ]
          let world = Evolve.ofPages pages
          let arc = world.Arc.Value
          let ends = events |> List.choose (function page, ActEnded(act, _) -> Some(act, page.Number) | _ -> None)
          let pushed = events |> List.choose (function page, BeatPushed(key, _) -> Some(StoryArc.beatKey key, page.Number) | _ -> None)
          printfn "%s: %d pages, acts ended %A, pushed %A" scenario pages.Length ends pushed
          for page, event in events do
              match event with
              | ActDetailed(number, beats, _) when number > 1 ->
                  let then' = Evolve.ofPages (pages |> List.takeWhile (fun other -> other.Number <= page.Number))
                  for beat in beats do
                      let now = StoryArc.tryBeat beat.Key arc |> Option.defaultValue beat
                      let place = StoryArc.placeOf arc now |> Option.map (fun id -> world.Locations[id].Name)
                      let way = if asked.Contains beat.What then "question" elif (StoryArc.placeNeed arc.Cast beat).IsNone then "none" else "plan or words"
                      let told =
                          now.Reached |> Option.bind (fun number -> pages |> List.tryFind (fun page -> page.Number = number))
                      printfn "  act %d %s [%s] at %A, reached %A, lost %A | %s" number (StoryArc.beatKey beat.Key) way place now.Reached now.Lost beat.What
                      {| Story = scenario; Act = number; What = beat.What; Way = way; Place = place; Told = told
                         Card =
                          String.concat "\n"
                              [ $"STORY: {arc.Throughline}"
                                $"HERE, where the party stands as the act begins: {then'.Locations[then'.PartyLocation].Name}. {then'.Locations[then'.PartyLocation].Description}"
                                "OTHER PLACES: " + String.Join(", ", then'.Locations.Values |> Seq.map _.Name |> Seq.filter ((<>) then'.Locations[then'.PartyLocation].Name))
                                $"EVENT: {beat.What}"
                                "THE PLACE: " + (place |> Option.defaultValue "-")
                                match told with
                                | Some page -> $"THE PAGE THAT TELLS IT: {page.Narration}"
                                | None -> () ] |}
              | _ -> () ]
let count test = rows |> List.filter test |> List.length
printfn "S1: %d events of acts 2 and 3, %d with no place" rows.Length (count (fun row -> row.Place.IsNone))
printfn "asked %d, placed by the question %d, of them told %d" (count (fun row -> row.Way = "question")) (count (fun row -> row.Way = "question" && row.Place.IsSome)) (count (fun row -> row.Way = "question" && row.Place.IsSome && row.Told.IsSome))
let cards = rows |> List.filter _.Place.IsSome |> List.sortBy (_.What >> hash)
File.WriteAllText(".run/551/stories.txt", cards |> List.mapi (fun index row -> $"##### CARD {index + 1}\n{row.Card}\n") |> String.concat "\n")
File.WriteAllLines(".run/551/stories-key.tsv", cards |> List.mapi (fun index row -> String.Join("\t", [ string (index + 1); row.Way; row.Story; Option.defaultValue "-" row.Place; string row.Told.IsSome; row.What ])))
