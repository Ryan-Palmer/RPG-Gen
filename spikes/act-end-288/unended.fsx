// #288: why act 1 did not end, over the long saved stories of the builds with #469. No model. After a build, from the
// repository root: dotnet fsi spikes/act-end-288/unended.fsx
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

// The landed shape of #469 and later: not its two earlier trial shapes, not the dropped pointing rule, and not the
// hunt's copies of one story.
let private wanted =
    [ "way-new3-"; "again-head-"; "campaign-file-"; "campaign-made-"; "campaign-truth-" ]

let private stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let stamped = Path.GetFileName folder
          let name = if stamped.Length > 16 then stamped.Substring 16 else stamped

          if Path.GetFileName folder >= "20261227" && wanted |> List.exists (fun w -> name.StartsWith w) then
              match StoryJudge.readStories folder with
              | Ok found ->
                  for story in found do
                      if story.Pages.Length > 20 then
                          yield name, List.ofSeq story.Pages
              | Error _ -> () ]

for name, pages in stories do
    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail

    let final = List.last worlds
    let arc = final.Arc.Value
    let act = arc.Acts |> List.find (fun act -> act.Number = 1)
    let last = pages.Length - 1

    match act.Ended with
    | Some page -> printfn $"{name}: ENDED on page {page}"
    | None ->
        let beats = StoryArc.beatsOf 1 arc
        let smaller = beats |> List.filter (fun beat -> not beat.Turn)
        let turn = StoryArc.turnOf 1 arc
        let needed = StoryArc.nodesForTurn final

        let events (wanted: Event -> BeatKey option) (key: BeatKey) =
            [ for i, page in List.indexed pages do
                  for event in Evolve.pageEvents page do
                      if wanted event = Some key then
                          yield i ]

        // The first page after which the turning point may come (comingBeats' rule).
        let opened =
            worlds
            |> List.tryFindIndex (fun world ->
                let now = StoryArc.beatsOf 1 world.Arc.Value |> List.filter (fun beat -> not beat.Turn)

                not now.IsEmpty
                && (let waiting = now |> List.filter StoryArc.waiting
                    now.Length - waiting.Length >= needed || waiting.IsEmpty))

        let about (beat: Beat) =
            let place = StoryArc.placeOf arc beat

            let there =
                [ for i, world in List.indexed worlds do
                      if place = Some world.PartyLocation then
                          yield i ]

            let due =
                events
                    (function
                    | BeatDue(k, _) -> Some k
                    | _ -> None)
                    beat.Key

            let given =
                events
                    (function
                    | BeatGiven(k, _) -> Some k
                    | _ -> None)
                    beat.Key

            let told =
                events
                    (function
                    | WayFound(k, _, _) -> Some k
                    | _ -> None)
                    beat.Key

            let state =
                if beat.Reached.IsSome then $"reached {beat.Reached.Value}"
                elif beat.Lost.IsSome then "lost"
                else "waits"

            let placeName = place |> Option.map (World.placeName final) |> Option.defaultValue "no place"

            $"{StoryArc.beatKey beat.Key} {state}; {placeName}: there on {there.Length} pages {List.truncate 4 there}, due {due.Length}, given {given.Length}, way told {told.Length}"

        let lostTurn = beats |> List.exists (fun beat -> beat.Turn && beat.Lost.IsSome) && turn.IsNone

        printfn
            $"\n{name}: NOT ENDED at page {last}; smaller {StoryArc.reachedNodes 1 arc} of {smaller.Length} reached, {needed} needed; turning point open from {opened}; turn lost {lostTurn}"

        match turn, opened with
        | Some beat, Some from ->
            let after = List.filter (fun i -> i >= from)
            let place = StoryArc.placeOf arc beat

            let there =
                after
                    [ for i, world in List.indexed worlds do
                          if place = Some world.PartyLocation then
                              yield i ]

            let due =
                after (
                    events
                        (function
                        | BeatDue(k, _) -> Some k
                        | _ -> None)
                        beat.Key
                )

            let told =
                after (
                    events
                        (function
                        | WayFound(k, _, _) -> Some k
                        | _ -> None)
                        beat.Key
                )

            printfn
                $"  since it opened: {last - from} turns left; at its place on {there.Length} pages {there}; due on {due}; way told on {told}"
        | _ -> ()

        for beat in beats do
            let mark = if beat.Turn then "TURN " else "     "
            printfn $"  {mark}{about beat}"

        let moved =
            [ for i, page in List.indexed pages do
                  if Evolve.pageEvents page |> List.exists (fun e -> e.IsBeatReached || e.IsBeatGiven) then
                      yield i ]

        printfn $"  events given or reached on {moved}"

