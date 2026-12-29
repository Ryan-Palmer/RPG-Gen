/// #288: stuck = the player tries to go on with the main story and it does not move (docs/design/stuck.md). Over saved
/// stories. No model. dotnet fsi spikes/act-end-288/stuck.fsx <min pages> <cases.tsv> <run folder> ...
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let private minPages = int fsi.CommandLineArgs[1]
let private casesFile = fsi.CommandLineArgs[2]

let private stopWords =
    set
        [ "about"
          "after"
          "their"
          "there"
          "which"
          "while"
          "where"
          "these"
          "those"
          "would"
          "could"
          "should"
          "other"
          "being"
          "toward"
          "towards"
          "again"
          "around"
          "through"
          "before"
          "behind"
          "under"
          "ysolde"
          "looks"
          "search"
          "check"
          "tries"
          "heard"
          "water"
          "stone"
          "heavy"
          "against"
          "between"
          "across" ]

let private words (least: int) (text: string) =
    Regex.Matches(text.ToLowerInvariant(), @"[a-z]+")
    |> Seq.map _.Value
    |> Seq.filter (fun word -> word.Length >= least && not (stopWords.Contains word))
    |> Set.ofSeq

type Case =
    { Story: string
      Way: string
      Tries: int list
      Ended: bool }

type Visit =
    { Gave: string
      PointedBack: bool
      CameBack: bool }

type Story =
    { Name: string
      Runs: (int * Case list) list
      Tries: int
      Moved: int
      WonButStill: int
      Visits: Visit list
      Unended: bool }

