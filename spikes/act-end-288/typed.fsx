/// #288: after a way was told, the first turn that says they go there (the place's name and a going word): did the log
/// move them there. By the map's button and by typed words. From saved pages; no model.
/// dotnet fsi spikes/act-end-288/typed.fsx <min pages> <run folder> ...
#load "../refs.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let private minPages = int fsi.CommandLineArgs[1]

let private going =
    Regex(@"(?i)\b(follows?|heads?|go(es)?|returns?|walks?|sets? out|makes? for|travels?|back to|towards?)\b")

let private bare (name: string) = Regex.Replace(name, "^(?i)(the|a) ", "")

let private read (story: StoryJudge.Story) =
    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    let told =
        [ 1 .. pages.Length - 1 ]
        |> List.collect (fun page ->
            Evolve.pageEvents pages[page]
            |> List.choose (function
                | WayFound(key, _, _) ->
                    worlds[page].Arc
                    |> Option.bind (fun arc ->
                        StoryArc.tryBeat key arc
                        |> Option.bind (StoryArc.placeOf arc)
                        |> Option.map (fun place -> page, place))
                | _ -> None))

    told
    |> List.choose (fun (page, place) ->
        let name = bare (World.placeName worlds[pages.Length - 1] place)

        [ page + 1 .. pages.Length - 1 ]
        |> List.takeWhile (fun later -> worlds[later - 1].PartyLocation <> place)
        |> List.tryFind (fun later ->
            let words = pages[later].Input
            words.Contains(name, StringComparison.OrdinalIgnoreCase) && going.IsMatch words)
        |> Option.map (fun later ->
            let words = pages[later].Input

            let by =
                if words.StartsWith "We go to " || words.StartsWith "We go back to " then
                    "button"
                else
                    "typed words"

            let fate =
                if worlds[later].PartyLocation = place then "moved there"
                elif worlds[later].PartyLocation <> worlds[later - 1].PartyLocation then "moved elsewhere"
                else "did not move"

            by, fate, $"{story.Scenario}-s{story.Seed}", later))

let private found =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              if story.Pages.Length >= minPages then
                  for by, fate, name, page in read story do
                      yield (by, fate), $"{(System.IO.Path.GetFileName folder).Substring 16}/{name}\t{page}" ]

// The labels of goes-labels.tsv for the typed turns that did not move there.
let private labels =
    System.IO.File.ReadAllLines(System.IO.Path.Combine(__SOURCE_DIRECTORY__, "goes-labels.tsv"))
    |> Array.map (fun line ->
        let cells = line.Split '\t'
        $"{cells[0]}\t{cells[1]}", cells[2])
    |> Map.ofArray

for (by, fate), group in found |> List.groupBy fst |> List.sortBy fst do
    let labelled =
        if by = "typed words" && fate <> "moved there" then
            group
            |> List.countBy (fun (_, key) -> labels.TryFind key |> Option.defaultValue "not labelled")
            |> sprintf "  %A"
        else
            ""

    printfn $"{by}, {fate}: {group.Length}{labelled}"
