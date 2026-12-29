/// #288, the second rehearsal's twelve long stories: what act 1 needed, what the party knew, where it was and what it
/// did, for the stories that ended the act and those that did not. From the saved pages. No model.
/// dotnet fsi spikes/act-end-288/unended.fsx <rows.tsv of held.fsx>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private rows =
    File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map (fun line -> line.Split '\t') |> List.ofArray

let private labels =
    [ for world in [ "bell"; "compass" ] do
          for seed in 1..3 -> $"play-28b-event-{world}-{seed}"
      for world in [ "bell"; "compass" ] do
          for seed in 5..7 -> $"play-28b-unseen-{world}-{seed}" ]

for label in labels do
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    let pages = (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let last = pages.Length - 1
    let final = worlds[last].Arc.Value
    let act = final.Acts |> List.find (fun act -> act.Number = 1)
    let until = defaultArg act.Ended last
    let span = [ 0..until ]
    let turn = StoryArc.turnOf 1 final
    let ended = act.Ended |> Option.map string |> Option.defaultValue "NOT ENDED"
    printfn $"\n{label}: act 1 {ended}"

    let inReach =
        span |> List.tryFind (fun page -> StoryArc.turnInReach worlds[page] 1 worlds[page].Arc.Value)

    let beats = final.Beats |> List.filter (fun beat -> beat.Act = 1)

    for beat in beats |> List.sortBy _.Turn do
        let arc = final
        let place = StoryArc.placeOf arc beat
        let name = place |> Option.map (World.placeName worlds[last])

        let there = span |> List.filter (fun page -> Some worlds[page].PartyLocation = place)

        let ways =
            [ for page in span do
                  for event in Evolve.pageEvents pages[page] do
                      match event with
                      | WayFound(key, _, _) when key = beat.Key -> yield page
                      | _ -> () ]

        let named =
            match name with
            | Some name ->
                span
                |> List.filter (fun page -> pages[page].Narration.Contains(name, StringComparison.OrdinalIgnoreCase))
                |> List.tryHead
            | None -> None

        let kind = if beat.Turn then "TURN" else "smaller"

        let state =
            match beat.Reached, beat.Lost with
            | Some page, _ -> $"reached p{page}"
            | _, Some _ -> "lost"
            | _ -> "waits"

        let pagesThere =
            match there with
            | [] -> "never"
            | _ -> $"{there.Length} pages, first p{there.Head}, last p{List.last there}"

        let shownName = defaultArg name "no made place"

        printfn
            $"  {kind} {state} at {shownName}: there {pagesThere}; way told %A{ways}; place first named %A{named}; lead earned %A{beat.Opened}"

    // The party's own doing, up to the act's end or the story's.
    let moves =
        span
        |> List.pairwise
        |> List.filter (fun (before, after) -> worlds[before].PartyLocation <> worlds[after].PartyLocation)
        |> List.length

    let places = span |> List.map (fun page -> worlds[page].PartyLocation) |> List.distinct |> List.length

    let most = span |> List.countBy (fun page -> worlds[page].PartyLocation) |> List.map snd |> List.max

    let fights = span |> List.filter (fun page -> pages[page].Round.IsSome) |> List.length
    let dangers = span |> List.filter (fun page -> worlds[page].Notebook.Danger.IsSome) |> List.length

    let pressed =
        span |> List.filter (fun page -> pages[page].Input.StartsWith("We go ", StringComparison.Ordinal))

    let won =
        span
        |> List.tail
        |> List.filter (fun page -> WayClue.won worlds[page - 1] pages[page].Rolls)
        |> List.length

    let reach = inReach |> Option.map string |> Option.defaultValue "never"

    printfn
        $"  turning point in reach from {reach}; pages {span.Length}: places {places}, moves {moves}, most at one place {most}, fight rounds {fights}, a danger noted {dangers}, map presses {pressed.Length}, won looks or questions {won}"

    let held =
        rows
        |> List.filter (fun cells -> cells[0].StartsWith(label + "/", StringComparison.Ordinal) && cells[2] = "1")
        |> List.countBy (fun cells -> cells[3])
        |> List.sortByDescending snd
        |> List.map (fun (held, count) -> $"{held} {count}")
        |> String.concat "; "

    printfn $"  held: {held}"
