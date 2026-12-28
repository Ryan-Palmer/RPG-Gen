/// #288: the way-again play test, the two arms side by side: what was told on the pages played on, whether the party
/// went there within two pages, the events given and the acts ended. No model.
/// dotnet fsi spikes/act-end-288/ways-play.fsx way-again-off way-again-on
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

// The page each story is played on from (evals/scenarios/way-again).
let private starts =
    Map
        [ "stuck-bell", 8
          "stuck-compass", 10
          "other-1-bell", 20
          "other-2-compass", 8
          "other-3-bell", 9
          "other-4-compass", 13 ]

for label in Array.skip 1 fsi.CommandLineArgs do
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    let stories = StoryJudge.readStories folder |> Result.defaultValue []
    printfn $"\n{label}"

    for story in stories do
        let pages = List.ofSeq story.Pages
        let from = starts[story.Scenario]

        let worlds =
            pages
            |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            |> List.tail
            |> Array.ofList

        let last = pages.Length - 1
        let played = [ from + 1 .. last ]
        printfn $"  {story.Scenario}: pages {from + 1} to {last}"

        for page in played do
            let world = worlds[page]
            let arc = world.Arc.Value

            for event in Evolve.pageEvents pages[page] do
                match event with
                | WayFound(key, _, _) ->
                    let beat = (StoryArc.tryBeat key arc).Value
                    let place = StoryArc.placeOf arc beat
                    let kind = if beat.Turn then "turning point" else "smaller"

                    let went =
                        [ page + 1 .. min last (page + 2) ]
                        |> List.tryFind (fun next -> Some worlds[next].PartyLocation = place)

                    let name = place |> Option.map (World.placeName world) |> Option.defaultValue "?"
                    printfn $"    p{page} way told ({kind}) to {name}; party there %A{went}"
                | BeatGiven(key, _) -> printfn $"    p{page} event given: {StoryArc.beatKey key}"
                | _ -> ()

        for act in worlds[last].Arc.Value.Acts do
            match act.Ended with
            | Some page when page > from -> printfn $"    act {act.Number} ENDED p{page}"
            | _ -> ()
