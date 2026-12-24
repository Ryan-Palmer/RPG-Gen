// #339 offline (no model): how the acts of the saved stories ended, and whether they needed a push. Only counts.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/acts.fsx [<fewest turn pages>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.map int |> Option.defaultValue 20
let isTurn (page: Page) = page.Number > 0 && page.Round.IsNone

type Opened =
    { Turn: bool
      Pushed: bool
      Reached: bool
      /// The first page on which its line was due with no push, if any.
      DueUnpushed: bool
      /// Its bound needs stand in more than one place when it opens.
      Split: bool
      /// It has a need that is nowhere (unbound).
      Unbound: bool
      PagesOpen: int
      /// Opened by the drift push itself, its clues not found.
      OpenedByPush: bool
      /// Some page after it opened and before it was reached is outside a safe place, or has all its needs.
      Free: bool
      /// Turn pages from the first page its line was shown to the page that reached it.
      Took: int option
      /// After it opened, on some page before it was reached, with every push ignored: its needs were all with the
      /// party (today's rule), or its place alone was (a beat with no place in its needs: anywhere).
      AllHere: bool
      PlaceHere: bool
      HasPlace: bool }

type Story =
    { Name: string
      Turns: int
      Beats: Opened list
      ActsBegun: int
      ActsEnded: int
      EndedUnpushed: int }

let story (name: string) (pages: Page list) : Story =
    let worlds = Pacing.worldsOf pages |> List.toArray
    let last = Array.last worlds
    let arc = last.Arc.Value

    let siteOf (world: World) (key: CastKey) =
        world.Arc
        |> Option.bind (StoryArc.tryCast key)
        |> Option.bind (fun entry -> StoryArc.siteOf world entry)

    let beats =
        [ for beat in arc.Beats do
              match beat.Opened with
              | None -> ()
              | Some page ->
                  let index = pages |> List.findIndex (fun held -> held.Number = page)
                  let world = worlds[index]
                  let sites = beat.Needs |> List.choose (siteOf world) |> List.distinct

                  let due =
                      worlds[index..]
                      |> Array.exists (fun world ->
                          match StoryArc.nextTurn world with
                          | Some next -> next.Key = beat.Key && next.Pushed.IsNone
                          | None -> false)

                  let until =
                      match beat.Reached with
                      | Some page -> pages |> List.findIndex (fun held -> held.Number = page)
                      | None -> worlds.Length

                  let while' = worlds[index .. until - 1]

                  let places =
                      beat.Needs
                      |> List.filter (fun key ->
                          StoryArc.tryCast key arc |> Option.exists (fun entry -> entry.Kind = CastPlace))

                  let here (world: World) (keys: CastKey list) =
                      keys
                      |> List.forall (fun key ->
                          world.Arc
                          |> Option.bind (StoryArc.tryCast key)
                          |> Option.exists (fun entry -> entry.Bound.IsNone || StoryArc.present world entry))

                  let shown =
                      worlds[index..]
                      |> Array.tryFindIndex (fun world -> StoryArc.nextTurn world |> Option.exists (fun next -> next.Key = beat.Key))

                  { Free = while' |> Array.exists (fun world -> not (StoryArc.isSafe world) || here world beat.Needs)
                    Took =
                      match shown, beat.Reached with
                      | Some shown, Some reached -> Some(reached - pages[index + shown].Number)
                      | _ -> None
                    AllHere = while' |> Array.exists (fun world -> here world beat.Needs)
                    PlaceHere = while' |> Array.exists (fun world -> here world places)
                    HasPlace = not places.IsEmpty
                    OpenedByPush = beat.Pushed = beat.Opened
                    Turn = beat.Turn
                    Pushed = beat.Pushed.IsSome
                    Reached = beat.Reached.IsSome
                    DueUnpushed = due
                    Split = sites.Length > 1
                    Unbound = beat.Needs |> List.exists (fun key -> (siteOf world key).IsNone)
                    PagesOpen = (beat.Reached |> Option.defaultValue (List.last pages).Number) - page } ]

    let ended = arc.Acts |> List.filter _.Ended.IsSome

    { Name = name
      Turns = pages |> List.filter isTurn |> List.length
      Beats = beats
      ActsBegun = arc.Acts |> List.filter _.Began.IsSome |> List.length
      ActsEnded = ended.Length
      EndedUnpushed =
        ended
        |> List.filter (fun act ->
            StoryArc.beatsOf act.Number arc
            |> List.forall (fun beat -> beat.Reached.IsNone || beat.Pushed.IsNone))
        |> List.length }

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Error _ -> [||]
            | Ok stories ->
                [| for scenario, seed, pages in stories do
                       if
                           pages |> List.filter isTurn |> List.length >= fewest
                           && (List.head pages).Number = 0
                           && (Evolve.ofPages pages).Arc.IsSome
                       then
                           // The same story is saved in several runs (replays, chronicle arms): known by its first pages.
                           let first = pages |> List.truncate 12 |> List.map _.Narration |> String.concat "\n"
                           first, story $"{Path.GetFileName run} {scenario}/{seed}" pages |]
        with error ->
            eprintfn "%s: %s" (Path.GetFileName run) (error.Message.Split('\n')[0])
            [||])

