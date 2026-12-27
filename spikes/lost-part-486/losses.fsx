// The saved losses that the new step would ask about (docs/design/lost-part.md, sets A and B): run, story, page. No model.
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261217" && Path.GetFileName run < "20261228" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> Path.GetFileName run, $"{story.Scenario}/{story.Seed}", List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun (_, _, pages) -> not pages.IsEmpty && pages.Head.Number = 0)
    |> Array.sortByDescending (fun (_, _, pages) -> pages.Length)
    |> Array.distinctBy (fun (_, _, pages) -> pages |> List.truncate 3 |> List.map _.Narration)

let answered (pages: Page list) =
    match LostPart.wanted pages, List.rev pages with
    | Some(beat, gone, _), last :: earlier ->
        true, List.rev ({ last with Arced = Some((last.Arced |> Option.defaultValue []) @ [ PartMoved(beat.Key, gone, last.Number, None, []) ]) } :: earlier)
    | _ -> false, pages

let hasLoss (pages: Page list) = pages |> List.exists (Evolve.pageEvents >> List.exists _.IsBeatGone)
let lossy, clean = stories |> Array.partition (fun (_, _, pages) -> hasLoss pages)
let rows =
    [ for run, key, pages in lossy do
          let _, found =
              pages
              |> List.fold (fun (sofar, found) page ->
                  let asks, sofar = answered (sofar @ [ page ])
                  sofar, (if asks then found @ [ page.Number ] else found)) ([], [])
          for page in found do $"{run}\t{key}\t{page}" ]
File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, "losses.tsv"), rows)
printfn "stories with a loss %d, deaths to ask about %d" lossy.Length rows.Length
// A1: nothing is asked in a story with no loss (every page of it).
let wrong = clean |> Array.Parallel.sumBy (fun (_, _, pages) -> [ 1 .. pages.Length ] |> List.sumBy (fun count -> if (LostPart.wanted (List.truncate count pages)).IsSome then 1 else 0))
printfn "stories with no loss %d, pages where something is asked %d" clean.Length wrong