// ---------- Where the pages went, and what a perfect cure could gain on the paths walked ----------

/// Act 1 replayed over the party's saved places with every event told as soon as the rules let it be: one a page, the
/// turning point after enough smaller ones. `lag`: the pages the party must still be there after arriving (the game
/// tells an event on the page after it is found due: 1). `smallersOnly` and `turnOnly`: cure only those, and keep the
/// saved story's own for the rest. The page on which act 1 would end.
let private cured (lag: int) (smallers: bool) (turns: bool) (pages: Page list) (worlds: World list) =
    let final = List.last worlds
    let arc = final.Arc.Value
    let beats = StoryArc.beatsOf 1 arc
    let needed = StoryArc.nodesForTurn final
    let smaller = beats |> List.filter (fun beat -> not beat.Turn)
    let turn = beats |> List.find _.Turn
    let places = worlds |> List.map _.PartyLocation |> Array.ofList

    let stood (i: int) (beat: Beat) =
        let place = StoryArc.placeOf arc beat
        // A lag of -1: on the pressed page itself, else on the page after.
        let pressed = (pages[i].Input: string).StartsWith "We go "

        let lag =
            if lag >= 0 then lag
            elif pressed then 0
            else 1

        i >= lag && [ i - lag .. i ] |> List.forall (fun j -> place = Some places[j])

    [ 1 .. pages.Length - 1 ]
    |> List.fold
        (fun (told: Set<BeatKey>, ended: int option) i ->
            let saved =
                Evolve.pageEvents pages[i]
                |> List.choose (function
                    | BeatReached(key, _) -> Some key
                    | _ -> None)

            // What the saved story told stays told: a cure only adds.
            let told = Set.union told (Set.ofList saved)

            let over = smaller |> List.filter (fun beat -> told.Contains beat.Key) |> List.length
            let open' = over >= needed || over = smaller.Length

            let now =
                [ if smallers then
                      yield! smaller |> List.filter (fun beat -> not (told.Contains beat.Key) && stood i beat)
                  if turns && open' && stood i turn then
                      yield turn ]
                |> List.tryHead

            let told = now |> Option.map (fun beat -> told.Add beat.Key) |> Option.defaultValue told

            match ended with
            | Some _ -> told, ended
            | None -> told, (if told.Contains turn.Key then Some i else None))
        (Set.empty, None)
    |> snd

let private cures =
    [ "every event told the page after the party stands there", (1, true, true)
      "every event told on the page that arrives", (0, true, true)
      "only the turning point told (page after)", (1, false, true)
      "only the smaller events told (page after)", (1, true, false)
      "every event told once the party has stayed two pages", (2, true, true)
      "only the turning point told on the page that arrives", (0, false, true)
      "every event on the pressed page, else on the page after", (-1, true, true) ]

printfn "\n== Perfect cures on the walked paths (of the stories whose act 1 did not end)"

