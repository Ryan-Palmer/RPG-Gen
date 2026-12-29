/// #288: the built rule (`PartyMove.saysGoingTo`) on typed lines it was not written from: every typed line of the given
/// runs that names a known place other than the party's and has a word of going. The marks (key, place, moves or not) go to
/// the marks file, which is committed before anybody reads a line; the lines go to the lines file, which is not. No model.
/// dotnet fsi spikes/act-end-288/unseen.fsx <marks.tsv> <lines.tsv> <texts to leave out.tsv> <run folder> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private marks, private lines, private seenFile =
    fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let private going =
    Regex(
        @"(?i)\b(follows?|heads?|go(es)?|returns?|walks?|runs?|rush(es)?|moves?|continues?|makes? for|leaves?|travels?|sets? (out|off)|back to|towards?)\b"
    )

let private oneLine (text: string) = text.Replace('\n', ' ').Replace('\t', ' ')

let private seen = File.ReadAllLines seenFile |> Array.map (fun line -> line.Trim()) |> Set.ofArray

let private read (label: string) (story: StoryJudge.Story) =
    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    [ for number in 1 .. pages.Length - 1 do
          let before = worlds[number - 1]
          let words = oneLine pages[number].Input

          let named =
              before.Locations.Values
              |> Seq.map (fun place -> place.Id, StoryArc.bareName place.Name)
              |> Seq.filter (fun (place, name) ->
                  place <> before.PartyLocation && words.Contains(name, StringComparison.OrdinalIgnoreCase))
              |> Seq.sortByDescending (snd >> String.length)
              |> Seq.tryHead

          match named with
          | Some(place, _) when
              going.IsMatch words
              && not (seen.Contains(words.Trim()))
              && not (words.StartsWith "We go to ")
              && not (words.StartsWith "We go back to ")
              ->
              let moves = PartyMove.saysGoingTo (List.ofArray pages[0 .. number - 1]) before words place

              yield $"{label}/{story.Scenario}-s{story.Seed}\t{number}", moves, World.placeName before place, words
          | _ -> () ]

// A run folder, or a played story's own folder (story.json and pages.jsonl).
let private storiesOf (folder: string) =
    if File.Exists(Path.Combine(folder, "story.json")) then
        match Jsonl.read<Page>(Path.Combine(folder, "pages.jsonl")) with
        | Ok pages ->
            let story: StoryJudge.Story =
                { Scenario = "play"
                  Seed = 0
                  Pages = pages }

            [ story ]
        | Error error ->
            printfn $"not read {Path.GetFileName folder}: {error}"
            []
    else
        StoryJudge.readStories folder |> Result.defaultValue []

let private rows =
    [ for folder in Array.skip 4 fsi.CommandLineArgs do
          for story in storiesOf folder do
              yield! read (Path.GetFileName folder) story ]
    // A line that repeats counts once.
    |> List.distinctBy (fun (_, _, _, words) -> words)

File.WriteAllLines(marks, [ for key, moves, _, _ in rows -> $"{key}\t{moves}" ])
File.WriteAllLines(lines, [ for key, moves, place, words in rows -> $"{key}\t{moves}\t{place}\t{words}" ])
let private fired = rows |> List.filter (fun (_, moves, _, _) -> moves) |> List.length
printfn $"lines {rows.Length}, the rule moves {fired}"
