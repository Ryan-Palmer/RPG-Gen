// #336: "does the page end with the party at the place?" on the 28 pages of the call's run, each without the call's
// paragraph (docs/design/player-paced.md §12). Needs Gemma in eval mode.
//   dotnet fsi --lib:.run/call-build -r:<each dll> spikes/events-336/there.fsx <run folder> <dry|out.jsonl>

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let run = args[0]
let out = args[1]

let rule =
    "You help run a D&D storybook game. Answer from the story's words only. The party is at a place only when the last page has them there at its end: not travelling toward it, not seeing it ahead, not in another place."

let question (place: string) (before: string) (page: string) (order: string list) =
    let options =
        Map
            [ "YES", "the party has got there and is there as the page ends"
              "NO", "they are still on the way, or somewhere else" ]

    String.concat
        "\n"
        [ yield $"The page before:\n{before}"
          yield $"The last page:\n{page}"
          yield $"As the last page ends, is the party at this place: {place}?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

type Start =
    { Run: string
      Scenario: string
      Seed: int
      Page: int }

let items =
    [ for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
          let row = JsonDocument.Parse(line).RootElement

          match row.TryGetProperty "Page" with
          | false, _ -> ()
          | true, element ->
              let set = row.GetProperty("Set").GetString()
              let index = row.GetProperty("Start").GetInt32()

              let start =
                  JsonSerializer.Deserialize<Start list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set))).[index]

              let saved =
                  match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
                  | Error error -> failwithf "%A" error
                  | Ok stories ->
                      stories
                      |> Seq.pick (fun (name, seed, pages) ->
                          if name = start.Scenario && seed = start.Seed then
                              Some(List.ofSeq pages)
                          else
                              None)

              let earlier = saved |> List.filter (fun page -> page.Number <= start.Page)
              let page =
                  Json.deserialize<Page> (element.GetRawText()) |> Result.defaultWith (failwithf "%A")

              // As the question would see it: the page before the call added its paragraph.
              let narration =
                  if row.GetProperty("Reason").GetString() = "written" then
                      page.Narration.Substring(0, page.Narration.TrimEnd().LastIndexOf "\n\n")
                  else
                      page.Narration

              let world = Evolve.ofPages earlier

              // The place the event waits at: where the start has the party, or where the travel line took them.
              let place =
                  if set = "fresh-set.json" then
                      world.Locations[world.PartyLocation].Name
                  else
                      let there = Evolve.ofPages (saved |> List.filter (fun one -> one.Number <= start.Page + 1))
                      there.Locations[there.PartyLocation].Name

              let previous = (List.last earlier).Narration

              yield set, index, place, question place previous narration ]

if out = "dry" then
    printfn "%d items" items.Length
    let _, _, _, ask = items.Head
    printfn "%s" (ask [ "YES"; "NO" ])
else
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()

    (task {
        for set, index, place, ask in items do
            do! ModelGuard.ensure (ModelGuard.live mode) "before a page"
            let clock = Diagnostics.Stopwatch.StartNew()
            let! odds = Shared.yesNoOdds engine "therecheck" rule ask CancellationToken.None

            File.AppendAllText(
                out,
                Json.serialize
                    {| Set = set
                       Start = index
                       Place = place
                       Yes = Notebook.yes odds
                       Odds = odds
                       Seconds = clock.Elapsed.TotalSeconds |}
                + "\n"
            )
    })
        .GetAwaiter()
        .GetResult()
