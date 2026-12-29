/// #288: each time the party came to a place where an event of the act waited: was one told on that page, on the next,
/// or not at all, and did the party stand with a person a waiting event needs, away from its place. From the saved
/// pages. No model. dotnet fsi spikes/act-end-288/arrivals.fsx <label:scenario> ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private flags = [ "eventoffered"; "eventdue"; "eventpress" ]

for pair in Array.tail fsi.CommandLineArgs do
    let label, scenario =
        match pair.Split ':' with
        | [| label; scenario |] -> label, scenario
        | _ -> failwith pair

    let folder =
        Directory.GetDirectories("I:/Repos/RPGGen/evals/runs", "*-" + label) |> Array.sort |> Array.last

    let story =
        StoryJudge.readStories folder
        |> Result.defaultWith failwith
        |> List.find (fun story -> story.Scenario = scenario)

    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    let last = pages.Length - 1

    let waiting (page: int) =
        let arc = worlds[page].Arc.Value

        match arc.Acts |> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone) with
        | Some act ->
            arc.Beats
            |> List.filter (fun beat -> beat.Act = act.Number && beat.Reached.IsNone && beat.Lost.IsNone)
        | None -> []

    let told (page: int) =
        page <= last
        && Evolve.pageEvents pages[page]
           |> List.exists (function
               | BeatGiven _
               | BeatReached _ -> true
               | _ -> false)

    let arrivals =
        [ 1..last ]
        |> List.choose (fun page ->
            let here = worlds[page].PartyLocation

            let events =
                waiting (page - 1)
                |> List.filter (fun beat -> StoryArc.placeOf worlds[page - 1].Arc.Value beat = Some here)

            if here = worlds[page - 1].PartyLocation || events.IsEmpty then
                None
            else
                let fate =
                    if told page then "told on arrival"
                    elif told (page + 1) && worlds[page + 1].PartyLocation = here then "told next page"
                    elif page < last && worlds[page + 1].PartyLocation <> here then "untold, left at once"
                    else "untold, stayed"

                let shown =
                    flags
                    |> List.filter (fun flag ->
                        pages[page].Timings |> Map.tryFind flag |> Option.exists (fun value -> value > 0.0))

                let turnOnly = events |> List.forall (fun beat -> beat.Turn)

                let reach =
                    let arc = worlds[page].Arc.Value
                    StoryArc.turnInReach worlds[page] events.Head.Act arc

                let note =
                    if turnOnly && not reach then " (only the turning point, not in reach)"
                    elif worlds[page].Combat.IsSome then " (a fight)"
                    else ""

                Some($"p{page} {World.placeName worlds[last] here}: {fate} %A{shown}{note}", fate))

    let printed = arrivals |> List.map fst |> String.concat "; "

    // Pages with a person that a waiting event needs, at a place that is not that event's.
    let withPerson =
        [ 0..last ]
        |> List.collect (fun page ->
            let arc = worlds[page].Arc.Value
            let here = worlds[page].PartyLocation

            waiting page
            |> List.filter (fun beat -> StoryArc.placeOf arc beat <> Some here)
            |> List.collect (fun beat -> beat.Needs)
            |> List.choose (fun key -> StoryArc.tryCast key arc)
            |> List.choose (fun entry ->
                match StoryArc.entityOf entry with
                | Some(Character id) ->
                    World.tryCharacter id worlds[page]
                    |> Option.filter (fun person -> person.Life <> Dead && person.Location = here)
                    |> Option.map (fun person -> person.Name, page)
                | _ -> None))
        |> List.distinct
        |> List.countBy fst

    printfn $"{label}: {printed}"
    printfn $"    with a needed person away from the event's place: %A{withPerson}"
