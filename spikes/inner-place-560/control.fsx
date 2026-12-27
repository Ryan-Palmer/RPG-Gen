// #560: the control. In the stories where events wait at their place: on how many pages that begin where an event waits does one come? No model.
//   dotnet fsi spikes/inner-place-560/control.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core

let given =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261225")
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.map (fun (run, story) -> $"{run} {story.Scenario}/{story.Seed}", Saved.turns (run, story))
    |> Seq.filter (fun (_, turns) -> turns |> List.exists (fun turn -> Evolve.pageEvents turn.Page |> List.exists _.IsBeatGiven))
    |> List.ofSeq

let keys world = StoryArc.atParty world |> List.map _.Key
let reached (turn: Saved.Turn) = Evolve.pageEvents turn.Page |> List.choose (function BeatReached(key, _) -> Some key | _ -> None)

/// One wait: an event, from the first page after which it waits where the party is, to the page on which the party has left. The pages it had, and the one it came on.
let waits (turns: Saved.Turn list) =
    turns
    |> List.indexed
    |> List.collect (fun (index, turn) ->
        let before = if index = 0 then [] else keys turns[index - 1].After
        let rest = turns |> List.skip (index + 1)
        [ for key in keys turn.After do
              if not (List.contains key before) then
                  let came = rest |> List.takeWhile (fun later -> List.contains key (keys later.Before)) |> List.tryFindIndex (fun later -> List.contains key (reached later))
                  let had = rest |> List.takeWhile (fun later -> List.contains key (keys later.Before)) |> List.length
                  {| Key = key; Had = had; Came = came |} ])

let all = given |> List.collect (snd >> waits) |> List.filter (fun wait -> wait.Had > 0)
let pages = given |> List.collect snd |> List.filter (fun turn -> not (keys turn.Before).IsEmpty)
printfn "%d stories; %d pages begin where an event waits, one comes on %d" given.Length pages.Length (pages |> List.filter (fun turn -> List.exists (fun key -> List.contains key (keys turn.Before)) (reached turn)) |> List.length)
printfn "%d waits with the party there for a page or more: %d came" all.Length (all |> List.filter _.Came.IsSome |> List.length)
for low, high in [ 1, 1; 2, 3; 4, 99 ] do
    let some = all |> List.filter (fun wait -> wait.Had >= low && wait.Had <= high)
    printfn "  had %d to %d pages: %d, came %d" low high some.Length (some |> List.filter _.Came.IsSome |> List.length)
printfn "came on page of the wait: %A" (all |> List.choose _.Came |> List.countBy ((+) 1) |> List.sort)
