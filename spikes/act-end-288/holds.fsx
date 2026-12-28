/// #288: for each page at a place where an event waits, what kept the event back; and by replay, what a press that
/// brings the event, a limit on holds, or both, would do. Saved runs, no model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private wanted =
    [ "way-new3-"; "again-head-"; "campaign-file-"; "campaign-made-"; "campaign-truth-" ]

type private Call =
    { Page: int
      Stage: string
      Question: string
      Odds: string }

type private Story =
    {
        Name: string
        Pages: Page list
        /// The world after each page.
        Worlds: World array
        Calls: Call list
        Arc: Arc
        Unended: bool
    }

let private readCalls (file: string) =
    [ for line in File.ReadLines file do
          let call = JsonDocument.Parse(line).RootElement

          let text (key: string) =
              match call.TryGetProperty key with
              | true, value -> value.ToString()
              | _ -> ""

          match Int32.TryParse(text "Number") with
          | true, number ->
              yield
                  { Page = number
                    Stage = text "Stage"
                    Question = text "Question"
                    Odds = text "Odds" }
          | _ -> () ]

// The 21 long stories of docs/design/act-unended.md; each wrote all of its own pages.
let private stories =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let stamped = Path.GetFileName folder
          let name = if stamped.Length > 16 then stamped.Substring 16 else stamped

          if stamped >= "20261227" && wanted |> List.exists (fun prefix -> name.StartsWith prefix) then
              for story in StoryJudge.readStories folder |> Result.defaultValue [] do
                  let pages = List.ofSeq story.Pages

                  if pages.Length > 20 then
                      let worlds =
                          pages
                          |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                          |> List.tail
                          |> Array.ofList

                      let arc = (Array.last worlds).Arc.Value

                      yield
                          { Name = $"{name}/{story.Seed}"
                            Pages = pages
                            Worlds = worlds
                            Calls =
                              readCalls (
                                  Path.Combine(folder, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl")
                              )
                            Arc = arc
                            Unended = arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone) } ]

let private on (story: Story) (number: int) (wanted: Event -> bool) =
    Evolve.pageEvents story.Pages[number] |> List.exists wanted

let private yesOdds (call: Call) =
    // "NO 0.85, YES 0.15 / NO 0.22, YES 0.78": the chance of YES in each order.
    Text.RegularExpressions.Regex.Matches(call.Odds, @"YES (\d\.\d+)")
    |> Seq.map (fun found -> float found.Groups[1].Value)
    |> List.ofSeq

/// The beats of act 1 that wait at the party's place and that the rules allow (the turning point only once open).
let private standing (story: Story) (world: World) =
    let arc = story.Arc
    let beats = StoryArc.beatsOf 1 world.Arc.Value
    let smaller = beats |> List.filter (fun beat -> not beat.Turn)
    let over = smaller |> List.filter (StoryArc.waiting >> not) |> List.length

    let isOpen = over >= StoryArc.nodesForTurn (Array.last story.Worlds) || over = smaller.Length

    beats
    |> List.filter (fun beat ->
        StoryArc.waiting beat
        && (not beat.Turn || isOpen)
        && StoryArc.placeOf arc beat = Some world.PartyLocation)