let private read (folder: string) (story: StoryJudge.Story) =
    let name = $"{Path.GetFileName folder}/{story.Scenario}-s{story.Seed}"
    let pages = Array.ofList story.Pages

    let worlds =
        pages
        |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> Array.tail

    let last = pages.Length - 1
    let arcAt (page: int) = worlds[page].Arc.Value
    let placeName (place: LocationId) = World.placeName worlds[last] place

    let openAct (page: int) =
        worlds[page].Arc
        |> Option.bind (fun arc -> arc.Acts |> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone))

    let cluesBy (page: int) =
        worlds[page].Notebook.Secrets
        |> List.collect _.Clues
        |> List.filter (fun clue -> clue.FoundOn |> Option.exists (fun found -> found <= page))

    let toldBy (page: int) =
        (arcAt page).Beats
        |> List.filter (fun beat -> beat.Reached |> Option.exists (fun told -> told <= page))

    let waysBy (page: int) =
        [ 0..page ]
        |> List.collect (fun number -> Evolve.pageEvents pages[number])
        |> List.choose (function
            | WayFound(key, _, _) -> (StoryArc.tryBeat key (arcAt page)) |> Option.bind (StoryArc.placeOf (arcAt page))
            | _ -> None)
        |> Set.ofList

    let moved (page: int) =
        Evolve.pageEvents pages[page]
        |> List.exists (function
            | BeatGiven _
            | BeatReached _
            | WayFound _ -> true
            | _ -> false)
        || (worlds[page].Notebook.Secrets
            |> List.exists (fun secret ->
                secret.EarnedOn = Some page || secret.Clues |> List.exists (fun clue -> clue.FoundOn = Some page)))

    let leftOut (page: int) =
        pages[page].Round.IsSome
        || worlds[page].Combat.IsSome
        || worlds[page].Serving.IsSome
        || World.isRoadside worlds[page] worlds[page].PartyLocation
        || (pages[page].Actions
            |> List.exists (fun action ->
                match action.Kind with
                | TakeRest _ -> true
                | _ -> false))

    // Is the move or the typed words of page `page` a try, judged by what was shown before it?
    let isTry (page: int) =
        let before = page - 1
        let here = worlds[page].PartyLocation
        let came = here <> worlds[before].PartyLocation
        let hereName = placeName here
        let clues = cluesBy before
        let told = toldBy before

        let follows = came && (waysBy before).Contains here

        let back = came && told |> List.exists (fun beat -> StoryArc.placeOf (arcAt before) beat = Some here)

        let clued =
            came
            && clues |> List.exists (fun clue -> clue.Text.Contains(hereName, StringComparison.OrdinalIgnoreCase))

        let typed = words 4 pages[page].Input

        let shownNames =
            (arcAt before).Cast
            |> List.filter (fun entry ->
                told |> List.exists (fun beat -> List.contains entry.Key beat.Needs)
                || clues
                   |> List.exists (fun clue -> clue.Text.Contains(entry.Name, StringComparison.OrdinalIgnoreCase)))
            |> List.map _.Name

        let named = shownNames |> List.exists (fun shown -> not (Set.intersect (words 4 shown) typed).IsEmpty)

        let echoed =
            (clues |> List.map _.Text) @ (told |> List.map _.What)
            |> List.exists (fun text -> (Set.intersect (words 5 text) (words 5 pages[page].Input)).Count >= 2)

        follows || back || clued || named || echoed

    let turnOf (page: int) = openAct page |> Option.bind (fun act -> StoryArc.turnOf act.Number (arcAt page))

    let waitingAt (page: int) =
        match openAct page with
        | None -> []
        | Some act ->
            (arcAt page).Beats
            |> List.filter (fun beat -> beat.Act = act.Number && beat.Reached.IsNone && beat.Lost.IsNone)

    let inReach (page: int) =
        openAct page |> Option.exists (fun act -> StoryArc.turnInReach worlds[page] act.Number (arcAt page))

    let way (run: int list) =
        let here (page: int) =
            waitingAt page
            |> List.filter (fun beat -> StoryArc.placeOf (arcAt page) beat = Some worlds[page].PartyLocation)

        let held =
            run
            |> List.exists (fun page -> here page |> List.exists (fun beat -> not beat.Turn || inReach page))

        let early = run |> List.exists (fun page -> not (here page).IsEmpty)

        let told =
            run
            |> List.exists (fun page ->
                let ways = waysBy page

                waitingAt page
                |> List.exists (fun beat -> StoryArc.placeOf (arcAt page) beat |> Option.exists ways.Contains))

        if held then "1 at the place, held"
        elif early then "2 too early"
        elif told then "3 told the way, not there"
        else "4 no word of where"

    let turnPages =
        [ 1..last ] |> List.filter (fun page -> openAct (page - 1) |> Option.isSome && not (leftOut page))

    let tries = turnPages |> List.filter isTry |> Set.ofList

    // Runs of tries with no page that moved: (the tries, did a later page move).
    let stretches =
        let closed, current =
            turnPages
            |> List.fold
                (fun (closed: (int list * bool) list, current: int list) page ->
                    if moved page then (List.rev current, true) :: closed, []
                    elif tries.Contains page then closed, page :: current
                    else closed, current)
                ([], [])

        List.rev ((List.rev current, false) :: closed)

    let runs (least: int) =
        stretches
        |> List.filter (fun (run, _) -> run.Length >= least)
        |> List.map (fun (run, later) ->
            { Story = name
              Way = way run
              Tries = run
              Ended = later })

    // The turning point's place, visited before any smaller event of act 1 was told.
    let visits =
        let turnPlace (page: int) = StoryArc.turnOf 1 (arcAt page) |> Option.bind (StoryArc.placeOf (arcAt page))

        let early (page: int) =
            turnPlace page = Some worlds[page].PartyLocation
            && StoryArc.reachedNodes 1 (arcAt page) = 0
            && openAct page |> Option.exists (fun act -> act.Number = 1)

        [ 0..last ]
        |> List.filter early
        |> List.fold
            (fun (found: int list list) page ->
                match found with
                | (previous :: _ as stay) :: rest when previous = page - 1 -> (page :: stay) :: rest
                | _ -> [ page ] :: found)
            []
        |> List.rev
        |> List.map (fun stay ->
            let stay = List.rev stay
            let place = worlds[stay.Head].PartyLocation
            let shown = placeName place
            let after = [ List.last stay + 1 .. last ]

            let gave =
                if stay |> List.exists (fun page -> page > 0 && moved page) then
                    "moved"
                elif stay |> List.exists (fun page -> page > 0 && WayClue.won worlds[page - 1] pages[page].Rolls) then
                    "a won look"
                else
                    "nothing"

            let pointed =
                after
                |> List.exists (fun page ->
                    worlds[page].PartyLocation <> place
                    && ((waysBy page).Contains place
                        || cluesBy page
                           |> List.exists (fun clue -> clue.Text.Contains(shown, StringComparison.OrdinalIgnoreCase))
                        || pages[page].Narration.Contains(shown, StringComparison.OrdinalIgnoreCase)))

            { Gave = gave
              PointedBack = pointed
              CameBack = after |> List.exists (fun page -> worlds[page].PartyLocation = place) })

    { Name = name
      Runs = [ for least in 2..4 -> least, runs least ]
      Tries = tries.Count
      Moved = turnPages |> List.filter moved |> List.length
      WonButStill =
        tries
        |> Seq.filter (fun page -> not (moved page) && WayClue.won worlds[page - 1] pages[page].Rolls)
        |> Seq.length
      Visits = visits
      Unended = worlds[last].Arc.Value.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone) }

