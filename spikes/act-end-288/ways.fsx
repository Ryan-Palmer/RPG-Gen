/// #288: for each act still open at the end of a saved story, was the party told the way to its turning point, and when
/// did it stand in reach? From the saved pages. No model.
/// dotnet fsi spikes/act-end-288/ways.fsx <run label> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

for label in Array.skip 1 fsi.CommandLineArgs do
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    let pages = (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let last = pages.Length - 1
    let arc = worlds[last].Arc.Value

    match arc.Acts |> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone) with
    | None -> printfn $"\n{label}: no act open"
    | Some act ->
        let turn = StoryArc.turnOf act.Number arc
        let began = act.Began.Value
        printfn $"\n{label}: act {act.Number} open since p{began}"

        match turn with
        | None -> printfn "  no turning point"
        | Some turn ->
            let inReach =
                [ began..last ]
                |> List.tryFind (fun page -> StoryArc.turnInReach worlds[page] act.Number worlds[page].Arc.Value)

            let place = StoryArc.placeOf arc turn
            let name = place |> Option.map (World.placeName worlds[last])

            let there = [ began..last ] |> List.filter (fun page -> Some worlds[page].PartyLocation = place)

            let named =
                match name with
                | Some name ->
                    [ began..last ]
                    |> List.filter (fun page ->
                        pages[page].Narration.Contains(name, System.StringComparison.OrdinalIgnoreCase))
                | None -> []

            let ways =
                [ for page in began..last do
                      for event in Evolve.pageEvents pages[page] do
                          match event with
                          | WayFound(key, words, _) -> yield page, key = turn.Key, words
                          | _ -> () ]

            let pressed =
                match name with
                | Some name -> [ began..last ] |> List.filter (fun page -> pages[page].Input = $"We go to {name}.")
                | None -> []

            let shownName = defaultArg name "(no made place)"
            printfn $"  turning point at {shownName}; in reach from %A{inReach}: {turn.What}"
            printfn $"  party there on %A{there}; place named on pages %A{named}; pressed to it on %A{pressed}"
            printfn $"  clues (routes) written: {turn.Routes.Length}; opened %A{turn.Opened}"

            for page, forTurn, words in ways do
                let whose = if forTurn then "TURN" else "smaller"
                printfn $"  way told p{page} ({whose}): {words}"

            // Won looks from the page the turning point stood in reach: what the rule would tell then.
            match inReach with
            | None -> ()
            | Some from ->
                for page in from + 1 .. last do
                    let before = worlds[page - 1]

                    if pages[page].Round.IsNone && WayClue.won before pages[page].Rolls then
                        let pick =
                            match StoryArc.wayToTell (fun _ -> true) before with
                            | Some(beat, own) ->
                                let kind = if beat.Turn then "TURN" else "smaller"
                                $"{kind}, {own.Name}"
                            | None -> "nothing"

                        let smallerWaits =
                            before.Arc.Value.Beats
                            |> List.filter (fun beat ->
                                beat.Act = act.Number && not beat.Turn && beat.Reached.IsNone && beat.Lost.IsNone)

                        printfn $"  won look p{page}: rule tells {pick}; smaller still waiting {smallerWaits.Length}"

        // With no way told yet, would the rule tell the turning point's place at those won looks? And its clues.
        match act, turn with
        | act, Some turn ->
            for route in turn.Routes do
                let via =
                    route.Via
                    |> Option.bind (fun key -> StoryArc.tryCast key arc)
                    |> Option.map _.Name
                    |> Option.defaultValue "anywhere"

                printfn $"  clue at {via}: {route.Text}"

            let from =
                [ act.Began.Value .. last ]
                |> List.tryFind (fun page -> StoryArc.turnInReach worlds[page] act.Number worlds[page].Arc.Value)

            match from with
            | None -> ()
            | Some from ->
                let freed =
                    [ for page in from + 1 .. last do
                          let before = worlds[page - 1]

                          if pages[page].Round.IsNone && WayClue.won before pages[page].Rolls then
                              match StoryArc.wayToTell (fun _ -> true) { before with WaysFound = Set.empty } with
                              | Some(beat, _) when beat.Key = turn.Key -> yield page
                              | _ -> () ]

                printfn $"  with no way told before, the turning point would be told at won looks %A{freed}"
        | _ -> ()
