/// #288, "I don't trust the AI players": in the stretch after the party was last at a waiting event's place, what the
/// map offered (from the run's log) and what the bot chose. No model.
/// dotnet fsi spikes/act-end-288/offered.fsx <label:scenario> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let private line =
    Regex(@"(?<scenario>\S+) s\d+ p(?<page>\d+) MAP offers \[(?<offers>[^\]]*)\], shows \[(?<shows>[^\]]*)\]")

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

    // The log's line for page N is written before page N, from the world after page N - 1.
    let logged =
        File.ReadAllLines(Path.Combine(folder, "log.txt"))
        |> Array.choose (fun text ->
            let found = line.Match text

            if found.Success && found.Groups["scenario"].Value = scenario then
                Some(int found.Groups["page"].Value, (found.Groups["offers"].Value, found.Groups["shows"].Value))
            else
                None)
        |> Map.ofArray

    let waiting (page: int) =
        let arc = worlds[page].Arc.Value

        arc.Beats
        |> List.filter (fun beat -> beat.Act = 1 && beat.Reached.IsNone && beat.Lost.IsNone)
        |> List.choose (StoryArc.placeOf arc)
        |> List.distinct

    let atEvent =
        [ 0..last ]
        |> List.filter (fun page -> waiting page |> List.contains worlds[page].PartyLocation)
        |> List.tryLast
        |> Option.defaultValue 0

    let turns =
        [ atEvent + 1 .. last ]
        |> List.choose (fun page ->
            logged.TryFind page
            |> Option.map (fun (offers, shows) ->
                let names = waiting (page - 1) |> List.map (World.placeName worlds[last])

                let offers = offers.Split(", ") |> List.ofArray
                let onButton = names |> List.exists (fun name -> List.contains name offers)
                let onMap = not onButton && names |> List.exists (fun name -> shows.Contains(name + ":"))

                page, onButton, onMap))

    let button = turns |> List.filter (fun (_, button, _) -> button)
    let shown = turns |> List.filter (fun (_, _, shown) -> shown)

    let first = button |> List.tryHead |> Option.map (fun (page, _, _) -> page)

    let told =
        [ 1..last ]
        |> List.collect (fun page ->
            Evolve.pageEvents pages[page]
            |> List.choose (function
                | WayFound(key, _, _) ->
                    StoryArc.tryBeat key worlds[page].Arc.Value
                    |> Option.bind (StoryArc.placeOf worlds[page].Arc.Value)
                    |> Option.map (fun place ->
                        let went =
                            [ page + 1 .. last ] |> List.tryFind (fun later -> worlds[later].PartyLocation = place)

                        page, World.placeName worlds[last] place, went)
                | _ -> None))

    printfn
        $"{label}: stretch p{atEvent + 1}-{last} ({turns.Length} turns logged): a waiting place on a button {button.Length} (first p%A{first}), only on the map by way of another place {shown.Length}"

    printfn $"    ways told (page, place, page they were next there): %A{told}"
