/// #288: in stories whose act 1 did not end, how long the party was in places that play made (not the opening's), and
/// whether they tried to leave and did not move. From the saved pages. No model.
/// dotnet fsi spikes/act-end-288/deep.fsx <label:scenario> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

// Words that ask to get out of the place; "retreating" or "the exits" alone are no such thing.
let private leaving =
    Regex(
        @"\b(way out|for an exit|toward the exit|escape|climb up|climb back|climb the|ascend|to leave|leave the|head back)"
    )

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
    let opening = worlds[0].Locations.Keys |> Set.ofSeq
    let made (page: int) = not (opening.Contains worlds[page].PartyLocation)

    // The last page on which the party stood where an event of act 1 still waited.
    let atEvent =
        [ 0..last ]
        |> List.filter (fun page ->
            let arc = worlds[page].Arc.Value

            arc.Beats
            |> List.exists (fun beat ->
                beat.Act = 1
                && beat.Reached.IsNone
                && beat.Lost.IsNone
                && StoryArc.placeOf arc beat = Some worlds[page].PartyLocation))
        |> List.tryLast
        |> Option.defaultValue 0

    let after = [ atEvent + 1 .. last ]
    let madePages = after |> List.filter made |> List.length

    let asked = after |> List.filter (fun page -> leaving.IsMatch(pages[page].Input.ToLowerInvariant()))

    let stayed =
        asked |> List.filter (fun page -> worlds[page].PartyLocation = worlds[page - 1].PartyLocation)

    let places =
        after
        |> List.map (fun page -> worlds[page].PartyLocation)
        |> List.distinct
        |> List.filter (opening.Contains >> not)
        |> List.map (World.placeName worlds[last])

    printfn
        $"{label}: pages {last + 1}; last at a waiting event's place p{atEvent}; after it {after.Length}, in made places {madePages}; asked to leave or climb {asked.Length}, did not move {stayed.Length}; made places %A{places}"

    // Won looks and questions that told no way. With a way already told held back (today's rule), and if it were not.
    let wonWithout =
        [ 1..last ]
        |> List.filter (fun page ->
            let world = worlds[page - 1]

            world.Combat.IsNone
            && not pages[page].Round.IsSome
            && WayClue.won world pages[page].Rolls
            && (WayClue.told (Evolve.pageEvents pages[page])).IsNone
            && world.Arc
               |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)))

    let toTell (world: World) = StoryArc.wayToTell (fun _ -> true) world |> Option.isSome

    let spent =
        wonWithout
        |> List.filter (fun page ->
            let world = { worlds[page] with Combat = None }
            not (toTell world) && toTell { world with WaysFound = Set.empty })

    let ways =
        [ 1..last ] |> List.filter (fun page -> (WayClue.told (Evolve.pageEvents pages[page])).IsSome)

    printfn
        $"{label}: ways told on %A{ways}; won looks with no way told {wonWithout.Length}, of them with every waiting place's way spent {spent.Length} (first p%A{List.tryHead spent})"
