/// #288: won looks that told no way because a way to every waiting place had been told already. Act 1 only, over saved
/// stories of 37 pages or more, those that ended act 1 and those that did not. No model.
/// dotnet fsi spikes/act-end-288/spent.fsx <min pages> <run folder> ...
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let private minPages = int fsi.CommandLineArgs[1]

let private count (story: StoryJudge.Story) =
    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    worlds[pages.Length - 1].Arc
    |> Option.map (fun final ->
        let unended = final.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)

        let wonWithout =
            [ 1 .. pages.Length - 1 ]
            |> List.filter (fun page ->
                let world = worlds[page - 1]

                world.Combat.IsNone
                && pages[page].Round.IsNone
                && WayClue.won world pages[page].Rolls
                && (WayClue.told (Evolve.pageEvents pages[page])).IsNone
                && world.Arc
                   |> Option.exists (fun arc ->
                       arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)))

        let toTell (world: World) = StoryArc.wayToTell (fun _ -> true) world |> Option.isSome

        let spent =
            wonWithout
            |> List.filter (fun page ->
                let world = { worlds[page] with Combat = None }
                not (toTell world) && toTell { world with WaysFound = Set.empty })

        // For each such look: had the party gone to a place it was told the way to, after it was told?
        let went (page: int) =
            let world = worlds[page]
            let arc = world.Arc.Value

            let told =
                [ 1..page ]
                |> List.collect (fun number ->
                    Evolve.pageEvents pages[number]
                    |> List.choose (function
                        | WayFound(key, _, _) -> Some(key, number)
                        | _ -> None))

            told
            |> List.filter (fun (key, _) ->
                StoryArc.tryBeat key arc |> Option.exists (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone))
            |> List.exists (fun (key, number) ->
                let place = StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc)
                [ number..page ] |> List.exists (fun later -> Some worlds[later].PartyLocation = place))

        unended, wonWithout.Length, spent.Length, (spent |> List.filter went).Length)

let private counted =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              if story.Pages.Length >= minPages then
                  yield! Option.toList (count story) ]

for unended, group in counted |> List.groupBy (fun (unended, _, _, _) -> unended) do
    let kind = if unended then "act 1 not ended" else "act 1 ended"
    let won = group |> List.sumBy (fun (_, won, _, _) -> won)
    let spent = group |> List.sumBy (fun (_, _, spent, _) -> spent)
    let gone = group |> List.sumBy (fun (_, _, _, gone) -> gone)
    let met = group |> List.filter (fun (_, _, spent, _) -> spent >= 3) |> List.length

    printfn
        $"{kind}: stories {group.Length}; won looks that told no way {won}, way spent {spent} (had been to a told place {gone}); stories with 3 or more such {met}"
