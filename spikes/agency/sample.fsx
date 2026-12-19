// #232: sample turn pages from saved story runs for the hand-labelled agency set (no model).
// dotnet fsi spikes/agency/sample.fsx <runsRoot> <seed> <count> <run>[,<run>...] > out.txt
open System
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs |> Array.skip 1
let root, seed, count, runs = args[0], int args[1], int args[2], args[3].Split ','

let isRound (page: JsonElement) =
    page.GetProperty("Events").EnumerateArray()
    |> Seq.exists (fun event ->
        event.ValueKind = JsonValueKind.Object
        && event.EnumerateObject() |> Seq.exists (fun prop -> prop.Name.Contains "Round" || prop.Name.Contains "Fight"))

let text (page: JsonElement) (name: string) =
    match page.TryGetProperty name with
    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
    | _ -> ""

let pages =
    [ for run in runs do
          for line in File.ReadAllLines(Path.Combine(root, run, "pages.jsonl")) do
              if line.Trim() <> "" then
                  let doc = JsonDocument.Parse line
                  let saved = doc.RootElement
                  let page = saved.GetProperty "Page"

                  if text page "Input" <> "" && page.GetProperty("Number").GetInt32() > 0 && not (isRound page) then
                      run, saved.GetProperty("Scenario").GetString(), saved.GetProperty("Seed").GetInt32(), page ]

let rng = Random seed
// With a fifth argument (a key file of {Scenario, Seed, Page}), those pages in the key's order instead of a sample.
let chosen =
    if args.Length > 4 then
        JsonDocument.Parse(File.ReadAllText args[4]).RootElement.EnumerateArray()
        |> Seq.toList
        |> List.choose (fun item ->
            pages
            |> List.tryFind (fun (_, scenario, seed, page) ->
                scenario = item.GetProperty("Scenario").GetString()
                && seed = item.GetProperty("Seed").GetInt32()
                && page.GetProperty("Number").GetInt32() = item.GetProperty("Page").GetInt32()))
    else
        // AGENCY_EXCLUDE: a labels file whose pages (Scenario, Seed, Page, Run) are left out of the sample.
        let excluded =
            match Environment.GetEnvironmentVariable "AGENCY_EXCLUDE" with
            | null
            | "" -> []
            | file ->
                JsonDocument.Parse(File.ReadAllText file).RootElement.GetProperty("Items").EnumerateArray()
                |> Seq.map (fun item ->
                    item.GetProperty("Run").GetString(),
                    item.GetProperty("Scenario").GetString(),
                    item.GetProperty("Seed").GetInt32(),
                    item.GetProperty("Page").GetInt32())
                |> Seq.toList

        pages
        |> List.filter (fun (run, scenario, seed, page) ->
            not (List.contains (run, scenario, seed, page.GetProperty("Number").GetInt32()) excluded))
        |> List.sortBy (fun _ -> rng.Next())
        |> List.truncate count

chosen
|> List.iteri (fun index (run, scenario, seed, page) ->
    let actions =
        page.GetProperty("Actions").EnumerateArray()
        |> Seq.map (fun action -> $"""{action.GetProperty("Actor").GetString()}: {action.GetProperty("Intent").GetString()}""")
        |> String.concat " | "

    let rolls =
        page.GetProperty("Rolls").EnumerateArray()
        |> Seq.map (fun roll ->
            let prop = roll.EnumerateObject() |> Seq.head
            match prop.Value.TryGetProperty "success" with
            | true, ok -> $"""{prop.Name} {prop.Value.GetProperty("actor").GetString()} {(if ok.GetBoolean() then "success" else "FAIL")}"""
            | _ -> prop.Name)
        |> String.concat "; "

    printfn "=== %d | %s | %s %d p%d" (index + 1) run scenario seed (page.GetProperty("Number").GetInt32())
    printfn "INPUT: %s" (text page "Input")
    printfn "INTENTS: %s" actions
    printfn "ROLLS: %s" rolls
    printfn "BEAT: %s" (text page "Beat")
    printfn "NARRATION: %s\n" ((text page "Narration").Replace("\n", " ")))