/// What kept the event of page `number`'s place back from page `number`. None: an event was told on it.
let private hold (story: Story) (number: int) (beat: Beat) : string =
    let before = story.Worlds[number - 1]
    let page = story.Pages[number]
    let calls = story.Calls |> List.filter (fun call -> call.Page = number)
    let earlier = story.Calls |> List.filter (fun call -> call.Page = number - 1)
    let has (stage: string) = calls |> List.exists (fun call -> call.Stage = stage)

    let due =
        on story (number - 1) (function
            | BeatDue _ -> true
            | _ -> false)

    if before.PartyLocation <> story.Worlds[number].PartyLocation then
        "the page that arrives is never told one"
    elif not due then
        let upTo = List.take number story.Pages

        if before.Combat.IsSome then
            "a fight"
        elif before.Notebook.Danger.IsSome then
            "a stand-off (a danger in play)"
        elif on story (number - 1) _.IsBeatGiven then
            "the page before told an event"
        elif number = 1 then
            "the opening page is not asked about"
        elif not (StoryArc.awaited before upTo beat).IsEmpty then
            "it waits for a person who is elsewhere"
        else
            let asked =
                earlier
                |> List.filter (fun call -> call.Stage = "eventcheck" && call.Question.Contains "are the heroes at")

            match asked with
            | [] -> "not asked (not a turn page)"
            | call :: _ when yesOdds call |> List.forall (fun odds -> odds >= 0.9) ->
                "asked: told already, or another event first"
            | _ -> "the model was not sure that the heroes are there"
    elif page.Round.IsSome then
        "a fight"
    elif
        (page.Timings.TryFind "pressmoved" |> Option.exists (fun value -> value > 0.0))
        || page.Input.StartsWith "We go "
    then
        "the party pressed the map"
    elif has "awaycheck" then
        "the going-away question"
    elif before.Combat.IsSome then
        "a fight"
    elif before.Notebook.Danger.IsSome then
        "a stand-off (a danger in play)"
    elif
        page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | TakeRest _ -> true
            | _ -> false)
    then
        "a rest"
    elif
        page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | Attack _
            | Flee _ -> true
            | _ -> false)
    then
        "an attack or a flight"
    elif before.Notebook.Pending |> List.exists _.IsComplication then
        "a complication was due"
    elif before.Notebook.Secrets |> List.exists (fun secret -> secret.EarnedOn = Some(number - 1)) then
        "a truth earned the page before"
    elif has "joincheck" then
        "somebody was asked to join"
    elif has "asked" || has "spokencheck" then
        "a talk: somebody answers"
    elif has "askedforcheck" || has "workcheck" || has "jobcheck" then
        "a side job or a person in the way"
    else
        "due, not asked: another hold (side job, truth)"

// The pages at a waiting place in the unended stories, one hold each (the event that would have gone first).
let private heldPages =
    [ for story in stories do
          for number in 1 .. story.Pages.Length - 1 do
              let after = story.Worlds[number]

              let waiting =
                  StoryArc.beatsOf 1 after.Arc.Value
                  |> List.filter (fun beat ->
                      StoryArc.waiting beat && StoryArc.placeOf story.Arc beat = Some after.PartyLocation)

              if story.Unended && not waiting.IsEmpty then
                  let beats = standing story after

                  let why, turn =
                      if on story number _.IsBeatGiven then
                          "another event was told on this page", false
                      elif beats.IsEmpty then
                          "only the turning point waits, and it is not open", true
                      else
                          let first =
                              beats
                              |> List.tryFind (
                                  StoryArc.awaited after (List.take (number + 1) story.Pages) >> List.isEmpty
                              )
                              |> Option.defaultValue beats.Head

                          hold story number first, beats |> List.exists _.Turn

                  yield story.Name, number, why, turn ]

/// The longest run of pages in a row in one story that have this reason.
let private longest (rows: (string * int * string * bool) list) =
    rows
    |> List.groupBy (fun (name, _, _, _) -> name)
    |> List.map (fun (_, found) ->
        found
        |> List.map (fun (_, number, _, _) -> number)
        |> List.sort
        |> List.fold
            (fun (run, last, best) number ->
                let run = if number = last + 1 then run + 1 else 1
                run, number, max best run)
            (0, -10, 0)
        |> fun (_, _, best) -> best)
    |> List.max

let private table (title: string) (rows: (string * int * string * bool) list) =
    printfn $"\n== {title}: {rows.Length} pages"

    for why, found in rows |> List.groupBy (fun (_, _, why, _) -> why) |> List.sortByDescending (snd >> List.length) do
        let inStories = found |> List.map (fun (name, _, _, _) -> name) |> List.distinct |> List.length

        printfn $"  {found.Length, 3} pages, {inStories, 2} stories, most in a row {longest found}: {why}"

