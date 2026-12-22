// #272 offline (no model): how fast the main arc's own machinery moves, beat by beat, in the saved stories with an arc.
// A page-share hides it: one beat that never happens fills many pages. Each step is a waiting time in turn pages
// (fight rounds left out), estimated with the beats still waiting at a story's end counted as not yet (Kaplan-Meier).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/side-quests-227/pace.fsx [<run> ...] (default: every run)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let root = "I:/Repos/RPGGen/evals/runs"

let named = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let runs =
    if named.IsEmpty then
        Directory.GetDirectories root |> Array.map Path.GetFileName |> Array.sort |> Array.toList
    else
        named

let stories =
    [ for run in runs do
          let file = Path.Combine(root, run, "pages.jsonl")

          if File.Exists file then
              match Images.readSet file with
              | Ok read ->
                  for _, _, story in read do
                      if (Evolve.ofPages story).Arc.IsSome then
                          yield story
              | Error _ -> () ]

/// One wait: pages waited, and whether it ended in the event.
type Wait = { Pages: int; Happened: bool }

/// The share still waiting after each page, and the median.
let survival (waits: Wait list) =
    [ 1..40 ]
    |> List.scan
        (fun (_, share) page ->
            let atRisk = waits |> List.filter (fun wait -> wait.Pages >= page) |> List.length
            let hits = waits |> List.filter (fun wait -> wait.Pages = page && wait.Happened) |> List.length
            page, (if atRisk = 0 then share else share * (1.0 - float hits / float atRisk)))
        (0, 1.0)

let report (name: string) (waits: Wait list) =
    let curve = survival waits |> Map.ofList
    let at page = 100.0 * (1.0 - curve[page])

    let median =
        curve
        |> Map.toList
        |> List.tryFind (fun (_, share) -> share <= 0.5)
        |> Option.map (fst >> string)
        |> Option.defaultValue "over 40"

    printfn
        "%-46s n %4d, happened %4d; by page 2 %3.0f%%, 4 %3.0f%%, 8 %3.0f%%, 12 %3.0f%%, 24 %3.0f%%; median %s"
        name
        waits.Length
        (waits |> List.filter _.Happened |> List.length)
        (at 2)
        (at 4)
        (at 8)
        (at 12)
        (at 24)
        median

/// The turn pages of a story, each with the world before it and after it.
let turns (story: Page list) =
    let worlds =
        story |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip3 story (List.truncate story.Length worlds) (List.tail worlds)
    |> List.filter (fun (page, before, _) -> page.Number > 0 && page.Round.IsNone && not (World.partyDead before))

let beatWaits (wanted: World -> Beat -> bool) =
    [ for story in stories do
          let pages = turns story

          let lined =
              pages
              |> List.choose (fun (page, before, _) ->
                  StoryArc.nextTurn before
                  |> Option.filter (wanted before)
                  |> Option.map (fun beat ->
                      beat.Key,
                      StoryArc.eventsOf page
                      |> List.exists (fun event ->
                          match event with
                          | BeatReached(key, _) -> key = beat.Key
                          | _ -> false)))

          for _, found in lined |> List.groupBy fst do
              yield
                  { Pages = found.Length
                    Happened = found |> List.exists snd } ]

/// Every place, person and thing the beat needs is in the world and with the party.
let allHere (world: World) (beat: Beat) =
    beat.Needs
    |> List.forall (fun key ->
        world.Arc |> Option.bind (StoryArc.tryCast key) |> Option.exists (StoryArc.present world))

/// Pages with a clue of the aim's secret on offer: until the `wanted`th clue is found.
let clueWaits (wanted: int) =
    [ for story in stories do
          let offered =
              turns story
              |> List.choose (fun (page, before, after) ->
                  StoryArc.aim before
                  |> Option.bind (StoryArc.secretOf before.Notebook)
                  |> Option.bind (fun secret ->
                      let index = before.Notebook.Secrets |> List.findIndex (fun held -> held.Truth = secret.Truth)

                      let found (world: World) =
                          world.Notebook.Secrets
                          |> List.tryFind (fun held -> held.Truth = secret.Truth)
                          |> Option.map (fun held -> held.Clues |> List.filter _.FoundOn.IsSome |> List.length)
                          |> Option.defaultValue 0

                      let onOffer =
                          Notebook.cluesOnOffer before page.Number
                          |> List.exists (fun (clue, _) -> clue.Secret = index)

                      if onOffer && found before = wanted - 1 then Some(secret.Truth, found after >= wanted) else None))

          for _, found in offered |> List.groupBy fst do
              yield
                  { Pages = found.Length
                    Happened = found |> List.exists snd } ]

/// Every turn page from a beat becoming the aim until it opens by its clues, whatever held it: no clue in reach, no slot,
/// a safe place. A beat opened by the push counts as not yet. This is the real wait before a beat's line.
let openWaits (skipSafe: bool) =
    [ for story in stories do
          let aimed =
              turns story
              |> List.choose (fun (page, before, _) ->
                  StoryArc.aim before
                  |> Option.filter (fun beat -> beat.Opened.IsNone && not (skipSafe && StoryArc.isSafe before))
                  |> Option.map (fun beat ->
                      let events = StoryArc.eventsOf page

                      let brought =
                          events
                          |> List.exists (fun event ->
                              match event with
                              | BeatPushed(key, _) -> key = beat.Key
                              | _ -> false)

                      beat.Key,
                      not brought
                      && events
                         |> List.exists (fun event ->
                             match event with
                             | BeatOpened(key, _) -> key = beat.Key
                             | _ -> false)))

          for _, found in aimed |> List.groupBy fst do
              yield
                  { Pages = found.Length
                    Happened = found |> List.exists snd } ]

