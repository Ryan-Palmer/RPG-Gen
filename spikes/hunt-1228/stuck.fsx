// An act whose every event is lost: no turning point, and none that could take its place (#486). It can never end. No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261220"
let rows =
    System.IO.Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun f -> System.IO.Path.GetFileName f >= from)
    |> Array.sort
    |> Array.Parallel.collect (fun f ->
        match RPGGen.Eval.StoryJudge.readStories f with
        | Error _ -> [||]
        | Ok stories ->
            stories
            |> List.choose (fun story ->
                try
                    let pages = story.Pages |> List.indexed |> List.takeWhile (fun (i, p) -> i = p.Number) |> List.map snd
                    let world = Evolve.ofPages pages
                    world.Arc
                    |> Option.filter _.Closed.IsNone
                    |> Option.bind (fun arc ->
                        StoryArc.current arc
                        |> Option.map (fun act ->
                            let beats = StoryArc.beatsOf act.Number arc
                            let turns, smaller = beats |> List.partition _.Turn
                            // How many of the act's people each event needs: does one person's death take them all?
                            let people = arc.Cast |> List.filter (fun entry -> entry.Kind = CastPerson) |> List.map _.Key
                            let waiting = beats |> List.filter StoryArc.waiting
                            let oneForAll =
                                not waiting.IsEmpty
                                && people |> List.exists (fun key -> waiting |> List.forall (fun beat -> List.contains key beat.Needs))
                            let turnLost = not turns.IsEmpty && turns |> List.forall _.Lost.IsSome
                            {| Run = System.IO.Path.GetFileName f; Story = $"{story.Scenario}/{story.Seed}"; Pages = pages.Length; Act = act.Number
                               TurnLost = turnLost
                               Stuck = turnLost && not (smaller |> List.exists StoryArc.waiting)
                               LostOn = turns |> List.tryLast |> Option.bind _.Lost
                               OneForAll = oneForAll |}))
                with _ -> None)
            |> Array.ofList)
printfn "stories with an act in play: %d" rows.Length
printfn "whose waiting events all need one person: %d" (rows |> Array.filter _.OneForAll |> Array.length)
let lost = rows |> Array.filter _.TurnLost
printfn "turning point lost: %d, of these stuck: %d" lost.Length (lost |> Array.filter _.Stuck |> Array.length)
for row in lost do printfn "  %s %s act %d, %d pages, lost on %A, stuck %b" row.Run row.Story row.Act row.Pages row.LostOn row.Stuck
