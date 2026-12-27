// #549 and #550 on the saved stories, no model. Writes what a reader needs to the ignored .run/549:
//   counted.txt: events counted as happened that no page was given (#549), with the pages that were read
//   ways.txt: pages that record a way (#550), whether code's sentence is on them, and the sentences that name the place
//   dotnet fsi spikes/told-549/count.fsx
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261225")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.map (fun (run, story) -> $"{run} {story.Scenario}/{story.Seed}", Saved.turns (run, story))
    |> List.ofSeq

let sentences (text: string) =
    Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?][""”']?)\s+") |> List.ofArray

let counted =
    [ for name, turns in stories do
          for index, turn in List.indexed turns do
              let arced = turn.Page.Arced |> Option.defaultValue []
              let given = turn.Page.Events |> List.choose (function BeatGiven(key, _) -> Some key | _ -> None)
              for event in arced do
                  match event, turn.After.Arc with
                  | BeatReached(key, _), Some arc when not (List.contains key given) ->
                      let beat = arc.Beats |> List.find (fun beat -> beat.Key = key)
                      let atPlace = StoryArc.placeOf arc beat = Some turn.After.PartyLocation
                      let placed = (StoryArc.placeOf arc beat).IsSome
                      let here = turns |> List.truncate (index + 1) |> List.rev |> List.takeWhile (fun other -> other.After.PartyLocation = turn.After.PartyLocation) |> List.rev
                      name, turn, beat, placed, atPlace, here
                  | _ -> () ]

File.WriteAllLines(".run/549/counted.txt",
    [ for name, turn, beat, placed, atPlace, here in counted do
          $"##### {name} page {turn.Page.Number} placed={placed} atPlace={atPlace} turn={beat.Turn}"
          $"EVENT: {beat.What}"
          for other in here |> List.rev |> List.truncate 8 |> List.rev do
              $"-- page {other.Page.Number}. Line: {other.Page.Input}"
              other.Page.Narration
          "" ])

let ways =
    [ for name, turns in stories do
          for turn in turns do
              for event in turn.Page.Events do
                  match event, turn.After.Arc with
                  | WayFound(key, words, _), Some arc ->
                      let beat = arc.Beats |> List.find (fun beat -> beat.Key = key)
                      match StoryArc.placeNeed arc.Cast beat with
                      | Some place -> name, turn, words, place
                      | None -> ()
                  | _ -> () ]

File.WriteAllLines(".run/549/ways.txt",
    [ for name, turn, words, place in ways do
          let verbatim = turn.Page.Narration.Contains(words.Trim())
          $"##### {name} page {turn.Page.Number} place={place.Name} verbatim={verbatim}"
          $"WORDS: {words}"
          $"LINE: {turn.Page.Input}"
          $"BEAT: {turn.Page.Beat}"
          for sentence in sentences turn.Page.Narration do
              if StoryArc.namesPlace place sentence then $"  > {sentence}"
          "" ])

printfn "%d stories; with a way %d" stories.Length (ways |> List.map (fun (name, _, _, _) -> name) |> List.distinct |> List.length)
printfn "counted, not given: %d; placed %d; at the place %d" counted.Length (counted |> List.filter (fun (_, _, _, placed, _, _) -> placed) |> List.length) (counted |> List.filter (fun (_, _, _, _, at, _) -> at) |> List.length)
printfn "given: %d" (stories |> List.sumBy (fun (_, turns) -> turns |> List.sumBy (fun turn -> turn.Page.Events |> List.filter _.IsBeatGiven |> List.length)))
printfn "ways %d, code's sentence on the page %d" ways.Length (ways |> List.filter (fun (_, turn, words, _) -> turn.Page.Narration.Contains(words.Trim())) |> List.length)