for label, (lag, smallers, turns) in cures do
    let gained =
        [ for name, pages in stories do
              let worlds =
                  pages
                  |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  |> List.tail

              let ended =
                  (List.last worlds).Arc.Value.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsSome)

              if not ended then
                  match cured lag smallers turns pages worlds with
                  | Some page -> yield $"{name} p{page}"
                  | None -> () ]

    let list = String.concat ", " gained
    printfn $"  {gained.Length}  {label}: {list}"

printfn "\n== Where the pages of the unended stories went (pages 1 to 36)"

let private spent =
    [ for name, pages in stories do
          let worlds =
              pages
              |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              |> List.tail

          let arc = (List.last worlds).Arc.Value

          if arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone) then
              let beats = StoryArc.beatsOf 1 arc
              let all = beats |> List.choose (StoryArc.placeOf arc) |> Set.ofList

              for i in 1 .. pages.Length - 1 do
                  let here = worlds[i].PartyLocation

                  let waiting =
                      beats
                      |> List.exists (fun beat ->
                          StoryArc.placeOf arc beat = Some here
                          && (StoryArc.tryBeat beat.Key worlds[i].Arc.Value |> Option.exists StoryArc.waiting))

                  let kind =
                      if waiting then "at a place where an event still waits"
                      elif all.Contains here then "at an event's place with nothing left there"
                      else "at a place with no event of the act"

                  yield i, kind ]

for kind, found in spent |> List.countBy snd do
    printfn $"  {found} pages {kind}"

for low, high in [ 1, 12; 13, 24; 25, 36 ] do
    let events =
        [ for _, pages in stories do
              let ended =
                  (Evolve.ofPages pages).Arc.Value.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsSome)

              if not ended then
                  for i in low .. min high (pages.Length - 1) do
                      for event in Evolve.pageEvents pages[i] do
                          if event.IsBeatReached then
                              yield i ]

    printfn $"  act 1 events that happened on pages {low} to {high}: {events.Length}"

// For each event still missing at the end of an unended story: the pages that began with the party at its place while
// the rules allowed it (a smaller one, or the turning point once open).
let private missing =
    [ for name, pages in stories do
          let worlds =
              pages
              |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              |> List.tail

          let final = List.last worlds
          let arc = final.Arc.Value

          if arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone) then
              for beat in StoryArc.beatsOf 1 arc |> List.filter StoryArc.waiting do
                  let beside =
                      worlds
                      |> List.take (worlds.Length - 1)
                      |> List.filter (fun world -> StoryArc.atParty world |> List.exists (fun b -> b.Key = beat.Key))
                      |> List.length

                  yield name, StoryArc.beatKey beat.Key, beat.Turn, beside ]

printfn "\n== Events missing at the end of the unended stories, by the pages the party stood beside them"

for label, low, high in [ "never", 0, 0; "1 or 2 pages", 1, 2; "3 to 9", 3, 9; "10 and more", 10, 999 ] do
    let found = missing |> List.filter (fun (_, _, _, n) -> n >= low && n <= high)
    let turns = found |> List.filter (fun (_, _, turn, _) -> turn) |> List.length
    let unended = found |> List.map (fun (name, _, _, _) -> name) |> List.distinct |> List.length
    printfn $"  {label}: {found.Length} events ({turns} turning points) in {unended} stories"

for name, key, _, beside in missing do
    if beside >= 10 then
        printfn $"  {name} {key}: {beside} pages"

