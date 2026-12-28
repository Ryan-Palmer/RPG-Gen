// Base rates for docs/design/clue-moves.md section 1: how often a waiting event of the act in play happens later, and how many pages are in a fight.
#load "../refs.fsx"
open System.IO
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261217" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match RPGGen.Eval.StoryJudge.readStories run with
            | Ok found -> [| for story in found -> List.ofSeq story.Pages |]
            | Error _ -> [||]
        with _ -> [||])
    |> Array.filter (fun pages -> pages.Length > 6 && pages.Head.Number = 0)
    |> Array.sortByDescending _.Length
    |> Array.distinctBy (List.truncate 3 >> List.map _.Narration)
    |> Array.filter (fun pages -> (Evolve.ofPages pages).Arc.IsSome)

let fights = stories |> Array.Parallel.map (fun pages -> [ for number in 2 .. pages.Length -> pages[number - 1].Round.IsSome || Aftermath.outsidePlot (List.truncate number pages) ])
printfn "pages in a fight or just after: %d of %d" (fights |> Seq.collect id |> Seq.filter id |> Seq.length) (fights |> Seq.sumBy List.length)

/// In a story with somebody turned: the events of the plan that need them, and the others that waited on that page.
let rows =
    [ for pages in stories do
          let worlds = Pacing.worldsOf pages
          let final = (List.last worlds).Arc.Value
          for before, after in List.pairwise worlds do
              match before.Arc, after.Arc with
              | Some _, Some arc ->
                  let turned =
                      after.Characters.Values
                      |> Seq.filter (fun now ->
                          match before.Characters.TryFind now.Id with
                          | Some was -> (now.Life <> Dead && now.Attitude = Hostile && was.Attitude <> Hostile) || (now.Tags.Contains "fled" && not (was.Tags.Contains "fled"))
                          | None -> false)
                      |> Seq.map (fun who -> EntityRef.Character who.Id)
                      |> Set.ofSeq
                  let waiting = arc.Beats |> List.filter StoryArc.waiting
                  let needs (beat: Beat) = beat.Needs |> List.exists (fun key -> StoryArc.tryCast key arc |> Option.bind StoryArc.entityOf |> Option.exists turned.Contains)
                  if waiting |> List.exists needs then
                      let now = StoryArc.current arc |> Option.map _.Number
                      for beat in waiting do
                          needs beat, Some beat.Act = now, (StoryArc.tryBeat beat.Key final |> Option.exists _.Reached.IsSome)
              | _ -> () ]
for needing in [ true; false ] do
    for inPlay in [ true; false ] do
        let group = rows |> List.filter (fun (needs, now, _) -> needs = needing && now = inPlay)
        printfn "needs somebody turned %b, act in play %b: %d of %d happened later" needing inPlay (group |> List.filter (fun (_, _, reached) -> reached) |> List.length) group.Length
