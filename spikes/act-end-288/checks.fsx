/// #288, the mended six: the two act ends the after-page question made (their pages, for a reader), the state behind the
/// two pressed pages read as from nowhere, and how many fights and ended dangers the stories had. No model.
/// dotnet fsi spikes/act-end-288/checks.fsx <folder for stays.md>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private out = fsi.CommandLineArgs[1]

let private load (label: string) =
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

let private worldAt (pages: Page list) (number: int) = Evolve.ofPages (List.truncate (number + 1) pages)

// The pages of the stay up to the page on which the turning point counted as told.
let private stays =
    [ for number in [ 8; 16 ] do
          let pages = load "mend-bell-3"
          let world = worldAt pages number
          let arc = world.Arc.Value
          let beat = arc.Beats |> List.find (fun beat -> beat.Turn && beat.Reached = Some number)

          let here = world.PartyLocation

          let since =
              [ number .. -1 .. 0 ]
              |> List.takeWhile (fun page -> (worldAt pages page).PartyLocation = here)
              |> List.rev
              |> List.rev
              |> List.truncate 8
              |> List.rev

          let text =
              since
              |> List.map (fun page -> $"PAGE (players wrote: {pages[page].Input})\n{pages[page].Narration}")
              |> String.concat "\n\n"

          yield $"## Item p{number}\n\nTHE PLANNED EVENT: {beat.What}\n\n{text}\n"
          printfn $"p{number}: turning point {beat.What}; pages read {since}" ]

Directory.CreateDirectory out |> ignore
File.WriteAllText(Path.Combine(out, "stays.md"), String.concat "\n" stays)

for label, number in [ "mend-compass-2", 34; "mend-compass-1", 6 ] do
    let pages = load label
    let before = worldAt pages (number - 1)

    let key =
        pages[number].Events @ Evolve.pageEvents pages[number]
        |> List.pick (function
            | BeatGiven(key, _) -> Some key
            | _ -> None)

    let arc = before.Arc.Value
    let beat = (StoryArc.tryBeat key arc).Value

    printfn $"\n{label} p{number}: {beat.What}"

    for need in beat.Needs do
        let entry = arc.Cast |> List.find (fun entry -> entry.Key = need)

        let where =
            match StoryArc.entityOf entry with
            | Some(Character id) ->
                World.tryCharacter id before
                |> Option.map (fun character ->
                    $"character at {World.placeName before character.Location}, {character.Life}")
            | Some(EntityRef.Location place) -> Some $"place {World.placeName before place}"
            | Some other -> Some $"%A{other}"
            | None -> None

        let shown = defaultArg where "not made yet"
        printfn $"  needs {entry.Name} ({entry.Kind}): {shown}"

printfn ""

for seed in 1..3 do
    for scenario in [ "bell"; "compass" ] do
        let pages = load $"mend-{scenario}-{seed}"
        let rounds = pages |> List.filter _.Round.IsSome |> List.length

        let fights =
            pages
            |> List.pairwise
            |> List.filter (fun (first, second) -> first.Round.IsNone && second.Round.IsSome)
            |> List.length

        printfn $"mend-{scenario}-{seed}: fights {fights}, round pages {rounds}"