// What stood in the way on each of those pages, from the saved state and the run's own calls.
let private blockers =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let stamped = Path.GetFileName folder
          let name = if stamped.Length > 16 then stamped.Substring 16 else stamped

          if stamped >= "20261227" && wanted |> List.exists (fun w -> name.StartsWith w) then
              for story in StoryJudge.readStories folder |> Result.defaultValue [] do
                  let pages = List.ofSeq story.Pages

                  let worlds =
                      pages
                      |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                      |> List.tail

                  let arc = (List.last worlds).Arc.Value

                  if pages.Length > 20 && arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone) then
                      let asked =
                          File.ReadAllLines(
                              Path.Combine(folder, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl")
                          )
                          |> Array.choose (fun line ->
                              let call = JsonDocument.Parse(line).RootElement

                              let text (key: string) =
                                  match call.TryGetProperty key with
                                  | true, value -> value.ToString()
                                  | _ -> ""

                              if text "Stage" = "eventcheck" then Some(int (text "Number")) else None)
                          |> Set.ofArray

                      for beat in StoryArc.beatsOf 1 arc |> List.filter StoryArc.waiting do
                          for i, world in List.indexed worlds do
                              if
                                  i < pages.Length - 1
                                  && StoryArc.atParty world |> List.exists (fun b -> b.Key = beat.Key)
                              then
                                  let upTo = List.take (i + 1) pages
                                  let free (b: Beat) = (StoryArc.awaited world upTo b).IsEmpty

                                  let first =
                                      StoryArc.atParty world
                                      |> List.tryFind free
                                      |> Option.orElse (List.tryHead (StoryArc.atParty world))

                                  let due =
                                      Evolve.pageEvents pages[i]
                                      |> List.exists (function
                                          | BeatDue(key, _) -> key = beat.Key
                                          | _ -> false)

                                  let why =
                                      if world.Combat.IsSome || world.Notebook.Danger.IsSome then "a fight or a danger stood"
                                      elif not (free beat) then "it waits for a person who is elsewhere"
                                      elif (first |> Option.map _.Key) <> Some beat.Key then "another event of the place goes first"
                                      elif due then "found due, then held or left"
                                      elif asked.Contains i then "the model was not sure the heroes are there"
                                      else "not asked, another reason"

                                  yield $"{name}/{story.Seed}", StoryArc.beatKey beat.Key, why ]

printfn "\n== The pages beside a missing event: what stood in the way"

for why, found in blockers |> List.countBy (fun (_, _, why) -> why) |> List.sortByDescending snd do
    let events =
        blockers
        |> List.filter (fun (_, _, w) -> w = why)
        |> List.map (fun (s, k, _) -> s, k)
        |> List.distinct

    let storiesHit = events |> List.map fst |> List.distinct
    printfn $"  {found, 4} pages, {events.Length} events, {storiesHit.Length} stories: {why}"

// How each ended act 1 got its turning point: given on the page after it was found due, or counted from the page itself.
printfn "\n== How the turning point came in the ended stories"

for name, pages in stories do
    let arc = (Evolve.ofPages pages).Arc.Value

    if arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsSome) then
        let turn = StoryArc.beatsOf 1 arc |> List.find _.Turn

        let on (wanted: Event -> bool) =
            [ for i, page in List.indexed pages do
                  if Evolve.pageEvents page |> List.exists wanted then
                      yield i ]

        let due =
            on (function
                | BeatDue(key, _) -> key = turn.Key
                | _ -> false)

        let given =
            on (function
                | BeatGiven(key, _) -> key = turn.Key
                | _ -> false)

        let reached =
            on (function
                | BeatReached(key, _) -> key = turn.Key
                | _ -> false)

        printfn $"  {name}: due {due}, given {given}, counted {reached}"

// The arrival pages (the party's place changed): how many moves did code have to make, the map's own included.
let private arrivals =
    [ for _, pages in stories do
          let worlds =
              pages
              |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              |> List.tail

          for i in 1 .. pages.Length - 1 do
              if worlds[i].PartyLocation <> worlds[i - 1].PartyLocation then
                  let count (key: string) = pages[i].Timings.TryFind key |> Option.defaultValue 0.0
                  yield count "pressmoved" > 0.0, pages[i].Input ]

let private pressed = arrivals |> List.filter fst |> List.length

let private travel =
    arrivals
    |> List.filter (fun (_, input) -> input.StartsWith "We go to " || input.StartsWith "We go back to ")
    |> List.length

printfn $"\n== Arrival pages: {arrivals.Length}; code made the move on {pressed}; typed as a map press on {travel}"