printfn "%d stories with an arc" stories.Length
report "aim -> opened by its clues, every page" (openWaits false)
report "aim -> opened by its clues, not safe places" (openWaits true)
report "clue on offer -> first clue" (clueWaits 1)
report "first clue -> second clue" (clueWaits 2)
report "line in the note -> happened, all" (beatWaits (fun _ _ -> true))
report "  not brought" (beatWaits (fun _ beat -> beat.Pushed.IsNone))
report "  not brought, all it needs is here" (beatWaits (fun world beat -> beat.Pushed.IsNone && allHere world beat))

report
    "  not brought, a need not in the world"
    (beatWaits (fun world beat -> beat.Pushed.IsNone && not (allHere world beat)))

report "  brought" (beatWaits (fun _ beat -> beat.Pushed.IsSome))

// Does the way a beat is written tell how soon it happens? (Beats not brought to the party.)
let written (name: string) (wanted: string -> bool) =
    report name (beatWaits (fun _ beat -> beat.Pushed.IsNone && wanted beat.What))

let wordCount (text: string) = text.Split(' ').Length

printfn ""

for low, high in [ 0, 12; 13, 16; 17, 20; 21, 99 ] do
    written $"  {low} to {high} words" (fun what -> wordCount what >= low && wordCount what <= high)

let twoParts (what: string) = what.Contains ", " || what.Contains " and " || what.Contains " while "
written "  one part (no comma, and, while)" (twoParts >> not)
written "  two parts or more" twoParts

/// The words name a place of the arc's cast.
let namesPlace (world: World) (beat: Beat) =
    world.Arc
    |> Option.exists (fun arc ->
        arc.Cast |> List.exists (fun entry -> entry.Kind = CastPlace && beat.What.Contains entry.Name))

report "  names a place" (beatWaits (fun world beat -> beat.Pushed.IsNone && namesPlace world beat))
report "  names no place" (beatWaits (fun world beat -> beat.Pushed.IsNone && not (namesPlace world beat)))

for count in 0..3 do
    report $"  needs {count}" (beatWaits (fun _ beat -> beat.Pushed.IsNone && beat.Needs.Length = count))

report "  a node" (beatWaits (fun _ beat -> beat.Pushed.IsNone && not beat.Turn))
report "  a turning point" (beatWaits (fun _ beat -> beat.Pushed.IsNone && beat.Turn))

// ---------- Forecast: a five-beat side quest at this pace (docs/design/side-quests-in-play.md) ----------
// The hook is taken on page 0. Obstacle, setback and climax each open by their clues (`openWaits`), and then
// happen; the reward comes 2 pages after the climax. Each wait is independent of the others. Few beats are still watched after 24 pages, so read the early quarter
// and the median, never the far tail. `limit`: after this many pages with its line, an obstacle or setback steps aside
// (an idea, not the design). `clued`: how many of the three beats need clues.
let horizon = 160

/// The chance that a wait ends on each page 1..40 (what is left by then never ends).
let chances (waits: Wait list) =
    survival waits |> List.map snd |> List.pairwise |> List.map (fun (before, after) -> before - after)

/// The chance that two waits, one after the other, end on each page.
let next (first: float list) (second: float list) =
    let one, two = List.toArray first, List.toArray second

    [ for total in 0 .. horizon - 1 ->
          Seq.sum (
              seq {
                  for page in 0..total do
                      if page < one.Length && total - page < two.Length then
                          one[page] * two[total - page]
              }
          ) ]

/// Index = pages waited: a wait of 1 page or more, a fixed wait.
let pagesOf (waits: Wait list) = 0.0 :: chances waits
let fixedWait pages = List.init (pages + 1) (fun index -> if index = pages then 1.0 else 0.0)

let stepsAside (limit: int option) (wait: float list) =
    match limit with
    | None -> wait
    | Some limit ->
        let before = wait |> List.truncate limit
        before @ [ 1.0 - List.sum before ]

let clues = pagesOf (openWaits false)
let happens = pagesOf (beatWaits (fun _ beat -> beat.Pushed.IsNone))

let quest (clued: int) (limit: int option) =
    let node = stepsAside limit happens

    [ yield! List.replicate clued clues; node; node; happens; fixedWait 2 ] |> List.reduce next

let within (pages: int) (wait: float list) = 100.0 * (wait |> List.truncate (pages + 1) |> List.sum)

/// The first page by which this share of quests is paid.
let reaches (share: float) (wait: float list) =
    [ 0 .. horizon - 1 ]
    |> List.tryFind (fun page -> within page wait >= share)
    |> Option.map string
    |> Option.defaultValue "never"

printfn ""

for name, clued, limit in
    [ "three beats with clues", 3, None
      "two beats with clues", 2, None
      "no clues at all", 0, None
      "three, steps aside after 8", 3, Some 8
      "three, steps aside after 4", 3, Some 4 ] do
    let whole = quest clued limit

    printfn
        "side quest paid, %-27s: a quarter by page %s, half by page %s; by page 24 %3.0f%%, by 48 %3.0f%%"
        name
        (reaches 25.0 whole)
        (reaches 50.0 whole)
        (within 24 whole)
        (within 48 whole)

for beats in 1..3 do
    let whole = List.replicate beats [ clues; happens ] |> List.concat |> List.reduce next

    printfn
        "%d side beats happened: a quarter by page %s, half by page %s; by 24 %.0f%%, by 48 %.0f%%"
        beats
        (reaches 25.0 whole)
        (reaches 50.0 whole)
        (within 24 whole)
        (within 48 whole)
