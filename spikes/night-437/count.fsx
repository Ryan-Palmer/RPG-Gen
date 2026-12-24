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
                snd (Night.shares night page.Narration), start)
            |> List.sort

        let line = scored |> List.map (fun (share, _) -> $"{share:F2}") |> String.concat " "
        let under = scored |> List.filter (fun (share, _) -> share < bar) |> List.length
        printfn "%d under %.2f" under bar
        let lost = items |> List.filter (fun (_, night, page) -> Night.leftOut night page.Narration) |> List.length
        let camps = items |> List.map (fun (_, night, page) -> fst (Night.shares night page.Narration))
        printfn "%d left out by the app's rule; the most that a first paragraph has: %.2f" lost (if camps.IsEmpty then 0.0 else List.max camps)
        printfn "%s %s (%d): %s" folder label items.Length (if items.Length > 60 then "" else line)
        scored

    show "told" told |> ignore

    let quiet =
        [ for start, arm, _, page in pages do
              if arm = "quiet" then
                  for other, night, _ in told do
                      if other = start then
                          start, night, page ]

    show "quiet" quiet |> ignore

    let others =
        [ for start, night, _ in told do
              for other, _, page in told do
                  if other <> start then
                      start, night, page ]

    let scored = show "other places" others

    for bar in [ 0.05; 0.1; 0.15; 0.2; 0.25 ] do
        let under = scored |> List.filter (fun (share, _) -> share < bar) |> List.length
        printfn "    under %.2f: %d of %d" bar under scored.Length