printfn "\n== The turning point's blockers in the stories where it was open and the party stood by"

for why, found in
    blockers
    |> List.filter (fun (story, key, _) ->
        stories
        |> List.exists (fun (name, pages) ->
            story.StartsWith(name + "/")
            && (StoryArc.beatsOf 1 (Evolve.ofPages pages).Arc.Value
                |> List.exists (fun beat -> beat.Turn && StoryArc.beatKey beat.Key = key))))
    |> List.countBy (fun (story, _, why) -> story, why)
    |> List.sort do
    printfn $"  {why}: {found}"

// The proposal by itself: on top of what the story told, only a page on which a press took the party (a near way) tells
// the event that waits where they arrive, and never past a fight, a danger or an awaited person. Nothing else is cured.
let private pressedOnly (pages: Page list) (worlds: World list) =
    let arc = (List.last worlds).Arc.Value
    let beats = StoryArc.beatsOf 1 arc
    let needed = StoryArc.nodesForTurn (List.last worlds)
    let smaller = beats |> List.filter (fun beat -> not beat.Turn)
    let turn = beats |> List.find _.Turn

    [ 1 .. pages.Length - 1 ]
    |> List.fold
        (fun (told: Set<BeatKey>, ended: int option, arrivals, told') i ->
            let saved =
                Evolve.pageEvents pages[i]
                |> List.choose (function
                    | BeatReached(key, _) -> Some key
                    | _ -> None)

            let told = Set.union told (Set.ofList saved)
            let over = smaller |> List.filter (fun beat -> told.Contains beat.Key) |> List.length
            let open' = over >= needed || over = smaller.Length
            let before, after = worlds[i - 1], worlds[i]

            let near =
                (pages[i].Input: string).StartsWith "We go "
                && after.PartyLocation <> before.PartyLocation
                && (match PartyMove.press (List.take i pages) before pages[i].Rolls after.PartyLocation with
                    | Some(PartyMove.Goes _) -> true
                    | _ -> false)

            let now =
                if not near || before.Combat.IsSome || before.Notebook.Danger.IsSome then
                    None
                else
                    beats
                    |> List.filter (fun beat ->
                        not (told.Contains beat.Key)
                        && (not beat.Turn || open')
                        && StoryArc.placeOf arc beat = Some after.PartyLocation
                        && (StoryArc.awaited after (List.take (i + 1) pages) beat).IsEmpty)
                    |> List.sortBy _.Turn
                    |> List.tryHead

            let told = now |> Option.map (fun beat -> told.Add beat.Key) |> Option.defaultValue told

            let ended = ended |> Option.orElse (if told.Contains turn.Key then Some i else None)

            told, ended, arrivals + (if near then 1 else 0), told' + (if now.IsSome then 1 else 0))
        (Set.empty, None, 0, 0)

printfn "\n== The proposal alone, holds kept, near presses only"

let private alone =
    [ for name, pages in stories do
          let worlds =
              pages
              |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
              |> List.tail

          let arc = (List.last worlds).Arc.Value
          let _, ended, arrivals, told = pressedOnly pages worlds
          let unended = arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)
          yield name, unended, ended, arrivals, told ]

let private arrivalsNear = alone |> List.sumBy (fun (_, _, _, n, _) -> n)

let private eventsTold =
    alone |> List.filter (fun (_, u, _, _, _) -> u) |> List.sumBy (fun (_, _, _, _, t) -> t)

let private nowEnd =
    alone
    |> List.choose (fun (name, unended, ended, _, _) ->
        if unended then ended |> Option.map (fun page -> $"{name} p{page}") else None)

let private listed = String.concat ", " nowEnd
printfn $"  near press arrivals in all 21: {arrivalsNear}; events it would add in the unended stories: {eventsTold}"
printfn $"  unended stories that end: {nowEnd.Length}: {listed}"
