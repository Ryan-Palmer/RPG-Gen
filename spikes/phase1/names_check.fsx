open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let substring (name: string) (id: string) (text: string) =
    let lowered = text.ToLowerInvariant()
    lowered.Contains id || name.ToLowerInvariant().Split(' ', System.StringSplitOptions.RemoveEmptyEntries) |> Array.exists (fun word -> word.Length >= 3 && lowered.Contains word)

let skipped = set [ "the"; "and"; "of" ]
let wholeWords (name: string) (id: string) (text: string) =
    let lowered = text.ToLowerInvariant()
    let words = Regex.Matches(lowered, "[a-z0-9]+") |> Seq.map _.Value |> Set.ofSeq
    let nameWords = Regex.Matches(name.ToLowerInvariant(), "[a-z0-9]+") |> Seq.map _.Value |> Seq.filter (fun word -> word.Length >= 3 && not (skipped.Contains word))
    lowered.Contains id || nameWords |> Seq.exists (fun word -> words.Contains word || words.Contains(word + "s") || words.Contains(word + "es"))

// Every (character name, id, text) pair the rules test: attack intents and player inputs, with every character in that story.
let pairs =
    Directory.GetFiles("I:/Repos/RPGGen/evals/runs", "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.collect (fun path ->
        File.ReadLines path
        |> Seq.scan (fun (key, characters: Map<string, string>, _) line ->
            let record = JsonDocument.Parse(line).RootElement
            let page = record.GetProperty "Page"
            let storyKey = record.GetProperty("Scenario").GetString() + string (record.GetProperty("Seed").GetInt32())
            let characters = if storyKey = key then characters else Map.empty
            let characters =
                page.GetProperty("Events").EnumerateArray()
                |> Seq.choose (fun event -> match event.TryGetProperty "CharacterCreated" with | true, created -> Some created | _ -> None)
                |> Seq.fold (fun (known: Map<string, string>) created -> known.Add(created.GetProperty("Id").GetString(), created.GetProperty("Name").GetString())) characters
            let texts = page.GetProperty("Input").GetString() :: (page.GetProperty("Actions").EnumerateArray() |> Seq.map (fun action -> action.GetProperty("Intent").GetString()) |> Seq.toList)
            storyKey, characters, [ for KeyValue(id, name) in characters do for text in texts do yield name, id, text ])
            ("", Map.empty, [])
        |> Seq.collect (fun (_, _, found) -> found))
    |> Seq.toList

let changed = pairs |> List.filter (fun (name, id, text) -> substring name id text <> wholeWords name id text)
printfn "%d pairs, %d change" pairs.Length changed.Length
changed |> List.countBy (fun (name, _, text) -> name, (substring name "" text)) |> List.sortByDescending snd |> List.truncate 5 |> ignore
changed |> List.truncate 25 |> List.iter (fun (name, _, text) -> printfn "  %s | %s" name (text.Substring(0, min 90 text.Length)))
printfn "--- names without a leading The"
let rest = changed |> List.filter (fun (name, _, _) -> not (name.StartsWith "The "))
printfn "%d; old named -> new not: %d; old not -> new named: %d" rest.Length (rest |> List.filter (fun (n, i, t) -> substring n i t) |> List.length) (rest |> List.filter (fun (n, i, t) -> wholeWords n i t) |> List.length)
rest |> List.distinctBy (fun (n, _, t) -> n, t) |> List.truncate 40 |> List.iter (fun (name, id, text) -> printfn "  %b->%b %s | %s" (substring name id text) (wholeWords name id text) name (text.Substring(0, min 80 text.Length)))
printfn "--- party members"
let party = set [ "Mira"; "Bram"; "Hilde"; "Pip"; "Fenn"; "Ysolde" ]
changed |> List.filter (fun (name, _, _) -> party.Contains name) |> List.distinctBy (fun (n, _, t) -> n, t) |> List.iter (fun (name, id, text) -> printfn "  %b->%b %s | %s" (substring name id text) (wholeWords name id text) name text)
