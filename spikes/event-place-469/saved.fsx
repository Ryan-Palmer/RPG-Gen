// Arm Q on the rehearsal stories' events with no place (docs/design/event-place.md, reported only): the same closed
// question, with the places the world had at the story's start besides the cast's. Needs Gemma.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-place-469/saved.fsx <run folder>...
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Shared
open RPGGen.Eval

let private words = [ "ONE"; "TWO"; "THREE"; "FOUR"; "FIVE"; "SIX" ]
let private engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let private rule =
    "You read the plan of a story and say where one of its events happens. You answer with one word."

for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error e -> failwithf "%A" e
    | Ok found ->
        for scenario, seed, pages in found do
            let pages = List.ofSeq pages
            let first = Evolve.ofPages (List.truncate 1 pages)
            let arc = (Evolve.ofPages pages).Arc.Value
            let start = first.Locations[first.PartyLocation]

            let known =
                [ yield start.Name
                  for place in first.Locations.Values do
                      yield place.Name
                  for entry in arc.Cast do
                      if entry.Kind = CastPlace then
                          yield entry.Name ]
                |> List.distinct
                |> List.truncate words.Length

            for beat in StoryArc.beatsOf 1 arc do
                if (StoryArc.placeOf arc beat).IsNone then
                    let question (order: string list) =
                        String.concat
                            "\n"
                            [ yield $"THE STORY: {arc.Throughline}"
                              yield $"THE START, where the party stands: {start.Name}. {start.Description}"
                              yield "THE CAST:"
                              for entry in arc.Cast do
                                  yield $"- {entry.Name}: {entry.Role}"
                              yield ""
                              yield $"THE EVENT: {beat.What}"
                              yield ""
                              yield "Where does this event happen?"
                              for word, place in List.zip (List.truncate order.Length words) order do
                                  yield $"{word}: {place}"
                              yield "NONE: at none of these places"
                              yield "" ]

                    let odds =
                        [ for order in [ known; List.rev known ] do
                              let answers = List.truncate order.Length words @ [ "NONE" ]

                              let found, _ =
                                  (askOdds engine "wherecheck" rule (question order) answers CancellationToken.None)
                                      .Result

                              for found in Option.toList found do
                                  yield
                                      Map.ofList
                                          [ for word, place in List.zip (List.truncate order.Length words) order do
                                                yield place, (found.TryFind word |> Option.defaultValue 0.0)
                                            yield "none", (found.TryFind "NONE" |> Option.defaultValue 0.0) ] ]

                    let best =
                        known @ [ "none" ]
                        |> List.maxBy (fun place -> odds |> List.sumBy (fun found -> found[place]))

                    printfn "%s %s: %s | %s  [of %s]" (string scenario) (string seed) best beat.What (String.concat "; " known)
