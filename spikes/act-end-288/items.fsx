/// #288, docs/design/act-holds.md: the pages that were given an event, from the run's two arms and the saved pages,
/// shuffled for blind readers, with the key apart and the checks that code can make.
/// dotnet fsi spikes/act-end-288/items.fsx <saved.jsonl> <folder for items.md, key.tsv and act-ends>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"
let private saved = fsi.CommandLineArgs[1]
let private out = fsi.CommandLineArgs[2]

type Item =
    {
        Arm: string
        /// eventpress, eventlimit (the event had been held) or eventdue (as before).
        Path: string
        Story: string
        Page: int
        Before: string
        Line: string
        Told: string
        Event: string
        Place: string
        Turn: bool
        /// The page ends somewhere else than the event's place.
        Away: bool
        /// A fight or a danger stood when the page was written.
        Busy: bool
        Events: int
    }

/// The pages of one story that were given an event.
let private givenIn (arm: string) (story: string) (pages: Page list) =
    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    [ for number in 1 .. pages.Length - 1 do
          let page = pages[number]

          let given =
              Evolve.pageEvents page
              |> List.choose (function
                  | BeatGiven(key, _) -> Some key
                  | _ -> None)

          match given with
          | [] -> ()
          | key :: _ ->
              let before, after = worlds[number - 1], worlds[number]
              let arc = after.Arc.Value
              let beat = (StoryArc.tryBeat key arc).Value
              let place = StoryArc.placeOf arc beat
              let moved = before.PartyLocation <> after.PartyLocation

              let held = number > 1 && Arrival.held worlds[number - 2] before beat

              yield
                  { Arm = arm
                    Path =
                      if moved && page.Input.StartsWith "We go " then "eventpress"
                      elif held then "eventlimit"
                      else "eventdue"
                    Story = story
                    Page = number
                    Before = pages[number - 1].Narration
                    Line = page.Input
                    Told = page.Narration
                    Event = beat.What
                    Place = place |> Option.map (World.placeName after) |> Option.defaultValue "(no place)"
                    Turn = beat.Turn
                    Away = place.IsSome && place <> Some after.PartyLocation
                    Busy = Arrival.busy before
                    Events = given.Length } ]

let private stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let stamped = Path.GetFileName folder
          let name = if stamped.Length > 16 then stamped.Substring 16 else stamped

          if stamped >= "20261228" && name.StartsWith "holds-" then
              let arm = if name.StartsWith "holds-head-" then "head" else "new"

              for story in StoryJudge.readStories folder |> Result.defaultValue [] do
                  yield arm, name, List.ofSeq story.Pages ]

let private fromRuns = stories |> List.collect (fun (arm, name, pages) -> givenIn arm name pages)

/// The saved story that a replayed page came from, by "<run label>/<seed>".
let private savedPages (story: string) =
    let label = story.Substring(0, story.LastIndexOf '/')

    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last

    (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

let private fromSaved =
    [ for line in File.ReadLines saved do
          let item = JsonDocument.Parse(line).RootElement
          let page = item.GetProperty("Page").Deserialize<Page>(Json.options)
          let story = item.GetProperty("Story").GetString()
          let event = item.GetProperty("Event").GetString()
          let world = Evolve.ofPages (List.truncate page.Number (savedPages story))
          let after = Evolve.fold world (Evolve.pageEvents page)
          let arc = after.Arc.Value
          // The beat that the page was given; one offered and not taken up is known by its text.
          let beat =
              page.Events
              |> List.tryPick (function
                  | BeatGiven(key, _) -> StoryArc.tryBeat key arc
                  | _ -> None)
              |> Option.defaultWith (fun () -> arc.Beats |> List.find (fun beat -> beat.What = event))

          let place = StoryArc.placeOf arc beat

          // An event that was offered and not taken up is read too: P1 counts it.
          yield
              { Arm = "saved"
                Path = item.GetProperty("Path").GetString()
                Story = story
                Page = page.Number
                Before = item.GetProperty("Before").GetString()
                Line = page.Input
                Told = page.Narration
                Event = beat.What
                Place = place |> Option.map (World.placeName after) |> Option.defaultValue "(no place)"
                Turn = beat.Turn
                Away = place.IsSome && place <> Some after.PartyLocation
                Busy = Arrival.busy world
                Events = page.Events |> List.filter _.IsBeatGiven |> List.length } ]

let private random = Random 288

let private items =
    fromRuns @ fromSaved
    |> List.map (fun item -> random.Next(), item)
    |> List.sortBy fst
    |> List.map snd

Directory.CreateDirectory out |> ignore

File.WriteAllText(
    Path.Combine(out, "items.md"),
    items
    |> List.mapi (fun index item ->
        $"## Item {index + 1}\n\nTHE PAGE BEFORE:\n{item.Before}\n\nTHE PLAYERS WROTE: {item.Line}\n\nTHIS PAGE:\n{item.Told}\n\nTHE PLANNED EVENT: {item.Event}\nITS PLACE: {item.Place}\n")
    |> String.concat "\n"
)

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    items
    |> List.mapi (fun index item ->
        $"{index + 1}\t{item.Arm}\t{item.Path}\t{item.Story}\t{item.Page}\t{item.Turn}\t{item.Away}\t{item.Busy}\t{item.Events}")
)

printfn $"items: {items.Length} ({fromRuns.Length} from the runs, {fromSaved.Length} saved)"

for arm, group in items |> List.groupBy _.Arm do
    let paths = group |> List.countBy _.Path
    let away = group |> List.filter (fun item -> item.Turn && item.Away) |> List.length
    let busy = group |> List.filter _.Busy |> List.length
    let twice = group |> List.filter (fun item -> item.Events > 1) |> List.length

    printfn
        $"  {arm}: {paths}; turning points told away from their place: {away}; on a fight or danger: {busy}; two events: {twice}"

printfn "\nAct 1 ends"

for arm, name, pages in stories do
    let arc = (Evolve.ofPages pages).Arc

    let ended =
        arc
        |> Option.bind (fun arc -> arc.Acts |> List.tryFind (fun act -> act.Number = 1))
        |> Option.bind _.Ended

    printfn $"  {arm} {name}: {pages.Length - 1} pages, ended %A{ended}"