/// The longest copy of each story.
let stories =
    all
    |> Array.groupBy fst
    |> Array.map (fun (_, copies) -> copies |> Array.map snd |> Array.maxBy _.Turns)

printfn "%d saved stories, %d of them different" all.Length stories.Length

let share (kind: string) (held: Opened -> bool) (among: Opened list) =
    printfn "  %-58s %4d of %4d" kind (among |> List.filter held |> List.length) among.Length

let beats = stories |> Array.toList |> List.collect _.Beats
printfn "%d stories, %d turn pages, %d acts begun, %d ended (%d with no pushed beat reached in them)" stories.Length (stories |> Array.sumBy _.Turns) (stories |> Array.sumBy _.ActsBegun) (stories |> Array.sumBy _.ActsEnded) (stories |> Array.sumBy _.EndedUnpushed)

for name, turn in [ "node beats opened", false; "turning points opened", true ] do
    let among = beats |> List.filter (fun beat -> beat.Turn = turn)
    printfn "%s: %d" name among.Length
    share "pushed" _.Pushed among
    share "opened by the drift push, clues not found" _.OpenedByPush among
    let byClue = among |> List.filter (not << _.OpenedByPush)
    share "of those opened by clues: all its needs here at some page" _.AllHere byClue
    share "of those opened by clues: its place here at some page" _.PlaceHere byClue
    share "of those opened by clues: outside a safe place at some page" _.Free byClue
    let took = among |> List.choose _.Took |> List.sort
    if not took.IsEmpty then printfn "  pages from the line first shown to reached: median %d, p90 %d, of %d" took[took.Length / 2] took[took.Length * 9 / 10] took.Length
    share "of those opened by clues: it needs a place" _.HasPlace byClue
    share "of those opened by clues: reached" _.Reached byClue
    share "reached" _.Reached among
    share "reached, never pushed" (fun beat -> beat.Reached && not beat.Pushed) among
    share "line due at some page with no push" _.DueUnpushed among
    share "its needs stand in two or more places as it opens" _.Split among
    share "a need of it is nowhere yet" _.Unbound among
    share "never pushed, not reached: pages open 8 or more" (fun beat -> not beat.Pushed && not beat.Reached && beat.PagesOpen >= 8) among

let actEnds = stories |> Array.countBy _.ActsEnded |> Array.sortBy fst
printfn "stories by acts ended: %A" actEnds

let byLength =
    stories
    |> Array.groupBy (fun story -> if story.Turns >= 80 then "80+" elif story.Turns >= 40 then "40-79" else "20-39")
    |> Array.sortBy fst

for length, held in byLength do
    printfn "%s turn pages: %d stories, %d acts ended, %d turning points opened" length held.Length (held |> Array.sumBy _.ActsEnded) (held |> Array.sumBy (fun story -> story.Beats |> List.filter _.Turn |> List.length))

for story in stories |> Array.filter (fun story -> story.ActsEnded > 0) do
    let turning = story.Beats |> List.filter _.Turn
    printfn "ended: %s, %d pages, nodes reached %d (pushed %d), turning point pushed %b" (story.Name.Substring(0, min 60 story.Name.Length)) story.Turns (story.Beats |> List.filter (fun beat -> not beat.Turn && beat.Reached) |> List.length) (story.Beats |> List.filter (fun beat -> not beat.Turn && beat.Reached && beat.Pushed) |> List.length) (turning |> List.exists _.Pushed)

