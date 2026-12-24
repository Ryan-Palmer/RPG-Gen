/// #461: the pages that code tells, in a row, as one player meets them: a story played on by the map's button alone.
/// No model. dotnet fsi -I <folder with the built DLLs, full path> spikes/journeys-461/chain.fsx <case, as c3> <seed> <pages>
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let case, seed, wanted =
    fsi.CommandLineArgs[1], uint64 fsi.CommandLineArgs[2], int fsi.CommandLineArgs[3]

let item =
    JourneySet.items "pages-tune-3" |> List.find _.Id.StartsWith($"{case}-")

let header = { item.Header with Seed = seed }
let blank = List.last item.Pages

/// A day or more between two journeys, at another hour each time; the road may stop them again.
let rest (pages: Page list) =
    { blank with
        Number = pages.Length
        Events = [ TimeAdvanced(26 * 60 + 60 * (pages.Length * 7 % 12)) ]
        Narration = ""
        Summary = "" }

let isThreat (page: Page) =
    page.Events
    |> List.exists (function
        | RoadStopped stop -> stop.Kind.IsThreat
        | _ -> false)

/// The foes of a threat are gone when the party goes on: else they would hold it there.
let settled (page: Page) =
    if isThreat page then
        { page with
            Events = page.Events |> List.filter (_.IsCharacterCreated >> not) }
    else
        page

let step (pages: Page list, told: Page list) index =
    if told.Length >= wanted then
        pages, told
    else
        let pages = pages @ [ rest pages ]
        let world = Evolve.ofPages pages

        let journeys =
            (Chart.ofPages pages world).Places
            |> List.filter (fun place -> place.MaySetOut && not (World.isRoadside world place.Id))
            |> List.choose (fun place -> Road.alone pages world place.Id)

        if journeys.IsEmpty then
            pages, told
        else
            let page, _ =
                JourneyStep.draft header pages "On." journeys[index * 5 % journeys.Length]

            pages @ [ settled page ], (if page.Narration = "" then told else told @ [ page ])

let pages, told = List.fold step (item.Pages, []) [ 1..200 ]
let kindOf (page: Page) =
    let nights = page.Events |> List.filter _.IsLongRestEnded |> List.length

    page.Events
    |> List.tryPick (function
        | RoadStopped stop -> Some $"%A{stop.Kind} {stop.Row}"
        | _ -> None)
    |> Option.defaultValue "arrived"
    |> sprintf "%d nights, %s" nights

eprintfn "%s-%d: %d pages in all" case seed pages.Length
told |> List.iteri (fun index page ->
    eprintfn "  %d: %s" (index + 1) (kindOf page)
    printfn "## Page %d\n\n%s\n" (index + 1) page.Narration)
