/// #288, docs/design/act-holds.md "Do acts end now?": the frozen count on saved story runs, and the pages given an
/// event as blind readers' items, with the key apart. No model.
/// dotnet fsi spikes/act-end-288/ends.fsx <folder for items.md and key.tsv> <arm>=<run label> ...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private out = fsi.CommandLineArgs[1]

type Item =
    {
        Arm: string
        Label: string
        Page: int
        Path: string
        Turn: bool
        /// The notebook recorded a danger before the page: the rule with the fault would have held it.
        OldHeld: bool
        Text: string
    }

let private has (key: string) (page: Page) = page.Timings.TryFind key |> Option.exists (fun value -> value > 0.0)

/// How the page came to give an event: a build without the press records none, and has only the found-due path.
let private path (page: Page) = if has "eventpress" page then "press" else "found due"

let private story (arm: string) (label: string) =
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    let pages = (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let events =
        pages
        |> List.collect (fun page -> Evolve.pageEvents page |> List.map (fun event -> page.Number, event))

    let given =
        [ for page, event in events do
              match event with
              | BeatGiven(key, _) -> yield key, page
              | _ -> () ]

    let last = worlds[pages.Length - 1]
    let arc = last.Arc.Value
    let name place = World.placeName last place

    printfn $"\n{arm} {label}: {pages.Length - 1} pages; closed %A{arc.Closed}"

    let told =
        given
        |> List.map (fun (key, page) ->
            let beat = (StoryArc.tryBeat key arc).Value
            let kind = if beat.Turn then " TURN" else ""
            $"p{page} a{beat.Act} {path pages[page]}{kind}")
        |> String.concat "; "

    let offeredOnly =
        pages
        |> List.filter (fun page -> has "eventoffered" page && not (page.Events |> List.exists _.IsBeatGiven))
        |> List.map _.Number

    printfn $"  events given: {told}"

    // Whether events come too thick: the pages from one to the next, and those told just after a fight or a danger.
    let givenOn = given |> List.map snd |> List.sort
    let gaps = givenOn |> List.pairwise |> List.map (fun (first, second) -> second - first)

    let endsOn =
        [ for number in 1 .. pages.Length - 1 do
              let foughtOn (page: int) = pages[page].Round.IsSome

              // The last round page of a fight.
              if foughtOn number && (number = pages.Length - 1 || not (foughtOn (number + 1))) then
                  yield number

              let inPlay (world: World) = world.Notebook.Danger |> Option.exists (_.Stage.IsOver >> not)

              if inPlay worlds[number - 1] && not (inPlay worlds[number]) then
                  yield number ]

    let after =
        givenOn
        |> List.filter (fun page -> endsOn |> List.exists (fun ended -> page - ended = 1 || page - ended = 2))

    printfn $"  pages between events: %A{gaps}; told just after a fight or danger: %A{after}"
    printfn $"  offered and not taken up: %A{offeredOnly}"

    for act in arc.Acts do
        match act.Ended with
        | None -> ()
        | Some page ->
            let turn =
                arc.Beats
                |> List.tryFind (fun beat -> beat.Act = act.Number && beat.Turn && beat.Reached = Some page)

            let how =
                match turn with
                | None -> "no turning point reached (ended by code)"
                | Some beat when given |> List.contains (beat.Key, page) -> $"turning point given, {path pages[page]}"
                | Some _ -> "turning point reached by what the party did"

            printfn $"  ENDED act {act.Number} on p{page}: {how}"

    // What holds the act in play, on the last page.
    match arc.Acts |> List.tryFind (fun act -> act.Began.IsSome && act.Ended.IsNone) with
    | None -> ()
    | Some act ->
        let beats = arc.Beats |> List.filter (fun beat -> beat.Act = act.Number)
        let began = act.Began.Value

        let describe (beat: Beat) =
            let state =
                match beat.Reached, beat.Lost with
                | Some page, _ -> $"reached p{page}"
                | _, Some page -> $"lost p{page}"
                | _ -> "waits"

            let place =
                match StoryArc.placeOf arc beat with
                | None -> "no made place"
                | Some place ->
                    let there =
                        [ for number in began .. pages.Length - 1 do
                              if worlds[number].PartyLocation = place then
                                  yield number ]

                    $"at {name place}, party there on {there.Length} pages %A{List.truncate 6 there}"

            let awaited = StoryArc.awaited last pages beat |> List.map _.Name |> String.concat ", "

            let kind = if beat.Turn then "TURN" else "event"
            let waitsFor = if awaited = "" then "" else $"; waits for {awaited}"
            $"    {kind} {state}; {place}{waitsFor}: {beat.What}"

        let reached = StoryArc.reachedNodes act.Number arc
        let inReach = StoryArc.turnInReach last act.Number arc
        printfn $"  OPEN act {act.Number} since p{began}: {reached} smaller events reached; turn in reach {inReach}"

        for beat in beats do
            printfn $"{describe beat}"

    [ for number in 1 .. pages.Length - 1 do
          let page = pages[number]

          match
              Evolve.pageEvents page
              |> List.tryPick (function
                  | BeatGiven(key, _) -> Some key
                  | _ -> None)
          with
          | None -> ()
          | Some key ->
              let beat = (StoryArc.tryBeat key worlds[number].Arc.Value).Value

              let place =
                  StoryArc.placeOf worlds[number].Arc.Value beat
                  |> Option.map (World.placeName worlds[number])
                  |> Option.defaultValue "(no place)"

              yield
                  { Arm = arm
                    Label = label
                    Page = number
                    Path = path page
                    Turn = beat.Turn
                    OldHeld = worlds[number - 1].Notebook.Danger.IsSome
                    Text =
                      $"THE PAGE BEFORE:\n{pages[number - 1].Narration}\n\nTHE PLAYERS WROTE: {page.Input}\n\nTHIS PAGE:\n{page.Narration}\n\nTHE PLANNED EVENT: {beat.What}\nITS PLACE: {place}\n" } ]

let private random = Random 2880

let private items =
    fsi.CommandLineArgs
    |> Array.skip 2
    |> List.ofArray
    |> List.collect (fun named ->
        let parts = named.Split '='
        story parts[0] parts[1])
    |> List.map (fun item -> random.Next(), item)
    |> List.sortBy fst
    |> List.map snd

Directory.CreateDirectory out |> ignore

File.WriteAllText(
    Path.Combine(out, "items.md"),
    items |> List.mapi (fun index item -> $"## Item {index + 1}\n\n{item.Text}") |> String.concat "\n"
)

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    items
    |> List.mapi (fun index item ->
        $"{index + 1}\t{item.Arm}\t{item.Path}\t{item.Label}\t{item.Page}\t{item.Turn}\t{item.OldHeld}")
)

printfn $"\nitems: {items.Length}"
