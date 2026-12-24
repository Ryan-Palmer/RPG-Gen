// The judge's answers against the readers' marks (docs/design/picture-match.md section 1). No model.
// `dotnet fsi agree.fsx <judged.jsonl> <answers folder>`
open System
open System.IO
open System.Text.Json

let judged, answers =
    match fsi.CommandLineArgs |> List.ofArray with
    | [ _; judged; answers ] -> judged, answers
    | _ -> failwith "agree.fsx <judged.jsonl> <answers folder>"

let read file =
    File.ReadAllLines file
    |> Seq.filter (String.IsNullOrWhiteSpace >> not)
    |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement)
    |> List.ofSeq

/// The study's packs (spikes/picture-reading/pack.fsx) by run and story.
let packs =
    [ "a", "34-new/stories/bell-canals"
      "b", "34-new/stories/bell-night"
      "c", "34-new/stories/compass-trouble"
      "d", "34-new/stories/compass-woods"
      "e", "hilde-d2/stories/greyhollow-descent"
      "f", "hilde-d2/stories/greyhollow-trouble"
      "g", "img-base-a/stories/bell-trouble"
      "h", "img-base-a/stories/compass-shore"
      "i", "img-base-b/stories/bell-trouble-b"
      "j", "img-base-b/stories/compass-shore-b"
      "l", "style-watercolour/stories/bell-night"
      "m", "style-gouache/stories/compass-shore"
      "n", "style-ink-and-wash/stories/greyhollow-descent"
      "o", "style-illuminated/stories/bell-night" ]

let marks =
    packs
    |> List.collect (fun (pack, _) ->
        [ 1; 2 ]
        |> List.collect (fun reader ->
            read (Path.Combine(answers, $"{pack}-{reader}.jsonl"))
            |> List.map (fun line -> (pack, line.GetProperty("picture").ToString(), reader), line)))
    |> Map.ofList

type Answer =
    { Pack: string
      Page: string
      Question: string
      Sky: string
      Wrong: bool }

/// Does the judge call the picture wrong?
let wrong (line: JsonElement) =
    let share (word: string) = line.GetProperty("Shares").GetProperty(word).GetDouble()
    let weather = line.GetProperty("Weather").GetString()

    match line.GetProperty("Question").GetString() with
    | "stand" -> share "STAND" > 0.5
    | "inside" ->
        match line.GetProperty("Sky").GetString() with
        | "O" -> share "INSIDE" > 0.5
        | "C" -> share "OUTSIDE" > 0.5
        | _ -> false
    | "weather" ->
        let right =
            [ if weather.Contains "rain" || weather.Contains "drizzle" then "RAIN"
              if weather.Contains "fog" then "FOG" ]
            |> function
                | [] -> [ "CLEAR" ]
                | words -> words

        (right |> List.sumBy share) < 0.5
    | _ -> share "NO" > 0.5

let all =
    read judged
    |> List.filter (fun line -> line.GetProperty("Mass").GetDouble() >= 0.5)
    |> List.map (fun line ->
        let folder = line.GetProperty("Folder").GetString()

        { Pack = packs |> List.find (fun (_, story) -> folder.EndsWith story) |> fst
          Page = string (line.GetProperty("Page").GetInt32())
          Question = line.GetProperty("Question").GetString()
          Sky = line.GetProperty("Sky").GetString()
          Wrong = wrong line })

for question, key in [ "act", "moment"; "stand", "moment"; "place", "place"; "inside", "place"; "light", "light"; "weather", "light" ] do
    let rows =
        all
        |> List.filter (fun answer -> answer.Question = question && answer.Sky <> "E")
        |> List.map (fun answer ->
            answer,
            [ 1; 2 ]
            |> List.map (fun reader -> marks[(answer.Pack, answer.Page, reader)].GetProperty(key).GetInt32()))

    let fault = rows |> List.filter (snd >> List.forall ((<) 0))
    let sound = rows |> List.filter (snd >> List.forall ((=) 0))
    let bad = rows |> List.filter (snd >> List.contains 2)
    let hits (chosen: (Answer * int list) list) = chosen |> List.filter (fst >> _.Wrong) |> List.length
    let right = hits fault + sound.Length - hits sound

    printfn
        "%s (%s): agrees %d/%d (%.0f%%); catches %d/%d faults, %d/%d marked 2; false alarms %d/%d"
        question
        key
        right
        (fault.Length + sound.Length)
        (100.0 * float right / float (fault.Length + sound.Length))
        (hits fault)
        fault.Length
        (hits bad)
        bad.Length
        (hits sound)
        sound.Length