table "Pages at a place where an event waits, unended stories" heldPages

// The six stories of the largest cause: the turning point open, the party at its place, not told.
let private six =
    [ "way-new3-compass-2/"
      "way-new3-bell-3/"
      "way-new3-compass-3/"
      "campaign-made-1/"
      "campaign-file-3/"
      "again-head-bell-2/" ]

printfn "\n== The six: pages at the open turning point's place, page: hold"

for story in stories do
    if six |> List.exists (fun prefix -> story.Name.StartsWith prefix) then
        let turnPlace = StoryArc.beatsOf 1 story.Arc |> List.find _.Turn |> StoryArc.placeOf story.Arc

        let rows =
            [ for number in 1 .. story.Pages.Length - 1 do
                  let after = story.Worlds[number]

                  if Some after.PartyLocation = turnPlace && standing story after |> List.exists _.Turn then
                      let beats = standing story after

                      let first =
                          beats
                          |> List.tryFind (StoryArc.awaited after (List.take (number + 1) story.Pages) >> List.isEmpty)
                          |> Option.defaultValue beats.Head

                      let why =
                          if on story number _.IsBeatGiven then "another event told"
                          elif not first.Turn then $"another event first: {hold story number first}"
                          else hold story number first

                      yield $"p{number}: {why}" ]

        let shown = String.concat "; " rows
        printfn $"  {story.Name} ({rows.Length}): {shown}"

// Pages that began beside a due event and ended somewhere else: not in the table above, which counts where pages end.
let private left =
    [ for story in stories do
          if story.Unended then
              for number in 1 .. story.Pages.Length - 1 do
                  let due =
                      on story (number - 1) (function
                          | BeatDue _ -> true
                          | _ -> false)

                  if due && story.Worlds[number - 1].PartyLocation <> story.Worlds[number].PartyLocation then
                      yield story.Pages[number].Input.StartsWith "We go " ]

let private leftPressed = left |> List.filter id |> List.length

printfn
    $"\n== Began beside a due event and ended elsewhere: {left.Length} pages ({leftPressed} pressed, the rest typed)"

// ---- Replay ----

type private Added =
    {
        Story: string
        Page: int
        Forced: bool
        /// The story never told this event on any page (else the cure only tells it sooner).
        New: bool
        /// The going-away question, where it was asked, said in both orders that the party leaves.
        Leaves: bool
        Talk: bool
        Input: string
    }

type private Cure =
    {
        Press: bool
        /// The most pages at the place that one event is held. None: as today.
        Limit: int option
        /// Beyond a fight, a hero down and a party that has set out, the limit also leaves these holds in place.
        KeepStandOff: bool
        KeepAwaited: bool
        KeepLeaves: bool
        /// The "are the heroes there?" question of the page before, sure in both orders that they are not.
        KeepNotThere: bool
    }

let private asked =
    { Press = false
      Limit = None
      KeepStandOff = false
      KeepAwaited = false
      KeepLeaves = false
      KeepNotThere = false }

