// #437 offline (no model): do an event's own words tell whether the page has it? Reads the three live runs of #338 and
// #439 (ignored, .run/): each told page beside its event, each `quiet` page beside the event of its place, and each event
// beside the told pages of every other place. Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/night-437/count.fsx [bar] [folder]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let read<'T> (row: JsonElement) (name: string) =
    match Json.deserialize<'T> (row.GetProperty(name).GetRawText()) with
    | Ok value -> value
    | Error error -> failwith error

let firstPages (folder: string) =
    [ for half in [ "half0.jsonl"; "half1.jsonl" ] do
          for line in File.ReadAllLines(Path.Combine(".run", folder, half)) do
              let row = JsonDocument.Parse(line).RootElement

              match row.TryGetProperty "Turn" with
              | true, turn when turn.GetInt32() = 1 && fst (row.TryGetProperty "Page") ->
                  let told =
                      match row.TryGetProperty "Told" with
                      | true, told when told.ValueKind = JsonValueKind.Object -> Some(read<NightEvent> row "Told")
                      | _ -> None

                  row.GetProperty("Start").GetInt32(), row.GetProperty("Arm").GetString(), told, read<Page> row "Page"
              | _ -> () ]

/// The first five letters of each word of four or more that is not a stop word: "scraping" and "scrape" are one.
let stems (text: string) =
    Pacing.words text
    |> Seq.filter (fun word -> word.Length >= 4 && not (Pacing.stopWords.Contains word))
    |> Seq.map (fun word -> word[..4])
    |> Set.ofSeq

/// What the page says after its first paragraph, where the party still makes camp and falls asleep; all of a page of one.
let afterSleep (text: string) =
    match text.Split("\n\n", 2) with
    | [| _; rest |] when rest.Trim() <> "" -> rest
    | _ -> text

/// The event's words that the page has too, and all of the event's.
let shared (night: NightEvent) (page: Page) =
    let words = stems night.What
    Set.intersect words (stems (afterSleep page.Narration)), words

/// Set on the first two runs, before #439's was read by this check.
let bar = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.map float |> Option.defaultValue 0.2
let folders = if fsi.CommandLineArgs.Length > 2 then [ fsi.CommandLineArgs[2] ] else [ "night-338"; "night-338b" ]

for folder in folders do
    let pages = firstPages folder

    let told =
        pages |> List.choose (fun (start, arm, night, page) -> night |> Option.map (fun night -> start, night, page))

    let show (label: string) items =
        let scored =
            items
            |> List.map (fun (start, night, page) ->
                let both, words = shared night page
                float both.Count / float words.Count, both.Count, words.Count, start, both)
            |> List.sortBy (fun (share, _, _, _, _) -> share)

        let line = scored |> List.map (fun (share, _, _, _, _) -> $"{share:F2}") |> String.concat " "
        let under = scored |> List.filter (fun (share, _, _, _, _) -> share < bar) |> List.length
        printfn "%d under %.2f" under bar
        printfn "%s %s (%d): %s" folder label items.Length (if items.Length > 60 then "" else line)
        scored

    for share, both, words, start, which in show "told" told |> List.truncate 4 do
        printfn "    place %d: %d of %d, %.2f %s" start both words share (String.concat " " which)

    let quiet =
        [ for start, arm, _, page in pages do
              if arm = "quiet" then
                  for other, night, _ in told do
                      if other = start then
                          start, night, page ]

    for share, both, words, start, which in show "quiet" quiet |> List.rev |> List.truncate 4 do
        printfn "    place %d: %d of %d, %.2f %s" start both words share (String.concat " " which)

    let others =
        [ for start, night, _ in told do
              for other, _, page in told do
                  if other <> start then
                      start, night, page ]

    let scored = show "other places" others

    for bar in [ 0.05; 0.1; 0.15; 0.2; 0.25 ] do
        let under = scored |> List.filter (fun (share, _, _, _, _) -> share < bar) |> List.length
        printfn "    under %.2f: %d of %d" bar under scored.Length
