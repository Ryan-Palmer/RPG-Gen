// Arm Q of docs/design/event-place.md (#469): today's plans unchanged, then one closed question for each event, "where
// does this happen?", over the plan's places and the start, or none of them. Needs Gemma.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-place-469/asked.fsx <T.jsonl> <out.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine
open RPGGen.Engine.Shared

let private args = fsi.CommandLineArgs |> Array.skip 1
let private words = [ "ONE"; "TWO"; "THREE"; "FOUR"; "FIVE"; "SIX" ]
let private none = "NONE"

let private rule =
    "You read the plan of a story and say where one of its events happens. You answer with one word."

let private said (node: JsonElement) (name: string) =
    node.GetProperty(name).GetString() |> Option.ofObj |> Option.defaultValue ""

let private items (node: JsonElement) (name: string) = [ for item in node.GetProperty(name).EnumerateArray() -> item ]

let private question (plan: JsonElement) (event: JsonElement) (places: string list) =
    String.concat
        "\n"
        [ yield $"""THE STORY: {said plan "Throughline"}"""
          yield $"""THE START, where the party stands: {said plan "Start"}. {said plan "StartText"}"""
          yield "THE CAST:"
          for entry in items plan "Cast" do
              yield $"""- {said entry "Name"}: {said entry "Role"}"""
          yield ""
          yield $"""THE EVENT: {said event "What"}"""
          yield ""
          yield "Where does this event happen?"
          for word, place in List.zip (List.truncate places.Length words) places do
              yield $"{word}: {place}"
          yield $"{none}: at none of these places"
          yield "" ]

let private run () =
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    for line in File.ReadAllLines args[0] do
        let plan = JsonDocument.Parse(line).RootElement
        let start = said plan "Start"

        let places =
            (start
             :: [ for entry in items plan "Cast" do
                      if said entry "Kind" = "CastPlace" then
                          yield said entry "Name" ])
            |> List.distinct
            |> List.truncate words.Length

        let chosen =
            [ for event in items plan "Events" do
                  let answers = List.truncate places.Length words @ [ none ]

                  // Each order's odds, by place.
                  let odds =
                      [ for order in [ places; List.rev places ] do
                            let found, _ =
                                (askOdds engine "wherecheck" rule (question plan event order) answers CancellationToken.None)
                                    .Result

                            match found with
                            | Some found ->
                                yield
                                    Map.ofList
                                        [ for word, place in List.zip (List.truncate order.Length words) order do
                                              yield place, (found.TryFind word |> Option.defaultValue 0.0)
                                          yield "", (found.TryFind none |> Option.defaultValue 0.0) ]
                            | None -> () ]

                  let mean =
                      [ for place in places @ [ "" ] ->
                            place, (odds |> List.sumBy (fun found -> found[place])) / float (max 1 odds.Length) ]

                  let best, at = mean |> List.maxBy snd

                  yield
                      {| What = said event "What"
                         Turn = event.GetProperty("Turn").GetBoolean()
                         Act = event.GetProperty("Act").GetInt32()
                         Place = if best = "" then None else Some best
                         Odds = at |} ]

        let world = said plan "World"

        printfn
            "%s: %d of %d events given a place, %d at the start"
            world
            (chosen |> List.filter _.Place.IsSome |> List.length)
            chosen.Length
            (chosen |> List.filter (fun event -> event.Place = Some start) |> List.length)

        File.AppendAllText(args[1], Json.serialize {| World = world; Events = chosen |} + "\n")

run ()