/// Replays a story's own pages with the cure added to what it told, until act 1 ends. Gives the page that told the
/// turning point, and the events the cure told.
let private replay (cure: Cure) (story: Story) : int option * Added list =
    let turnKey = (StoryArc.beatsOf 1 story.Arc |> List.find _.Turn).Key
    let smallers = StoryArc.beatsOf 1 story.Arc |> List.filter (fun beat -> not beat.Turn)
    let needed = StoryArc.nodesForTurn (Array.last story.Worlds)

    let everTold =
        story.Pages
        |> List.collect Evolve.pageEvents
        |> List.choose (function
            | BeatReached(key, _) -> Some key
            | _ -> None)
        |> Set.ofList

    [ 1 .. story.Pages.Length - 1 ]
    |> List.fold
        (fun (told: Set<BeatKey>, ended: int option, held: Map<BeatKey, int>, extra: Added list) number ->
            if ended.IsSome then
                told, ended, held, extra
            else
                let page = story.Pages[number]
                let before, after = story.Worlds[number - 1], story.Worlds[number]
                let upTo = List.take number story.Pages

                let saved =
                    Evolve.pageEvents page
                    |> List.choose (function
                        | BeatReached(key, _) -> Some key
                        | _ -> None)

                let told = Set.union told (Set.ofList saved)
                let over = smallers |> List.filter (fun beat -> told.Contains beat.Key) |> List.length
                let isOpen = over >= needed || over = smallers.Length

                let at (place: LocationId) =
                    StoryArc.beatsOf 1 story.Arc
                    |> List.filter (fun beat ->
                        not (told.Contains beat.Key)
                        && (not beat.Turn || isOpen)
                        && StoryArc.placeOf story.Arc beat = Some place)

                let moved = before.PartyLocation <> after.PartyLocation
                let fight = before.Combat.IsSome || page.Round.IsSome
                let standOff = before.Notebook.Danger.IsSome

                let down =
                    before.Party
                    |> List.choose before.Characters.TryFind
                    |> List.exists (fun character -> character.Life <> Dead && not (Sheet.canAct character))

                let talk =
                    story.Calls
                    |> List.exists (fun call ->
                        call.Page = number && (call.Stage = "asked" || call.Stage = "joincheck"))

                let pressed =
                    page.Input.StartsWith "We go "
                    || (page.Timings.TryFind "pressmoved" |> Option.exists (fun value -> value > 0.0))

                let leaves =
                    story.Calls
                    |> List.exists (fun call ->
                        call.Page = number
                        && call.Stage = "awaycheck"
                        && not (yesOdds call).IsEmpty
                        && yesOdds call |> List.forall (fun yes -> yes >= 0.8))

                let notThere =
                    story.Calls
                    |> List.exists (fun call ->
                        call.Page = number - 1
                        && call.Stage = "eventcheck"
                        && call.Question.Contains "are the heroes at"
                        && not (yesOdds call).IsEmpty
                        && yesOdds call |> List.forall (fun yes -> yes <= 0.1))

                let flees =
                    page.Actions
                    |> List.exists (fun action ->
                        match action.Kind with
                        | Flee _ -> true
                        | _ -> false)

                let press =
                    if
                        cure.Press
                        && pressed
                        && moved
                        && not fight
                        && not standOff
                        && (match PartyMove.press upTo before page.Rolls after.PartyLocation with
                            | Some(PartyMove.Goes _) -> true
                            | _ -> false)
                    then
                        at after.PartyLocation
                        |> List.filter (fun beat ->
                            (StoryArc.awaited after (List.take (number + 1) story.Pages) beat).IsEmpty)
                        |> List.sortBy _.Turn
                        |> List.tryHead
                    else
                        None

                // The events this page began beside.
                let here = at before.PartyLocation

                let forced =
                    match cure.Limit with
                    | Some limit when
                        saved.IsEmpty
                        && press.IsNone
                        && not fight
                        && not down
                        && not pressed
                        && not flees
                        && not (cure.KeepStandOff && standOff)
                        && not (cure.KeepLeaves && leaves)
                        && not (cure.KeepNotThere && notThere)
                        ->
                        here
                        |> List.filter (fun beat ->
                            (held.TryFind beat.Key |> Option.defaultValue 0) >= limit
                            && (not cure.KeepAwaited || (StoryArc.awaited before upTo beat).IsEmpty))
                        |> List.sortBy (fun beat -> -(held.TryFind beat.Key |> Option.defaultValue 0), beat.Turn)
                        |> List.tryHead
                    | _ -> None

                let added = Option.orElse forced press

                let extra =
                    match added with
                    | Some beat ->
                        { Story = story.Name
                          Page = number
                          Forced = forced.IsSome
                          New = not (everTold.Contains beat.Key)
                          Leaves = leaves
                          Talk = talk
                          Input = page.Input }
                        :: extra
                    | None -> extra

                let told = added |> Option.map (fun beat -> told.Add beat.Key) |> Option.defaultValue told

                // Every event passed over on a page at its place has been held once more; leaving begins again.
                let held =
                    if moved then
                        Map.empty
                    else
                        here
                        |> List.filter (fun beat -> not (told.Contains beat.Key))
                        |> List.fold
                            (fun (held: Map<BeatKey, int>) beat ->
                                held.Add(beat.Key, 1 + (held.TryFind beat.Key |> Option.defaultValue 0)))
                            held

                let ended = if told.Contains turnKey then Some number else None
                told, ended, held, extra)
        (Set.empty, None, Map.empty, [])
    |> fun (_, ended, _, extra) -> ended, List.rev extra

