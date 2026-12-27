/// #469 step B, the reading before the run (docs/design/land-first.md section 7): 72 saved plans of our tales, with nearby
/// places sent and without, in one mixed pack for blind readers. No model.
///   dotnet fsi first-read.fsx pack <runs folder> <out folder>
///   dotnet fsi first-read.fsx score <out folder> <reader file>...     lines: number, YES|NO, NOTHING|COLOUR|REASON, words
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tables.Rows
open RPGGen.Engine

type Key = { Number: int; Tale: string; Sent: bool; Other: string }

let hash (words: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes words))

let tales =
    [ "compass", Samples.compass, Setting.Coast; "bell", Samples.drownedBell, Setting.City; "greyhollow", Samples.greyhollow, Setting.Under ]

let others (tale: string) (setting: Setting) =
    Regions.regions |> List.filter (fun row -> List.contains setting row.Settings) |> List.sortBy (fun row -> hash (tale + row.Id)) |> List.truncate 4

let planOf (arc: Arc) =
    let name (key: CastKey) = arc.Cast |> List.tryFind (fun entry -> entry.Key = key) |> Option.map _.Name |> Option.defaultValue "nobody"

    [ yield $"THE STORY: {arc.Throughline}"
      yield $"The question it answers: {arc.Ending}"
      yield $"It opens so: {arc.Opening.Situation}"
      for act in arc.Acts do
          let turn = arc.Beats |> List.tryFind (fun beat -> beat.Act = act.Number && beat.Turn) |> Option.map (fun beat -> $" It comes to this: {beat.What}") |> Option.defaultValue ""
          let owner = act.Front.Owner |> Option.map name |> Option.defaultValue "a danger that is nobody's plan"
          yield $"Act {act.Number}: {act.Question} Against them: {owner} ({act.Front.Wants}){turn}"
      yield "Its people, places and things:"
      for entry in arc.Cast do yield $"- {entry.Name}: {entry.Role}" ]
    |> String.concat "\n"

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail

match args with
| [ "pack"; runs; out ] ->
    /// Page 0 of every saved story of the two days, once for each plan.
    let plans =
        [ for day in [ "20261224*"; "20261225*" ] do
              for folder in Directory.GetDirectories(runs, day) do
                  for file in Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) do
                      // A run's own file holds all its stories, each page wrapped.
                      for line in File.ReadLines file do
                          if line.Contains "\"ArcDrafted\"" && line.Contains "\"StoryBegan\"" && not (line.Contains "\"BriefGiven\"") then
                              let words = match Text.Json.Nodes.JsonNode.Parse line with null -> line | node -> (match node["Page"] with null -> line | page -> page.ToJsonString())
                              match Json.deserialize<Page> words with
                              | Ok page -> page.Events
                              | Error problem -> eprintfn "%s: %s" file problem ]
        |> List.choose (fun events ->
            let title = events |> List.tryPick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None)
            let made = events |> List.choose (function LocationCreated place -> Some place.Name | _ -> None)
            let arc = events |> List.tryPick (function ArcDrafted arc -> Some arc | _ -> None)
            match tales |> List.tryFind (fun (_, spec, _) -> Some spec.Bible.Title = title), arc with
            | Some(tale, _, _), Some arc ->
                let names = Samples.ready[tale].Nearby |> List.map _.Name
                Some(tale, names |> List.forall (fun name -> List.contains name made), arc)
            | _ -> None)
        |> List.distinctBy (fun (_, _, arc) -> arc.Throughline)

    let drawn =
        [ for tale, spec, setting in tales do
              for sent in [ true; false ] do
                  let found = plans |> List.filter (fun (other, was, _) -> other = tale && was = sent) |> List.map (fun (_, _, arc) -> arc)
                  printfn "%s sent %b: %d plans" tale sent found.Length
                  for index, arc in found |> List.sortBy (fun arc -> hash arc.Throughline) |> List.truncate 12 |> List.indexed do
                      tale, spec, sent, (others tale setting)[index % 4], arc ]
        |> List.sortBy (fun (_, _, _, _, arc) -> hash ("pack" + arc.Throughline))

    Directory.CreateDirectory out |> ignore

    [ for index, (_, spec, _, other, arc) in List.indexed drawn do
          yield $"\n## {index + 1}\n\nTHE WORLD: {spec.Bible.Title}, {spec.Bible.Genre}. It starts at {spec.StartName}. {spec.StartDescription}\n\n{planOf arc}\n"
          yield $"""ANOTHER LAND: {other.Land} Its places: {other.Places |> List.map _.Name |> String.concat ", "}.""" ]
    |> fun lines -> File.WriteAllLines(Path.Combine(out, "pack.md"), lines)

    File.WriteAllLines(Path.Combine(out, "key.jsonl"), [ for index, (tale, _, sent, other, _) in List.indexed drawn -> Json.serialize { Number = index + 1; Tale = tale; Sent = sent; Other = other.Id } ])
    printfn "%d plans in the pack" drawn.Length

| "score" :: out :: readers ->
    let keys = File.ReadAllLines(Path.Combine(out, "key.jsonl")) |> Array.toList |> List.map (Json.deserialize<Key> >> Result.defaultWith failwith)
    let count (sent: bool) (answers: Map<int, string * string>) (what: string * string -> bool) = keys |> List.filter (fun key -> key.Sent = sent && what answers[key.Number]) |> List.length

    let read =
        [ for file in readers ->
              File.ReadAllLines file |> Array.toList |> List.filter (String.IsNullOrWhiteSpace >> not)
              |> List.map (fun line -> let cells = line.Split '\t' in int cells[0], (cells[1].Trim(), cells[2].Trim())) |> Map.ofList ]

    let reason = [ for answers in read -> count true answers (snd >> (=) "REASON"), count false answers (snd >> (=) "REASON") ]
    for (file, answers), (sent, without) in List.zip (List.zip readers read) reason do
        printfn "%s: %d answers; A REASON %d of 36 sent, %d without; NOTHING %d and %d; hangs together %d and %d" (Path.GetFileName file) answers.Count sent without
            (count true answers (snd >> (=) "NOTHING")) (count false answers (snd >> (=) "NOTHING")) (count true answers (fst >> (=) "YES")) (count false answers (fst >> (=) "YES"))
        for tale, _, _ in tales do
            let inTale sent = keys |> List.filter (fun key -> key.Tale = tale && key.Sent = sent && snd answers[key.Number] = "REASON") |> List.length
            printfn "   %s: %d and %d of 12" tale (inTale true) (inTale false)

    let sent, without = reason |> List.averageBy (fst >> float), reason |> List.averageBy (snd >> float)
    printfn "mean %.1f sent, %.1f without: %s" sent without (if sent < 18.0 || sent - without < 2.0 then "STOP" else "go on")
    match read with
    | [ one; two ] -> printfn "readers agree on the loss in %d of 72, on hanging together in %d" (keys |> List.filter (fun key -> snd one[key.Number] = snd two[key.Number]) |> List.length) (keys |> List.filter (fun key -> fst one[key.Number] = fst two[key.Number]) |> List.length)
    | _ -> ()
| _ -> failwith "pack or score"