let private stories =
    [ for folder in Array.skip 3 fsi.CommandLineArgs do
          match StoryJudge.readStories folder with
          | Ok found ->
              for story in found do
                  if story.Pages.Length >= minPages then
                      let world =
                          story.Pages
                          |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      if world.Arc.IsSome then
                          yield read folder story
          | Error _ -> () ]

let private tries = stories |> List.sumBy _.Tries
let private won = stories |> List.sumBy _.WonButStill
let private movedPages = stories |> List.sumBy _.Moved

printfn
    $"stories {stories.Length}; tries {tries}; pages that moved {movedPages}; tries that did not move but won a look {won}"

for least in 2..4 do
    let cases =
        stories |> List.collect (fun story -> story.Runs |> List.find (fun (n, _) -> n = least) |> snd)

    let stuck = cases |> List.map _.Story |> List.distinct |> List.length
    let never = cases |> List.filter (fun case -> not case.Ended) |> List.length
    printfn $"\n{least} tries: stuck stories {stuck}; cases {cases.Length}, of which nothing moved again {never}"

    for way, group in cases |> List.groupBy _.Way |> List.sortBy fst do
        let inStories = group |> List.map _.Story |> List.distinct |> List.length
        let over = group |> List.filter (fun case -> not case.Ended) |> List.length
        printfn $"  {way}: cases {group.Length} in {inStories} stories, never moved again {over}"

let private visits = stories |> List.collect _.Visits
let private visited = stories |> List.filter (fun story -> not story.Visits.IsEmpty) |> List.length
printfn $"\nvisits to the turning point's place before any event: {visits.Length} in {visited} stories"

for gave, group in visits |> List.groupBy _.Gave do
    let pointed = group |> List.filter _.PointedBack |> List.length
    let came = group |> List.filter _.CameBack |> List.length
    let both = group |> List.filter (fun visit -> visit.PointedBack && visit.CameBack) |> List.length

    printfn
        $"  the visit gave {gave}: {group.Length}; later pointed back {pointed}; came back {came} (of them pointed {both})"

// A report line added after the first count; it changes no figure above.
let private open' = stories |> List.filter _.Unended
let private openVisits = open' |> List.collect _.Visits
let private openVisited = open' |> List.filter (fun story -> not story.Visits.IsEmpty) |> List.length
printfn $"stories with act 1 open {open'.Length}: visited early {openVisited}, visits {openVisits.Length}"

for gave, group in openVisits |> List.groupBy _.Gave do
    let pointed = group |> List.filter _.PointedBack |> List.length
    let came = group |> List.filter _.CameBack |> List.length
    printfn $"  the visit gave {gave}: {group.Length}; later pointed back {pointed}; came back {came}"

File.WriteAllLines(
    casesFile,
    stories
    |> List.collect (fun story -> story.Runs |> List.find (fun (n, _) -> n = 3) |> snd)
    |> List.map (fun case ->
        let shown = case.Tries |> List.map string |> String.concat ","
        $"{case.Story}\t{case.Way}\t{shown}\t{case.Ended}")
)