let private report (label: string) (cure: Cure) =
    let results = stories |> List.map (fun story -> story, replay cure story)

    let gained =
        [ for story, (ended, _) in results do
              match ended with
              | Some page when story.Unended -> yield $"{story.Name} p{page}"
              | _ -> () ]

    let added (unended: bool) =
        results |> List.filter (fun (story, _) -> story.Unended = unended) |> List.collect (snd >> snd)

    let lost, healthy = added true, added false
    let fresh (found: Added list) = found |> List.filter _.New |> List.length
    let forced = lost @ healthy |> List.filter _.Forced
    let count (test: Added -> bool) = forced |> List.filter test |> List.length
    let names = String.concat ", " gained
    printfn $"  {label}: ends {gained.Length} of 13 ({names})"

    printfn
        $"      13: {lost.Length} told ({fresh lost} never told by the story, {lost.Length - fresh lost} only sooner); 8 healthy: {healthy.Length} told ({fresh healthy} never told, {healthy.Length - fresh healthy} sooner)"

    printfn
        $"      forced by the limit: {forced.Length}; going-away question said they leave: {count _.Leaves}; with a talk: {count _.Talk}"

    forced

printfn "\n== Replay, to the end of act 1"
report "(a) map press" { asked with Press = true } |> ignore

for limit in [ 1; 2 ] do
    let cure = { asked with Limit = Some limit }
    printfn $"\n-- hold at most {limit}"
    let forced = report $"(b{limit}) as asked" cure

    if limit = 1 then
        for added in forced |> List.filter _.Leaves do
            printfn $"        leaves? {added.Story} p{added.Page}: {added.Input}"

    report $"(b{limit}) as asked, a sure 'they leave' still holds" { cure with KeepLeaves = true }
    |> ignore

    report
        $"(b{limit}) strict: a stand-off and an absent person still hold"
        { cure with
            KeepStandOff = true
            KeepAwaited = true }
    |> ignore

    report $"(c{limit}) press and as asked" { cure with Press = true } |> ignore

    report
        $"(c{limit}) press and as asked, a sure 'they leave' still holds"
        { cure with
            Press = true
            KeepLeaves = true }
    |> ignore

    report
        $"(c{limit}) press and strict"
        { cure with
            Press = true
            KeepStandOff = true
            KeepAwaited = true }
    |> ignore

printfn "\n-- the built form: strict, and a sure no still holds"

report
    "(c1) press and strict, sure 'they leave' and sure 'not there' hold"
    { asked with
        Press = true
        Limit = Some 1
        KeepStandOff = true
        KeepAwaited = true
        KeepLeaves = true
        KeepNotThere = true }
|> ignore

printfn "\n-- not asked: no page is held"
report "(b0)" { asked with Limit = Some 0 } |> ignore

report
    "(c0)"
    { asked with
        Press = true
        Limit = Some 0 }
|> ignore
