/// The story arc's steps (#211, ArcStep and the arc's part of PlotStep.plotStep) with a fake model: the draft and its
/// retry, the opening's people, binds, judged places, the beat question and the act's end, and what the players'
/// prompts never hold.
module RPGGen.Engine.Tests.ArcStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let castDraft name kind role : ArcDraft.Cast =
    { Name = name
      Pronouns = None
      Kind = kind
      Role = role
      Wants = ""
      Safety = ArcDraft.Dangerous
      Hub = ArcDraft.NotHub }

let private act question owner what needs : ArcDraft.Act =
    { Question = question
      Front =
        { Name = $"front of {question}"
          Owner = owner
          Wants = "wants-of-the-front"
          Steps = [ "front-step-one"; "front-step-two"; "front-outcome" ]
          Pace = ClockPace.Steady }
      TurningPoint =
        { What = what
          Lead = $"lead-to {what}"
          Needs = needs } }

let spine: ArcDraft.Spine =
    { Throughline = "throughline-secret-words"
      Ending = "ending-question-words?"
      Cast =
        [ castDraft "Idle Extra" ArcDraft.Person "role-of-an-extra-nothing-uses"
          castDraft "Oriel Vane" ArcDraft.Person "role-of-oriel"
          castDraft "Salt Ledger" ArcDraft.Thing "role-of-the-ledger"
          castDraft "Netta Crane" ArcDraft.Person "role-of-netta" ]
      Opening =
        { Situation = "situation-at-the-opening"
          Present = [ "Netta Crane" ] }
      Acts =
        [ act "act-one-question?" "Oriel Vane" "turn-one-event" [ "Oriel Vane" ]
          act "act-two-question?" "nobody" "turn-two-event" [ "Salt Ledger" ]
          act "act-three-question?" "nobody" "turn-three-event" [ "Netta Crane" ] ] }

let private node what needs : ArcDraft.NodeBeat =
    { What = what
      Lead = $"lead-to {what}"
      Needs = needs }

let private detail: ArcDraft.Detail =
    { Cast = []
      Beats =
        [ node "node-one-event" []
          node "node-two-event" [ "Salt Ledger" ]
          node "node-three-event" [ "Oriel Vane" ] ] }

let private routes (beats: string list) : ArcDraft.Routes =
    { Beats =
        beats
        |> List.map (fun beat ->
            { Beat = beat
              Routes =
                [ { Text = $"route-anywhere-{beat}"
                    Via = "anywhere" }
                  { Text = $"route-netta-{beat}"
                    Via = "Netta Crane" }
                  { Text = $"route-ledger-{beat}"
                    Via = "Salt Ledger" } ] }) }

type Fake =
    { Asked: ConcurrentQueue<string * string>
      Writer: ArcStep.ArcWriter }

/// A fake arc writer: spines from `spines` in turn (the last repeats), the detail and routes above.
let fakeWriter (spines: ArcDraft.Spine list) =
    let asked = ConcurrentQueue<string * string>()
    let count = ref 0

    { Asked = asked
      Writer =
        { Places =
            fun prompt _ ->
                asked.Enqueue("places", prompt)

                Task.FromResult(
                    Ok(
                        { Places =
                            [ { Name = "Oakhaven"
                                Description = "a stock town"
                                Visual = "oaks" }
                              { Name = "Glasswater"
                                Description = "a town of glassblowers"
                                Visual = "smoking chimneys" } ] }
                        : ArcDraft.NewPlaces
                    )
                )
          Spine =
            fun prompt _ ->
                asked.Enqueue("spine", prompt)
                let index = min count.Value (spines.Length - 1)
                count.Value <- count.Value + 1
                Task.FromResult(Ok spines[index])
          Detail =
            fun _ prompt _ ->
                asked.Enqueue("detail", prompt)
                Task.FromResult(Ok detail)
          Act =
            fun count places prompt _ ->
                asked.Enqueue("detail", prompt)

                // One more than the detail has: the turning point.
                let beats = detail.Beats @ detail.Beats |> List.truncate count

                Task.FromResult(
                    Ok(
                        { Cast = detail.Cast
                          Beats =
                            beats
                            |> List.mapi (fun index beat ->
                                { Place = places[index % places.Length]
                                  What = beat.What
                                  Lead = beat.Lead
                                  Needs = beat.Needs }) }
                        : ArcDraft.PlacedDetail
                    )
                )
          Routes =
            fun beats sites prompt _ ->
                asked.Enqueue("routes", prompt)
                let drafted = routes beats

                // A site that is not offered cannot be answered.
                let via (route: ArcDraft.Route) =
                    if List.contains route.Via sites then route else { route with Via = "anywhere" }

                Task.FromResult(
                    Ok(
                        { Beats =
                            drafted.Beats
                            |> List.map (fun beat ->
                                { beat with
                                    Routes = beat.Routes |> List.map via }) }
                        : ArcDraft.Routes
                    )
                )
          Revise =
            fun _ prompt _ ->
                asked.Enqueue("revise", prompt)

                Task.FromResult(
                    Ok(
                        { Rewords = []
                          Routes = []
                          Recasts = []
                          Replacements = []
                          Owners = []
                          Moves = []
                          Turns = []
                          Beats = []
                          Throughline = [] }
                        : ArcDraft.Revision
                    )
                )
          Odds =
            fun agent _ question _ ->
                asked.Enqueue(agent, question [ "YES"; "NO" ])
                let yes = Some(Map [ "YES", 1.0; "NO", 0.0 ])
                Task.FromResult [ yes; yes ]
          Reword = fun _ _ -> Task.FromResult(Error "no model")
          Nights = fun _ _ _ _ -> Task.FromResult(Ok { Nights = [] })
          Where =
            fun question answers _ ->
                asked.Enqueue("wherecheck", question)
                Task.FromResult(Ok Map.empty)
          Which = fun _ _ _ -> Task.FromResult []
          Noted = ignore
          Published = []
          KnownLands = [] } }

let private run (work: Task<'result>) = work.GetAwaiter().GetResult()

/// A draft's events without the place that each event with none of its own is given (#469): where the story starts.
let placeless (events: Event list) =
    let start =
        events
        |> List.pick (fun event ->
            match event with
            | ArcDrafted arc -> Some arc.Opening.Place
            | _ -> None)

    events
    |> List.map (fun event ->
        match event with
        | ActDetailed(number, beats, cast) ->
            let without =
                beats
                |> List.map (fun beat ->
                    { beat with
                        Needs = beat.Needs |> List.filter ((<>) start) })

            ActDetailed(number, without, cast)
        | other -> other)

let private drafted () =
    let fake = fakeWriter [ spine ]

    let events, problem =
        Expect.wantOk (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)) "drafted"

    Expect.isNone problem "whole"

    let events = placeless events
    let arcWorld = Evolve.fold world events
    let people = ArcStep.openingPeople arcWorld
    events @ people

let openingPage () =
    { blank 0 with
        Events = setupEvents @ drafted () }

let plotter (answer: string -> bool) (fake: Fake) : PlotStep.Plotter =
    { Odds =
        fun agent _ question _ ->
            fake.Asked.Enqueue(agent, question [ "YES"; "NO" ])
            let odds = if answer agent then Map [ "YES", 1.0; "NO", 0.0 ] else Map [ "YES", 0.0; "NO", 1.0 ]
            Task.FromResult [ Some odds; Some odds ]
      Plan =
        fun _ _ _ ->
            Task.FromResult(
                Ok(
                    { Secrets = []
                      Aims = []
                      Scene = { Question = "scene?"; Endings = [] } }
                    : Plot.Plan
                )
            )
      Scene = fun _ _ -> Task.FromResult(Ok({ Scene = { Question = "scene?"; Endings = [] } }: Plot.NextScene))
      Arc = Some fake.Writer
      Looks = None
      Shops = None
      Ways = None
      Place = None
      Beside = None
      Menaces = None }

let private step (calls: PlotStep.Plotter) (pages: Page list) =
    run (PlotStep.plotStep calls pages CancellationToken.None)

/// The pages with the step's results on the last one, as the store merges them.
let private recorded (result: PlotStep.PlotStep) (pages: Page list) =
    match List.rev pages with
    | last :: earlier ->
        List.rev (
            { last with
                Plotted = result.Notebook |> Option.orElse last.Plotted
                Arced = (if result.Arc.IsEmpty then None else Some result.Arc) }
            :: earlier
        )
    | [] -> pages

let private sideBeat key reached : Beat =
    { Key = BeatKey key
      Act = 0
      What = "w"
      Lead = "l"
      Turn = false
      Needs = [ CastKey "s1k1" ]
      Routes =
        [ { Text = "t"
            Via = Some(CastKey "s1k1") }
          { Text = "u"; Via = None } ]
      Opened = None
      Pushed = None
      Reached = reached
      Lost = None
      Waits = None }

/// The calls made, without the notes of the checks and the place question (#469), which has its own tests.
let private agents (fake: Fake) =
    fake.Asked
    |> Seq.map fst
    |> Seq.filter (fun agent -> agent <> "arccheck" && agent <> "wherecheck")
    |> Seq.toList

/// The opening's world with the party at a place that the first smaller beat waits at.
let private waitingHere () =
    let world = Evolve.ofPages [ openingPage () ]
    let arc = world.Arc.Value
    let beat = arc.Beats |> List.find (fun beat -> not beat.Turn)
    let place = arc.Cast |> List.find (fun entry -> entry.Kind = CastPlace)
    let bound = Evolve.fold world [ CastBound(place.Key, EntityRef.Location world.PartyLocation, 0) ]

    { bound with
        Arc =
            Some
                { bound.Arc.Value with
                    Beats =
                        bound.Arc.Value.Beats
                        |> List.map (fun other ->
                            if other.Key = beat.Key then { other with Needs = [ place.Key ] } else other) } },
    beat

/// `arrival` after page 3 with these answers to "there?" and "told?".
let private arrived (there: bool) (told: bool) =
    let world, beat = waitingHere ()

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> failwith "both questions are asked for sure"
          Sure = fun _ rule _ -> Task.FromResult(if rule = ArrivalPrompts.shownRule then told else there)
          Writer = (fakeWriter [ spine ]).Writer }

    beat.Key, run (ArcStep.arrival calls world [ blank 3 ])

/// `arrival` with a danger in the notebook that is over (#288).
let private arrivedAfterDanger () =
    let world, beat = waitingHere ()

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> failwith "both questions are asked for sure"
          Sure = fun _ rule _ -> Task.FromResult(rule <> ArrivalPrompts.shownRule)
          Writer = (fakeWriter [ spine ]).Writer }

    let after =
        { world with
            Notebook.Danger =
                Some
                    { Foe = world.Party.Head
                      Stage = DangerStage.Over 1 } }

    beat.Key, run (ArcStep.arrival calls after [ blank 3 ])

/// The opening with its first smaller beat waiting where the party is, and its second at a far tower.
let placedPages () =
    let world, beat = waitingHere ()
    let arc = world.Arc.Value
    let here = arc.Cast |> List.find (fun entry -> entry.Kind = CastPlace)

    let far =
        { here with
            Key = CastKey "far"
            Name = "Far Tower"
            Bound = None }

    let other =
        arc.Beats
        |> List.find (fun other -> other.Act = beat.Act && not other.Turn && other.Key <> beat.Key)

    let needing (found: Beat) =
        if found.Key = beat.Key then { found with Needs = [ here.Key ] }
        elif found.Key = other.Key then { found with Needs = [ far.Key ] }
        else found

    let opening = openingPage ()

    let events =
        opening.Events
        |> List.map (fun event ->
            match event with
            | ActDetailed(act, beats, cast) -> ActDetailed(act, List.map needing beats, cast @ [ far ])
            | _ -> event)

    let bound = CastBound(here.Key, EntityRef.Location world.PartyLocation, 0)

    { opening with
        Events = events @ [ bound ] },
    beat,
    other

/// `ArcStep.before` after a page that made an alcove out of the place where the event waits, and took the party in (#560).
/// With the questions asked of that place, and the beat. `isPart`: the answer; `name`: the new place's.
let private wentInto (isPart: bool) (name: string) =
    let opening, beat, _ = placedPages ()
    let world = Evolve.ofPages [ opening ]
    let start = world.Locations[world.PartyLocation]

    let alcove =
        { start with
            Id = LocationId "alcove"
            Name = name
            Exits =
                [ { To = start.Id
                    Label = "back"
                    Tags = Set.empty } ] }

    let page =
        { blank 1 with
            Events = [ LocationCreated alcove; PartyMoved(alcove.Id, world.Party) ] }

    let asked = ConcurrentQueue<string>()

    let calls: ArcStep.Calls =
        { Ask = fun _ _ _ -> Task.FromResult false
          Sure =
            fun agent rule question ->
                asked.Enqueue(agent + ": " + question [ "YES"; "NO" ])

                Task.FromResult(if agent = "withincheck" then isPart else rule <> ArrivalPrompts.shownRule)
          Writer = (fakeWriter [ spine ]).Writer }

    let events, _ = run (ArcStep.before calls [ opening; page ] CancellationToken.None)
    let within = asked |> Seq.filter _.StartsWith("withincheck") |> Seq.toList
    start, beat, [ opening; { page with Arced = Some events } ], events, within

[<Tests>]
let withinTests =
    testList
        "an event that waits outside a part of its place (#560)"
        [ test "a part: the event is due there, and the page's note names the place where the party is" {
              let start, beat, pages, events, asked = wentInto true "The Dry Alcove"
              Expect.equal asked.Length 1 "asked once"
              Expect.contains events (PartJudged(LocationId "alcove", start.Id, true)) "kept"
              Expect.contains events (BeatDue(beat.Key, 1)) "due"

              let world = Evolve.ofPages pages
              Expect.equal world.PartyLocation (LocationId "alcove") "nobody is moved"
              Expect.isNone (StoryArc.mayHoldParty world pages) "not asked again"

              let outcome: Mechanics.Outcome =
                  { World = world
                    Events = []
                    Rolls = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              let nothing: Arrival.Moment =
                  { Answered = false
                    Joining = false
                    InTheWay = false
                    SpokenTo = []
                    Offered = []
                    Asked = false }

              let stays _ =
                  let odds = Some(Map [ "YES", 0.0; "NO", 1.0 ])
                  Task.FromResult [ odds; odds ]

              match run (Resolve.arriving stays world outcome pages "We look around." [] nothing) with
              | Some(given, note, _) ->
                  Expect.equal given.Key beat.Key "the beat"
                  Expect.stringContains note $"The Dry Alcove, a part of {start.Name}" "in front of them where they are"
              | None -> failtest "expected the event"
          }

          test "another place: the event waits, as before, and nothing is asked again" {
              let start, _, pages, events, asked = wentInto false "The Old Mill"
              Expect.equal asked.Length 1 "asked"
              Expect.contains events (PartJudged(LocationId "alcove", start.Id, false)) "kept"
              Expect.isFalse (events |> List.exists _.IsBeatDue) "not due"
              Expect.isNone (StoryArc.mayHoldParty (Evolve.ofPages pages) pages) "not asked again"
          }

          test
              "a person the event needs who stands at the whole place comes in with it; one who cannot walk holds it, and the way is told" {
              let start, beat, pages, _, _ = wentInto true "The Dry Alcove"
              let world = Evolve.ofPages pages
              let arc = world.Arc.Value
              let person = arc.Cast |> List.find (fun entry -> entry.Kind = CastPerson && entry.Bound.IsSome)

              let id =
                  match person.Bound with
                  | Some(EntityRef.Character id, _) -> id
                  | _ -> failwith "bound"

              let needing =
                  { world with
                      Arc =
                          Some
                              { arc with
                                  Beats =
                                      arc.Beats
                                      |> List.map (fun other ->
                                          if other.Key = beat.Key then
                                              { other with
                                                  Needs = person.Key :: other.Needs }
                                          else
                                              other) } }

              let standing place = Evolve.fold needing [ CharacterMoved(id, place) ]
              let comes world = StoryArc.atParty world |> List.exists (fun other -> other.Key = beat.Key)
              let near = standing start.Id
              Expect.isTrue (comes near) "one door away"

              Expect.equal
                  (StoryArc.comesIn near near.Arc.Value (StoryArc.atParty near).Head |> List.map _.Id)
                  [ id ]
                  "they come in with it"

              Expect.isEmpty
                  (StoryArc.awaited
                      near
                      [ { pages.Head with
                            Narration = near.Characters[id].Name } ]
                      (StoryArc.atParty near).Head)
                  "so nobody is waited for, though a page has named them"

              let told = Evolve.fold near (StoryArc.givenTo near near near.Arc.Value 2 (StoryArc.atParty near).Head)
              Expect.equal told.Characters[id].Location near.PartyLocation "the log has them with the party then"

              // The page may do more to them after they come: the log still has them there, and seen.
              let struck = Evolve.fold near [ TagSet(EntityRef.Character id, "hidden"); LifeChanged(id, Dead) ]

              let after =
                  Evolve.fold struck (StoryArc.givenTo near struck near.Arc.Value 2 (StoryArc.atParty near).Head)

              Expect.equal after.Characters[id].Location near.PartyLocation "moved though the page killed them"
              Expect.isFalse (after.Characters[id].Tags.Contains "hidden") "and seen"

              for events, why in
                  [ [ TagSet(EntityRef.Character id, "tied-up") ], "a captive by the Resolver's own tag"
                    [ AttitudeChanged(id, Hostile) ], "a foe" ] do
                  Expect.isFalse (comes (Evolve.fold near events)) why

              let held = Evolve.fold near [ ConditionAdded(id, Restrained, None) ]
              Expect.isFalse (comes held) "held fast at the whole place"
              Expect.isTrue (comes (standing world.PartyLocation)) "they are with the party"

              Expect.equal
                  (StoryArc.wayToTell (fun _ -> true) held |> Option.map (fun (found, _) -> found.Key))
                  (Some beat.Key)
                  "the way to them"
          } ]

[<Tests>]
let arrivalTests =
    testList
        "an event told at its place"
        [ test "the page has them there and does not tell it: the next page may be given it" {
              let key, events = arrived true false
              Expect.equal events [ BeatDue(key, 3) ] "due"
          }

          test "the page tells it already: it has happened" {
              let key, events = arrived true true
              Expect.contains events (BeatReached(key, 3)) "reached"
          }

          test "the page does not have them there: nothing" {
              let _, events = arrived false false
              Expect.isEmpty events "waits"
          }

          test "after a page that was given an event, none is due, though the party stands where another waits" {
              let world, _ = waitingHere ()

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> failwith "nothing is asked"
                    Sure = fun _ _ _ -> failwith "nothing is asked"
                    Writer = (fakeWriter [ spine ]).Writer }

              let given =
                  { blank 3 with
                      Events = [ BeatGiven(BeatKey "a9", 3) ] }

              Expect.isEmpty (run (ArcStep.arrival calls world [ given ])) "one event, and no other on its heels"
          }

          test "whether it happened is read over the pages since the party came, not the last alone" {
              let world, _ = waitingHere ()
              let asked = ConcurrentQueue<string>()

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> failwith "both questions are asked for sure"
                    Sure =
                      fun _ rule question ->
                          if rule = ArrivalPrompts.shownRule then
                              asked.Enqueue(question [ "YES"; "NO" ])

                          Task.FromResult true
                    Writer = (fakeWriter [ spine ]).Writer }

              let pages =
                  [ { blank 0 with
                        Narration = "what-the-opening-told" }
                    { blank 1 with
                        Narration = "what-came-next" } ]

              run (ArcStep.arrival calls world pages) |> ignore
              let question = Expect.wantSome (asked |> Seq.tryHead) "asked"
              Expect.stringContains question "what-the-opening-told" "the opening"
              Expect.stringContains question "what-came-next" "and the last"
          }

          test "the step after a page passes on what the arrival found" {
              let opening, beat, _ = placedPages ()

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> Task.FromResult false
                    Sure = fun _ rule _ -> Task.FromResult(rule <> ArrivalPrompts.shownRule)
                    Writer = (fakeWriter [ spine ]).Writer }

              let events, _ = run (ArcStep.before calls [ opening; blank 1 ] CancellationToken.None)
              Expect.contains events (BeatDue(beat.Key, 1)) "due"
          }

          test "a given event is taken up only when the beat has some of its words" {
              let opening, beat, _ = placedPages ()
              let arc = (Evolve.ofPages [ opening ]).Arc.Value

              Expect.isFalse (StoryArc.takenUp arc beat opening.Narration "They wait.") "left out"
              Expect.isTrue (StoryArc.takenUp arc beat opening.Narration beat.What) "taken up"
          }

          test "an event that awaits somebody does not hold back another at the same place" {
              let world, first = waitingHere ()
              let arc = world.Arc.Value
              let place = (arc.Beats |> List.find (fun beat -> beat.Key = first.Key)).Needs

              let second =
                  arc.Beats |> List.find (fun beat -> beat.Act = first.Act && not beat.Turn && beat.Key <> first.Key)

              let tam = arc.Cast |> List.find (fun entry -> entry.Kind = CastPerson && entry.Bound.IsSome)

              let away =
                  match tam.Bound with
                  | Some(EntityRef.Character id, _) -> Evolve.fold world [ CharacterMoved(id, LocationId "far-off") ]
                  | _ -> failwith "bound"

              let shaped =
                  { away with
                      Arc =
                          Some
                              { away.Arc.Value with
                                  Beats =
                                      away.Arc.Value.Beats
                                      |> List.map (fun beat ->
                                          if beat.Key = first.Key then
                                              { beat with
                                                  Needs = tam.Key :: place
                                                  Turn = false }
                                          elif beat.Key = second.Key then
                                              { beat with Needs = place }
                                          else
                                              beat) } }

              // A page has named them, so it is known that they are elsewhere.
              let pages =
                  [ { blank 3 with
                        Narration = $"{tam.Name} has gone." } ]

              Expect.isNonEmpty (StoryArc.awaited shaped pages (StoryArc.atParty shaped).Head) "the first waits"

              let calls: ArcStep.Calls =
                  { Ask = fun _ _ _ -> failwith "both questions are asked for sure"
                    Sure = fun _ rule _ -> Task.FromResult(rule <> ArrivalPrompts.shownRule)
                    Writer = (fakeWriter [ spine ]).Writer }

              Expect.equal (run (ArcStep.arrival calls shaped pages)) [ BeatDue(second.Key, 3) ] "the second is given"
          }

          test "a given page: it has happened, and the party has the way to the next one" {
              let opening, beat, other = placedPages ()
              let arc = (Evolve.ofPages [ opening ]).Arc.Value

              let given =
                  { blank 1 with
                      Events = StoryArc.givenTo world world arc 1 beat }

              let world = Evolve.ofPages [ opening; given ]
              Expect.isEmpty (StoryArc.atParty world) "nothing more waits here"
              let _, notebook = ArcStep.after [ opening; given ] world.Notebook

              Expect.equal
                  (notebook.Secrets |> List.filter (fun secret -> secret.EarnedOn = Some 1) |> List.map _.Truth)
                  [ other.Lead ]
                  "the next beat's lead"

              Expect.stringContains (StoryArc.withPlace world other.Lead) "Far Tower" "names its place"
          }

          test "a due page that the words leave room on gets the note; leaving words do not" {
              let world, beat = waitingHere ()
              let due = Evolve.fold world [ BeatDue(beat.Key, 0) ]

              let outcome: Mechanics.Outcome =
                  { World = due
                    Events = []
                    Rolls = []
                    Attacked = Set.empty
                    Rested = false
                    Played = [] }

              let nothing: Arrival.Moment =
                  { Answered = false
                    Joining = false
                    InTheWay = false
                    SpokenTo = []
                    Offered = []
                    Asked = false }

              let ask (share: float) _ =
                  let odds = Some(Map [ "YES", share; "NO", 1.0 - share ])
                  Task.FromResult [ odds; odds ]

              let arriving share =
                  run (Resolve.arriving (ask share) due outcome [ openingPage () ] "We look around." [] nothing)

              match arriving 0.0 with
              | Some(given, note, path) ->
                  Expect.equal given.Key beat.Key "the beat"
                  Expect.stringContains note beat.What "in the note"
                  Expect.equal path "eventdue" "found due, nothing holding it"
              | None -> failtest "expected the note"

              Expect.isNone (arriving 0.5) "doubt waits"
          }

          test "a danger that is over holds no event (#288)" {
              let key, events = arrivedAfterDanger ()
              Expect.equal events [ BeatDue(key, 3) ] "due"
          }

          test "a press brings the event of the place come to, unless somebody is in the way (#288)" {
              let world, beat = waitingHere ()
              let here = world.PartyLocation
              let elsewhere = world.Locations.Keys |> Seq.find ((<>) here)
              let away = Evolve.fold world [ PartyMoved(elsewhere, world.Party) ]

              match Resolve.coming away [ openingPage () ] (PartyMove.Goes here) false with
              | Some(given, note, path) ->
                  Expect.equal given.Key beat.Key "the beat"
                  Expect.stringContains note beat.What "in the note"
                  Expect.equal path "eventpress" "the press gave it"
              | None -> failtest "expected the event"

              Expect.isNone (Resolve.coming away [ openingPage () ] (PartyMove.Goes here) true) "somebody in the way"

              Expect.isNone
                  (Resolve.coming away [ openingPage () ] (PartyMove.Kept(here, "Mira cannot walk")) false)
                  "not going"
          }

          test "a beat that waits at a place has no next-turn line: a page there is given it, once" {
              let world, beat = waitingHere ()
              let aimed = Evolve.fold world [ BeatOpened(beat.Key, 1) ]

              Expect.isTrue
                  (StoryArc.waitsAtPlace aimed (StoryArc.tryBeat beat.Key aimed.Arc.Value).Value)
                  "at its place"

              Expect.equal
                  (ArcPrompts.noteLines aimed 2 |> List.filter (fun line -> line.Contains beat.What))
                  []
                  "not offered as the next turn"
          } ]

let private wayTests =
    testList
        "the way to an event"
        [ test "an event with no place is asked for one, and the place is made" {
              let fake = fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Detail =
                          fun _ _ _ ->
                              Task.FromResult(
                                  Ok
                                      { detail with
                                          Cast = [ castDraft "Drowned Mill" ArcDraft.Place "where it waits" ] }
                              )
                      // The mill, whichever word it stands at.
                      Where =
                          fun question _ _ ->
                              let line = question.Split '\n' |> Array.find (fun line -> line.EndsWith ": Drowned Mill")

                              Task.FromResult(Ok(Map [ line.Split(':').[0], 1.0 ])) }

              let events, _ =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              let after = Evolve.fold world events
              let arc = after.Arc.Value
              let mill = arc.Cast |> List.find (fun entry -> entry.Name = "Drowned Mill")
              let beats = StoryArc.beatsOf 1 arc

              Expect.isTrue
                  (beats |> List.forall (fun beat -> List.contains mill.Key beat.Needs))
                  "every event of act 1 has the place"

              Expect.equal (fake.Asked |> Seq.filter (fst >> (=) "routes") |> Seq.length) 1 "the routes once"

              let made = ArcStep.siteRoutes after 1
              let sited = Evolve.fold after made

              Expect.isSome
                  (StoryArc.tryCast mill.Key sited.Arc.Value |> Option.bind _.Bound)
                  "the place is made and bound"
          }

          test "an event whose words name a place of the world is not asked for one (#551)" {
              let fake = fakeWriter [ spine ]
              let place = world.Locations[world.PartyLocation].Name

              let writer =
                  { fake.Writer with
                      Detail =
                          fun _ _ _ ->
                              Task.FromResult(
                                  Ok
                                      { detail with
                                          Beats =
                                              detail.Beats
                                              |> List.map (fun draft ->
                                                  { draft with
                                                      What = $"A stranger waits at {place}." }) }
                              )
                      Where =
                          fun question _ _ ->
                              Expect.isFalse (question.Contains "A stranger waits") "not asked"
                              Task.FromResult(Error "no odds") }

              let events, _ =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              let arc = (Evolve.fold world events).Arc.Value

              for beat in StoryArc.beatsOf 1 arc |> List.filter (fun beat -> not beat.Turn) do
                  Expect.equal (StoryArc.placeOf arc beat) (Some world.PartyLocation) "it waits there"
          } ]

[<Tests>]
let tests =
    testList
        "arc step"
        [ wayTests
          test "the draft: the spine, act 1's beats and their routes, as ArcDrafted and ActDetailed" {
              let fake = fakeWriter [ spine ]

              let events, problem =
                  Expect.wantOk
                      (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None))
                      "ok"

              Expect.isNone problem "no problem"
              Expect.equal (agents fake) [ "spine"; "detail"; "routes" ] "three calls"
              let arc = (Evolve.fold world events).Arc.Value

              Expect.equal
                  (StoryArc.beatsOf 1 arc |> List.map (_.Key >> StoryArc.beatKey))
                  [ "a2"; "a3"; "a4"; "a1" ]
                  "act 1"

              Expect.isTrue (StoryArc.beatsOf 1 arc |> List.forall (fun beat -> beat.Routes.Length = 3)) "routed"
              Expect.isEmpty (StoryArc.problems arc) "clean"

              Expect.isFalse
                  (arc.Cast |> List.exists (fun entry -> entry.Name = "Idle Extra"))
                  "the unused extra is dropped"

              let spinePrompt = fake.Asked |> Seq.head |> snd
              Expect.stringContains spinePrompt "the story starts at Cliff Foot" "the start is given"
          }

          test "a brief's people and places stay in the cast when nothing uses them (#222)" {
              let asked: World =
                  { world with
                      Brief =
                          Some
                              { Premise = "The tides no longer go out."
                                MainQuest = "Find the Tide Witch."
                                People =
                                  [ { Name = "Quill"
                                      Pronouns = None
                                      Nature = "a harbourmaster" } ]
                                Places =
                                  [ { Name = "Hollow Reef"
                                      About = "a ring of black rock"
                                      Safe = false } ]
                                Scale = StoryScale.Full } }

              let events, problem =
                  Expect.wantOk
                      (run (
                          ArcStep.draft
                              (fakeWriter [ spine ]).Writer
                              asked
                              []
                              asked.PartyLocation
                              0
                              CancellationToken.None
                      ))
                      "drafted"

              Expect.isNone problem "whole"
              let names = (Evolve.fold asked events).Arc.Value.Cast |> List.map _.Name
              Expect.containsAll names [ "Quill"; "Hollow Reef" ] "asked for"
              Expect.isFalse (List.contains "Idle Extra" names) "the writer's own extra is still dropped"
          }

          test "a part that fails a check is redrafted once with the question named; a second failure is kept and noted" {
              let fake = fakeWriter [ spine ]
              let noted = ConcurrentQueue<string>()

              // The opening's situation fails the under-way check every time; every other check passes.
              let writer =
                  { fake.Writer with
                      Odds =
                          fun _ _ question _ ->
                              let text = question [ "YES"; "NO" ]
                              let yes = text.StartsWith "Opening situation" |> not

                              let odds =
                                  Some(Map [ "YES", (if yes then 1.0 else 0.0); "NO", (if yes then 0.0 else 1.0) ])

                              Task.FromResult [ odds; odds ]
                      Noted = noted.Enqueue }

              let result = run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None)
              Expect.isOk result "kept"
              Expect.equal (agents fake) [ "spine"; "spine"; "detail"; "routes" ] "one redraft, no loop"
              let again = fake.Asked |> Seq.filter (fst >> (=) "spine") |> Seq.item 1 |> snd
              Expect.stringContains again "FAILED A CHECK" "told"
              Expect.stringContains again ArcPrompts.underWayFailed "the question named"
              Expect.equal (List.ofSeq noted) [ "underWay fired"; "underWay kept" ] "noted"
          }

          test
              "a plan for a known land is written without its name, and drawn again once when it has a published person (#516)" {
              let known residents =
                  Evolve.fold
                      world
                      [ RegionOpened
                            { Name = world.Bible.Title
                              Places = Set.singleton world.PartyLocation
                              World = Some "Tamsin's world"
                              Weather = None }
                        ResidentsKnown residents ]

              let draws published world =
                  let fake = fakeWriter [ spine ]

                  let writer =
                      { fake.Writer with
                          Published = published }

                  let drafted = run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None)
                  Expect.isOk drafted "kept, though the second has the name too"
                  fake.Asked |> Seq.filter (fst >> (=) "spine") |> Seq.map snd |> Seq.toList

              let title = $"WORLD: {world.Bible.Title}."

              match draws [ "Oriel Vane" ] (known []) with
              | [ first; second ] ->
                  Expect.isFalse (first.Contains world.Bible.Title) "not the land's name"
                  Expect.stringContains first "WORLD: an old land." "but that it is one"
                  Expect.equal second first "and not told why it is asked again"
              | other -> failtestf "%d draws" other.Length

              Expect.equal (draws [ "Oriel" ] (known [])).Length 2 "by a first name too"
              Expect.equal (draws [ "Rowan Pell" ] (known [])).Length 1 "nobody of the list"

              let resident: Resident =
                  { Name = "Oriel Vane"
                    People = None
                    Pronouns = None
                    Trade = "miller"
                    At = None
                    Land = world.Bible.Title }

              Expect.equal (draws [ "Oriel Vane" ] (known [ resident ])).Length 1 "somebody who lives there"

              match draws [ "Oriel Vane" ] world with
              | [ only ] -> Expect.stringContains only title "a land of ours as before"
              | other -> failtestf "%d draws" other.Length
          }

          test "the reviser's schema keeps every field outside an act break, so a reply to it reads (smoke run fault)" {
              let ids: Schema.ReviseIds =
                  { Beats = [ "a2" ]
                    Open = [ "a2" ]
                    Nodes = [ "a2" ]
                    Cast = [ "k1" ]
                    Unbound = []
                    World = []
                    Acts = [ 1; 2; 3 ]
                    ActBreak = false }

              let text = Schema.arcRevision ids
              let root = nonNull (System.Text.Json.Nodes.JsonNode.Parse text)
              let properties = (nonNull root["properties"]).AsObject()

              let maxItems (field: string) =
                  let list = nonNull properties[field]
                  (nonNull list["maxItems"]).GetValue<int>()

              for field in
                  [ "Rewords"
                    "Routes"
                    "Recasts"
                    "Replacements"
                    "Owners"
                    "Moves"
                    "Turns"
                    "Beats"
                    "Throughline" ] do
                  Expect.isTrue (properties.ContainsKey field) $"{field} is in the schema"

              Expect.equal (maxItems "Beats") 0 "no new beats mid-act"
              Expect.equal (maxItems "Replacements") 0 "nothing unbound to replace"

              let reply =
                  """{"Rewords":[{"Beat":"a2","What":"x"}],"Routes":[],"Recasts":[],"Replacements":[],"Owners":[],"Moves":[],"Turns":[],"Beats":[],"Throughline":[]}"""

              Expect.isOk (Json.deserialize<ArcDraft.Revision> reply) "reads"
          }

          test "a refused spine is asked again with code's problems; twice refused is an error" {
              let bad =
                  { spine with
                      Acts = List.truncate 2 spine.Acts }

              let fake = fakeWriter [ bad; spine ]
              let result = run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)
              Expect.isOk result "the retry passes"
              let again = fake.Asked |> Seq.item 1 |> snd
              Expect.stringContains again "YOUR LAST DRAFT HAD THESE PROBLEMS" "told why"
              Expect.stringContains again "2 acts" "the problem"
              let failing = fakeWriter [ bad ]
              let failed = run (ArcStep.draft failing.Writer world [] world.PartyLocation 0 CancellationToken.None)
              Expect.isError failed "no arc"
              Expect.equal (agents failing) [ "spine"; "spine" ] "two tries"
          }

          test "the opening's people are made where the story starts and bound; the brief is the situation" {
              let opened = Evolve.fold Evolve.empty (openingPage ()).Events
              let netta = opened.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")
              Expect.equal netta.Location opened.PartyLocation "at the start"
              let entry = opened.Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Netta Crane")
              Expect.equal entry.Bound (Some(Character netta.Id, 0)) "bound"

              Expect.equal
                  (ArcPrompts.openingBrief opened)
                  "\nThis is already happening as the book opens: show it under way on this page, the people here in the middle of it, and the party arriving into it: situation-at-the-opening"
                  "brief"
          }

          test "after the opening: the start place is judged, the aim becomes a secret and the front a clock" {
              let fake = fakeWriter [ spine ]
              let result = step (plotter (fun _ -> false) fake) [ openingPage () ]
              Expect.contains (agents fake) "safecheck" "the start place is asked"
              Expect.contains result.Arc (PlaceJudged(world.PartyLocation, false)) "not safe"
              let notebook = Expect.wantSome result.Notebook "recorded"
              Expect.equal (notebook.Secrets |> List.map _.Truth) [ "lead-to node-one-event" ] "the aim's lead"
              Expect.equal (notebook.Clocks |> List.map _.Name) [ "front of act-one-question?" ] "the front"
          }

          test
              "the aim's clue routes are sited at once: an unsited entry is made where the party is and bound (Ryan: Site clues at once)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let result = step calls [ openingPage () ]
              let after = Evolve.ofPages (recorded result [ openingPage () ])
              let ledger = after.Items.Values |> Seq.tryFind (fun item -> item.Name = "Salt Ledger")
              let made = Expect.wantSome ledger "the ledger is made"
              Expect.equal made.Holder (InLocation after.PartyLocation) "where the party is"
              let entry = after.Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Salt Ledger")
              Expect.equal entry.Bound (Some(Item made.Id, 0)) "bound"
              Expect.isEmpty (StoryArc.unsited after) "nothing left to site"
              let secret = after.Notebook.Secrets |> List.find (fun secret -> secret.Truth = "lead-to node-one-event")
              Expect.equal secret.Clues.Length 3 "all three routes are clues now"
          }

          test "what the arc makes shows the players no role, and stays hidden until a page names it (#238)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let netta = after.Characters.Values |> Seq.find (fun character -> character.Name = "Netta Crane")
              let ledger = after.Items.Values |> Seq.find (fun item -> item.Name = "Salt Ledger")

              for text in [ netta.Description; netta.Visual; ledger.Description ] do
                  Expect.isFalse (text.Contains "role-of") $"no role in '{text}'"

              Expect.equal netta.Concept "role-of-netta" "the role stays on the DM's side"

              // The opening's people are page 0's own events, the sited ledger the plot step's.
              let hidden = PlayersView.unrevealed pages "" after
              Expect.contains hidden (EntityRef.Character netta.Id) "Netta, made on the opening page"
              Expect.contains hidden (EntityRef.Item ledger.Id) "the ledger, a thing"

              let named narration = PlayersView.unrevealed (pages @ [ { blank 1 with Narration = narration } ]) "" after

              Expect.contains
                  (named "Nettacrane and the Salt Ledgers wait.")
                  (EntityRef.Character netta.Id)
                  "whole words"

              let shown = named "Netta Crane holds out the Salt Ledger."
              Expect.isFalse (shown.Contains(EntityRef.Character netta.Id)) "Netta, named on a page"
              Expect.isFalse (shown.Contains(EntityRef.Item ledger.Id)) "the ledger, named on a page"

              let players = PlayersView.world pages after
              Expect.isTrue (players.Items[ledger.Id].Tags.Contains "hidden") "hidden in the players' world"
              Expect.isFalse (after.Items[ledger.Id].Tags.Contains "hidden") "never in the world itself"
          }

          test "the beat question: asked about the next turn line's beat; YES in both orders reaches it" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun agent -> agent = "beatcheck") fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]
              // Open the aim (node-one-event needs nobody, so its line is due at once).
              let opened =
                  { blank 1 with
                      Arced = Some [ BeatOpened(BeatKey "a2", 1) ]
                      Narration = "one" }

              let before = Evolve.ofPages (opening @ [ opened ])
              Expect.equal (StoryArc.nextTurn before |> Option.map _.Key) (Some(BeatKey "a2")) "the next turn"
              let note = NotebookPrompts.notebookNote before (opening @ [ opened ]) false false false

              Expect.stringContains
                  note
                  "THE STORY'S NEXT TURN, if the party's action allows it here: node-one-event"
                  "in the note"

              let page =
                  { blank 2 with
                      Input = "We look."
                      Beat = "It happens."
                      Narration = "two" }

              let result = step calls (opening @ [ opened; page ])
              Expect.contains (agents fake) "beatcheck" "asked"
              Expect.contains result.Arc (BeatReached(BeatKey "a2", 2)) "reached"
          }

          test "by code alone no call is made, and what the page did for the story is kept (story-read.md)" {
              let fake = fakeWriter [ spine ]
              let opening, given, _ = placedPages ()
              let world = Evolve.ofPages [ opening ]
              let arc = world.Arc.Value
              let netta = world.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")
              let entry = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")

              let met =
                  { netta with
                      Id = CharacterId "oriel-vane"
                      Name = entry.Name }

              let page =
                  { blank 1 with
                      Events = CharacterCreated met :: StoryArc.givenTo world world arc 1 given }

              let result = step (PlotStep.byCodeAlone (plotter (fun _ -> true) fake)) [ opening; page ]

              Expect.isEmpty fake.Asked "no call"
              Expect.contains result.Arc (CastBound(entry.Key, Character met.Id, 1)) "who was met"
              let after = Evolve.ofPages (recorded result [ opening; page ])
              let next = (StoryArc.nextFrom after given).Value

              Expect.isTrue
                  (after.Notebook.Secrets
                   |> List.exists (fun secret -> secret.Truth = next.Lead && secret.EarnedOn = Some 1))
                  "and the way to the next event"
          }

          test "code alone takes no silence for a no: the next page asks again (story-read.md)" {
              let fake = fakeWriter [ spine ]
              let opening, _, _ = placedPages ()
              let world = Evolve.ofPages [ opening ]
              let here = world.Locations[world.PartyLocation]

              let town =
                  { here with
                      Id = LocationId "new-town"
                      Name = "New Town" }

              let page =
                  { blank 1 with
                      Events = [ LocationCreated town; PartyMoved(town.Id, world.Party) ] }

              let danger =
                  Some
                      { Foe = CharacterId "somebody"
                        Stage = DangerStage.Warned 1 }

              let calls = plotter (fun _ -> true) fake

              let result =
                  PlotStep.stepAlone calls [ opening; page ] System.Threading.CancellationToken.None |> _.Result

              Expect.isFalse
                  (result.Arc
                   |> List.exists (function
                       | HubJudged(_, false)
                       | PlaceJudged(_, false)
                       | NightsWritten(_, [])
                       | ArcRevised _ -> true
                       | _ -> false))
                  "nothing is written down for good"

              let pages = recorded result [ opening; page ] @ [ blank 2 ]
              Expect.contains (step calls pages).Arc (HubJudged(town.Id, true)) "the next page's step asks"

              let gaveWay: PlotStep.PlotStep =
                  { result with
                      Notebook =
                          Some
                              { DmNotebook.Empty with
                                  Danger =
                                      Some
                                          { Foe = CharacterId "somebody"
                                            Stage = DangerStage.GivingWay 2 } } }

              Expect.equal
                  ((PlotStep.withoutGuesses danger gaveWay).Notebook |> Option.bind _.Danger)
                  danger
                  "a foe does not back off because nobody was asked"
          }

          test "a fight kills whom the turning point needs: the act has another after the same page (#486)" {
              let opening, _, far = placedPages ()
              let world = Evolve.ofPages [ opening ]
              let netta = world.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")

              let entry =
                  { world.Arc.Value.Cast.Head with
                      Key = CastKey "holder"
                      Name = netta.Name
                      Kind = CastPerson
                      Bound = Some(Character netta.Id, 0) }

              // The turning point needs Netta.
              let events =
                  opening.Events
                  |> List.map (fun event ->
                      match event with
                      | ActDetailed(act, beats, cast) ->
                          let beats =
                              beats
                              |> List.map (fun beat -> if beat.Turn then { beat with Needs = [ entry.Key ] } else beat)

                          ActDetailed(act, beats, cast @ [ entry ])
                      | other -> other)

              let round life =
                  [ { opening with Events = events }
                    { blank 1 with
                        Round = Some 1
                        Events = [ LifeChanged(netta.Id, life) ] } ]

              let turn = StoryArc.turnOf 1 world.Arc.Value |> Option.get

              let after life = (step (plotter (fun _ -> false) (fakeWriter [ spine ])) (round life)).Arc

              Expect.isFalse (after Alive |> List.exists _.IsArcEdited) "she lives: nothing"

              Expect.equal
                  (after Dead |> List.filter (fun event -> event.IsBeatGone || event.IsArcEdited))
                  [ // Act 3 needs her for its own: that waits until the act is in play.
                    BeatGone(BeatKey "c1", 1)
                    BeatGone(turn.Key, 1)
                    ArcEdited(MakeTurn far.Key, BeatLost turn.Key) ]
                  "the last event with a place ends the act"
          }

          test
              "an event that waits only for somebody whom the page has with the heroes comes: the log had them elsewhere (#573)" {
              let opening, beat, _ = placedPages ()
              let made = Evolve.ofPages [ opening ]
              let oriel = made.Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")

              let person =
                  { (made.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")) with
                      Id = CharacterId "oriel-vane"
                      Name = "Oriel Vane"
                      Location = LocationId "far-tower" }

              let events =
                  opening.Events
                  |> List.map (fun event ->
                      match event with
                      | ActDetailed(act, beats, cast) ->
                          let beats =
                              beats
                              |> List.map (fun other ->
                                  if other.Key = beat.Key then
                                      { other with
                                          Needs = oriel.Key :: other.Needs }
                                  else
                                      other)

                          ActDetailed(act, beats, cast)
                      | other -> other)

              let page number narration =
                  { blank number with
                      Input = "We look round."
                      Beat = "They look round."
                      Narration = narration }

              let pages =
                  [ { opening with Events = events }
                    { page 1 "Oriel Vane goes off along the shore." with
                        Events = [ CharacterCreated person ]
                        Arced = Some [ CastBound(oriel.Key, Character person.Id, 1) ] }
                    page 2 "Oriel Vane stands at the heroes' side and points." ]

              let after (beside: BesideStep.Ask) =
                  let calls = plotter ((=) "eventcheck") (fakeWriter [ spine ])

                  let calls =
                      { calls with
                          Beside = Some beside
                          // The place is this one, and the event has not been told.
                          Odds =
                              fun agent rule question ct ->
                                  let agent = if rule = ArrivalPrompts.shownRule then "shown" else agent
                                  calls.Odds agent rule question ct }

                  step calls pages

              let sure (letterOf: Beside.Where) : BesideStep.Ask =
                  fun _ question _ _ ->
                      let order =
                          if question.Contains "A: Oriel Vane is with" then Beside.orders.Head else Beside.orders[1]

                      let letter = Beside.letters[List.findIndex ((=) letterOf) order]
                      Task.FromResult(Some(Map [ letter, 1.0 ]))

              let moved = CharacterMoved(person.Id, made.PartyLocation)
              let isDue (result: PlotStep.PlotStep) = result.Arc |> List.contains (BeatDue(beat.Key, 2))

              let there = after (sure Beside.Where.With)
              Expect.contains there.Arc moved "the log follows the page"
              Expect.isTrue (isDue there) "and the event comes"

              for where in [ Beside.Where.Apart; Beside.Where.Told ] do
                  let elsewhere = after (sure where)
                  Expect.isFalse (List.contains moved elsewhere.Arc) "nobody moves"
                  Expect.isFalse (isDue elsewhere) "it waits as before"

              let failed = after (fun _ _ _ _ -> failwith "no model")
              Expect.isFalse (List.contains moved failed.Arc) "a fault moves nobody"
              Expect.stringContains (Option.defaultValue "" failed.Problem) "no model" "and is told"
          }

          test "an event that waits at a place is not pushed at the party; one that waits for a person is (#469)" {
              let pushes (placed: bool) =
                  let opening, beat, far = placedPages ()
                  let made = Evolve.ofPages [ opening ]
                  let arc = made.Arc.Value
                  let oriel = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")
                  let tower = LocationId "far-tower"

                  let person =
                      { (made.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")) with
                          Id = CharacterId "oriel-vane"
                          Name = "Oriel Vane"
                          Location = tower }

                  // The far event is the only smaller one left, so the story leans on it.
                  let gone =
                      StoryArc.beatsOf 1 arc
                      |> List.filter (fun other -> not other.Turn && other.Key <> far.Key)
                      |> List.map (fun other -> BeatGone(other.Key, 1))

                  let waiting =
                      { blank 1 with
                          Events = [ CharacterCreated person ]
                          Arced =
                              Some(
                                  [ CastBound(CastKey "far", EntityRef.Location tower, 1)
                                    CastBound(oriel.Key, Character person.Id, 1)
                                    BeatOpened(far.Key, 1) ]
                                  @ gone
                              ) }

                  let events =
                      opening.Events
                      |> List.map (fun event ->
                          match event with
                          | ActDetailed(act, beats, cast) when not placed ->
                              let beats =
                                  beats
                                  |> List.map (fun other ->
                                      if other.Key = far.Key then { other with Needs = [ oriel.Key ] } else other)

                              ActDetailed(act, beats, cast)
                          | other -> other)

                  let pages =
                      [ { opening with Events = events }; waiting ]
                      @ [ for number in 2 .. StoryArc.openWait + 2 -> blank number ]

                  let arced, _ = ArcStep.after pages (Evolve.ofPages pages).Notebook
                  arced |> List.exists (fun event -> event.IsBeatPushed)

              Expect.isTrue (pushes false) "the control: one that waits for a person comes to the party"
              Expect.isFalse (pushes true) "one that waits at a place does not"
          }

          test "no push of the main arc on a side quest's page, though the count before it calls for one (#227)" {
              let arc = Evolve.fold world (drafted ())
              let blank = openingPage ()

              let at number events =
                  { blank with
                      Number = number
                      Events = events }

              let idle =
                  { blank with
                      Events = blank.Events @ [ PlaceJudged(world.PartyLocation, false) ] }
                  :: [ for number in 1 .. 2 * StoryArc.driftAfter -> at number [] ]

              let pushes pages =
                  ArcStep.after pages arc.Notebook
                  |> fst
                  |> List.exists (fun event ->
                      match event with
                      | BeatPushed _ -> true
                      | _ -> false)

              Expect.isTrue (pushes idle) "sixteen idle pages push"

              // Nothing of it is here: its cast is empty.
              let side: SideQuest =
                  { Key = SideKey "s1"
                    Hook = HookKey "h1"
                    Quest = QuestId "q"
                    Shape = Fetch
                    Stakes = { Who = CastKey "s1k1"; Loses = "x" }
                    HandIn = None
                    Cast = []
                    Beats = [ sideBeat "s1b1" None ]
                    Drafted = 17
                    Stage = SideRunning }

              let during = idle @ [ at 17 (SideQuests.drafted side 17); at 18 [] ]
              Expect.isFalse (pushes during) "not while it is served"

              // Page 16's push was held back: the count is past sixteen when the main story is served again.
              let over = during @ [ at 19 [ QuestServed(None, 19) ]; at 20 [] ]
              Expect.equal (StoryArc.drift over) (2 * StoryArc.driftAfter + 2) "eighteen"
              Expect.isTrue (pushes over) "the push still comes"

              let pushed =
                  match ArcStep.after over arc.Notebook with
                  | events, notebook ->
                      List.updateAt
                          (over.Length - 1)
                          { List.last over with
                              Arced = Some events
                              Plotted = Some notebook }
                          over

              Expect.isFalse (pushes (pushed @ [ at 21 [] ])) "once"
          }

          test "the side-quest events survive the log (#227)" {
              let key = SideKey "s1"

              let side handIn stage : SideQuest =
                  { Key = key
                    Hook = HookKey "h1"
                    Quest = QuestId "q"
                    Shape = Hunt
                    Stakes = { Who = CastKey "s1k1"; Loses = "x" }
                    HandIn = handIn
                    Cast = []
                    Beats = [ sideBeat "s1b1" (Some 3); sideBeat "s1b2" None ]
                    Drafted = 2
                    Stage = stage }

              let hook holder : Hook =
                  { Key = HookKey "h1"
                    Title = "t"
                    Goal = "g"
                    Holder = holder
                    Pay = Rich
                    Taken = Some(QuestId "q", 2)
                    Place = None }

              let place, person = LocationId "inn", CharacterId "tam"

              let events =
                  [ HubJudged(place, true)
                    HooksSeeded(place, 1, [])
                    HooksSeeded(place, 1, [ hook (ContactPlace place); hook (ContactPerson person) ])
                    HookTaken(HookKey "h1", QuestId "q", 2)
                    SideQuestDrafted(side None SideRunning)
                    SideQuestDrafted(side (Some(ContactPerson person)) (SideReturning 4))
                    SideQuestDrafted(side (Some(ContactPlace place)) (SideEnded(5, Broken)))
                    QuestServed(Some key, 2)
                    QuestServed(None, 3)
                    SideQuestReturning(key, 4)
                    SideQuestEnded(key, Rewarded, 5) ]

              Expect.equal (Json.deserialize<Event list>(Json.serialize events)) (Ok events) "read back"
          }

          test
              "a hub's jobs: dealt once by code, offered in the note with reason and pay, one taken by the choosing question (#334)" {
              let choosing = ConcurrentQueue<string>()
              let fake = fakeWriter [ spine ]

              let fake =
                  { fake with
                      Writer =
                          { fake.Writer with
                              Which =
                                  fun words question _ ->
                                      fake.Asked.Enqueue("which", question words)

                                      let word =
                                          match choosing.TryDequeue() with
                                          | true, word -> word
                                          | _ -> "NONE"

                                      Task.FromResult(List.replicate 2 (Some(Map [ word, 1.0 ]))) } }

              let count agent = agents fake |> List.filter ((=) agent) |> List.length
              let isTown agent = agent = "hubcheck" || agent = "landcheck"
              let opened = recorded (step (plotter isTown fake) [ openingPage () ]) [ openingPage () ]
              let known = Evolve.ofPages opened
              Expect.isTrue known.Hubs[known.PartyLocation] "a hub"
              Expect.equal (count "landcheck") LandPrompts.lands.Length "each land asked once"
              Expect.equal known.Hooks.Length JobDeal.count "two jobs"

              for hook in known.Hooks do
                  let place = Expect.wantSome hook.Place "it has a place"
                  Expect.isTrue (known.Locations.ContainsKey place.At) "which is there at once"

                  match hook.Holder with
                  | ContactPerson who ->
                      Expect.equal known.Characters[who].Location known.PartyLocation "the asker is here"
                  | ContactPlace _ -> failtest "a person asks"

              let untold = NotebookPrompts.notebookNote known opened false false false

              let told =
                  { blank 1 with
                      Narration = "what-they-read"
                      Events = known.Hooks |> List.map (_.Key >> JobTold) }

              let read = opened @ [ told ]
              let note = NotebookPrompts.notebookNote (Evolve.ofPages read) opened false false false

              for hook in known.Hooks do
                  Expect.isFalse (untold.Contains hook.Goal) "nobody has told it yet"
                  Expect.stringContains note hook.Goal "the goal"
                  Expect.stringContains note hook.Place.Value.Why "the reason"
                  Expect.stringContains note (SideQuests.payWords known hook.Pay) "the pay"
                  Expect.isFalse (note.Contains hook.Place.Value.Really) "never what is so"

              // The trouble is there though nobody took the job.
              let place = known.Hooks.Head.Place.Value

              let there =
                  NotebookPrompts.notebookNote { known with PartyLocation = place.At } opened false false false

              Expect.stringContains there "GOING ON AT" "the party may walk in unasked"
              Expect.stringContains there place.Really "the game master's own note says what is so"

              choosing.Enqueue "B"
              let hearing = step (plotter (fun _ -> true) fake) read
              Expect.isFalse (hearing.Arc |> List.exists _.IsHookTaken) "not on the page that tells it"
              Expect.equal (choosing.Count, count "takencheck") (1, 0) "nor is it asked"
              choosing.Clear()

              let next =
                  read
                  @ [ { blank 2 with
                          Input = "words-of-the-player" } ]

              let refused = step (plotter (fun _ -> false) fake) next
              Expect.isFalse (refused.Arc |> List.exists _.IsHookTaken) "not agreed"

              choosing.Enqueue "B"
              let second = known.Hooks[1]
              let taking = step (plotter (fun _ -> false) fake) next

              Expect.equal
                  (taking.Arc
                   |> List.choose (function
                       | HookTaken(key, _, page) -> Some(key, page)
                       | _ -> None))
                  [ second.Key, 2 ]
                  "the second, and no other"

              Expect.equal (taking.Arc |> List.filter _.IsQuestStarted |> List.length) 1 "its quest made from it"
              Expect.equal (count "takencheck") 0 "two jobs are one question"

              let asked = fake.Asked |> Seq.filter (fst >> (=) "which") |> Seq.map snd |> Seq.last
              Expect.stringContains asked "words-of-the-player" "what the player wrote"
              Expect.stringContains asked "what-they-read" "what they had read"

              // The other job stays on offer, asked about alone now.
              let after =
                  read
                  @ [ { List.last next with
                          Arced = Some taking.Arc } ]

              let note = NotebookPrompts.notebookNote (Evolve.ofPages after) after false false false
              Expect.stringContains note $"\"{known.Hooks[0].Title}\"" "the other is still on offer"
              Expect.isFalse (note.Contains $"- \"{second.Title}\"") "the job taken is not"
              let both = step (plotter (fun agent -> agent = "takencheck") fake) (after @ [ blank 3 ])
              Expect.contains (both.Arc |> List.map _.IsHookTaken) true "a second job beside the first"
              Expect.equal (count "landcheck") LandPrompts.lands.Length "no town is dealt for twice in an act"

              // The party has left the one who told it, and says yes to them by name all the same.
              let first = known.Hooks[0]

              let asker =
                  match first.Holder with
                  | ContactPerson who -> known.Characters[who].Name
                  | ContactPlace _ -> failtest "a person asks"

              let gone =
                  read
                  @ [ { blank 2 with
                          Events = [ PartyMoved(first.Place.Value.At, known.Party) ] } ]

              let answer input =
                  (step (plotter (fun agent -> agent = "takencheck") fake) (gone @ [ { blank 3 with Input = input } ]))
                      .Arc
                  |> List.choose (function
                      | HookTaken(key, _, _) -> Some key
                      | _ -> None)

              Expect.isEmpty (answer "We look round.") "not on every page"
              Expect.equal (answer $"\"We will do it, {asker}.\"") [ first.Key ] "agreed from afar"
          }

          test "a place that is no hub has no jobs (#334)" {
              let fake = fakeWriter [ spine ]
              let result = step (plotter (fun _ -> false) fake) [ openingPage () ]
              Expect.contains result.Arc (HubJudged(world.PartyLocation, false)) "not a hub"
              Expect.isFalse (agents fake |> List.contains "landcheck") "its land is not asked"
              Expect.isEmpty (result.Arc |> List.filter _.IsHooksSeeded) "nothing dealt"
          }

          test "a turning point given to the page ends its act there, and the act's break is revised" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let page =
                  { blank 1 with
                      Events =
                          [ BeatGiven(BeatKey "a1", 1); BeatReached(BeatKey "a1", 1); ActEnded(1, 1); ActBegan(2, 1) ]
                      Narration = "one" }

              step calls (opening @ [ page ]) |> ignore
              Expect.contains (agents fake) "revise" "the act break revision is asked"
          }

          test "a failed place question is said, and the event is put at the start" {
              let fake = fakeWriter [ spine ]

              let writer =
                  { fake.Writer with
                      Where = fun _ _ _ -> Task.FromResult(Error "transport: gone") }

              let _, problem =
                  Expect.wantOk
                      (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None))
                      "drafted"

              // No place is cast by this spine, so only the start is offered and it is still asked.
              Expect.stringContains (Expect.wantSome problem "a problem line") "transport: gone" "why"
          }

          test "the last act's moment is read once, and written again when it settles the story's question by itself" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let last =
                  { blank 1 with
                      Arced =
                          Some
                              [ ActEnded(1, 1); ActBegan(2, 1); ActEnded(2, 1); ActBegan(3, 1); ActDetailed(3, [], []) ] }

              let world = Evolve.ofPages (opening @ [ last ])
              let beat = (StoryArc.turnOf 3 world.Arc.Value).Value

              let odds yes : Map<string, float> option =
                  Some(Map [ "YES", (if yes then 1.0 else 0.0); "NO", (if yes then 0.0 else 1.0) ])

              let weigh (settles: string -> bool) reword world =
                  let writer =
                      { fake.Writer with
                          Odds =
                              fun _ _ question _ ->
                                  let yes = settles (question [ "YES"; "NO" ])
                                  Task.FromResult [ odds yes; odds yes ]
                          Reword = fun _ _ -> Task.FromResult reword }

                  run (ArcStep.weigh writer world 2 CancellationToken.None)

              let better: Result<ArcDraft.Reworded, string> = Ok { What = "The gate groans, half open." }
              let settled (question: string) = question.Contains beat.What
              let written = weigh settled better world
              Expect.equal written [ MomentWeighed(beat.Key, Some "The gate groans, half open.", 2) ] "new words"
              let after = Evolve.fold world written
              Expect.equal (StoryArc.turnOf 3 after.Arc.Value).Value.What "The gate groans, half open." "in the plan"
              Expect.isEmpty (weigh settled better after) "once"
              Expect.equal (weigh (fun _ -> false) better world) [ MomentWeighed(beat.Key, None, 2) ] "it was open"

              Expect.equal
                  (weigh (fun _ -> true) better world)
                  [ MomentWeighed(beat.Key, None, 2) ]
                  "no better: the old words stay"

              Expect.isEmpty
                  (run (
                      ArcStep.weigh
                          { fake.Writer with
                              Odds = fun _ _ _ _ -> Task.FromResult [] }
                          world
                          2
                          CancellationToken.None
                  ))
                  "nobody was asked"
          }

          test "a deed at the turning point ends the act; the next act is detailed in the same step" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun agent -> agent = "beatcheck") fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let oriel =
                  (Evolve.ofPages opening).Arc.Value.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")

              let made = Evolve.ofPages opening

              let person =
                  { (made.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")) with
                      Id = CharacterId "oriel-vane"
                      Name = "Oriel Vane" }

              let ready =
                  { blank 1 with
                      Events = [ CharacterCreated person ]
                      Arced =
                          Some
                              [ CastBound(oriel.Key, Character person.Id, 1)
                                BeatReached(BeatKey "a2", 1)
                                BeatReached(BeatKey "a3", 1)
                                BeatOpened(BeatKey "a1", 1) ]
                      Narration = "one" }

              let page = { blank 2 with Narration = "two" }
              let result = step calls (opening @ [ ready; page ])
              Expect.contains result.Arc (BeatReached(BeatKey "a1", 2)) "told"
              Expect.isFalse (result.Arc |> List.exists _.IsActEnded) "it waits for a deed"
              Expect.isFalse (result.Arc |> List.exists _.IsXpGained) "and nobody is paid for coming there"
              let told = opening @ [ ready; { page with Arced = Some result.Arc } ]
              let ended = StoryArc.ended (Evolve.ofPages told).Arc.Value 3 1

              let done' =
                  { blank 3 with
                      Narration = "three"
                      Events = MomentFaced(1, 3, Faced.Deed(person.Id, "the deed", None, true)) :: ended }

              let result = step calls (told @ [ done' ])
              Expect.isTrue (result.Arc |> List.exists (fun event -> event.IsActDetailed)) "act 2 detailed"
              Expect.contains (agents fake) "revise" "the act break revision is asked"
              Expect.isFalse (result.Arc |> List.exists _.IsArcEdited) "with its own turning point"

              // Act 2's own was lost while act 1 was in play (#486): it gets another once its events are written.
              let lost =
                  { ready with
                      Arced = ready.Arced |> Option.map (fun events -> events @ [ BeatGone(BeatKey "b1", 1) ]) }

              let result =
                  step
                      calls
                      (opening
                       @ [ lost
                           { page with
                               Arced = Some [ BeatReached(BeatKey "a1", 2) ] }
                           done' ])

              let steps =
                  result.Arc
                  |> List.choose (function
                      | ActDetailed(number, _, _) -> Some $"detailed {number}"
                      | ArcEdited(MakeTurn(BeatKey key), BeatLost(BeatKey "b1")) -> Some $"turn {key[0]}"
                      | _ -> None)

              Expect.equal steps [ "detailed 2"; "turn b" ] "one of act 2's new events"
          }

          test
              "an act whose every event is lost in a fight ends on the next turn page, and the next is written there (#564)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]
              let arc = (Evolve.ofPages opening).Arc.Value
              let made = Evolve.ofPages opening
              let act = StoryArc.beatsOf 1 arc

              let person =
                  { (made.Characters.Values |> Seq.head) with
                      Id = CharacterId "oriel-vane"
                      Name = "Oriel Vane"
                      Life = Dead }

              let oriel = arc.Cast |> List.find (fun entry -> entry.Name = "Oriel Vane")

              let needy =
                  { arc with
                      Beats =
                          arc.Beats
                          |> List.map (fun beat -> if beat.Act = 1 then { beat with Needs = [ oriel.Key ] } else beat) }

              let opening =
                  opening
                  |> List.map (fun page ->
                      { page with
                          Arced = page.Arced |> Option.map (fun events -> events @ [ ArcDrafted needy ]) })

              let death =
                  { blank 1 with
                      Events = [ CharacterCreated person ]
                      Arced = Some [ CastBound(oriel.Key, Character person.Id, 1) ]
                      Round = Some 1 }

              let pages = opening @ [ death ]
              let round = step calls pages

              Expect.equal
                  (round.Arc |> List.filter _.IsBeatGone |> List.length)
                  act.Length
                  "every event is lost on the round"

              Expect.isFalse (round.Arc |> List.exists _.IsActEnded) "a round ends no act"

              let death =
                  { death with
                      Arced = Some((death.Arced |> Option.defaultValue []) @ round.Arc) }

              fake.Asked.Clear()
              let result = step calls (opening @ [ death; { blank 2 with Narration = "two" } ])

              let steps =
                  result.Arc
                  |> List.choose (function
                      | ActEnded(number, _) -> Some $"ended {number}"
                      | ActBegan(number, _) -> Some $"began {number}"
                      | ActDetailed(number, _, _) -> Some $"detailed {number}"
                      | ArcRevised(ActBreak number, _) -> Some $"revised {number}"
                      | BeatReached _ -> Some "reached"
                      | _ -> None)

              Expect.equal steps [ "ended 1"; "began 2"; "detailed 2"; "revised 1" ] "in this order, once"
              Expect.equal (agents fake |> List.filter ((=) "revise") |> List.length) 1 "the reviser is asked once"
          }

          test "an act break that code did alone is put to the reviser after the next page, once (story-read.md)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let lost =
                  { blank 1 with
                      Arced = Some [ ActEnded(1, 1); ActBegan(2, 1) ]
                      Narration = "one" }

              let revised (result: PlotStep.PlotStep) =
                  result.Arc
                  |> List.choose (function
                      | ArcRevised(ActBreak number, _) -> Some number
                      | _ -> None)

              let pages = opening @ [ lost; { blank 2 with Narration = "two" } ]
              let result = step calls pages
              Expect.equal (revised result) [ 1 ] "asked now"
              let later = recorded result pages @ [ { blank 3 with Narration = "three" } ]
              Expect.isEmpty (revised (step calls later)) "and not again"
              let late = opening @ [ lost; { blank 12 with Narration = "twelve" } ]
              Expect.isNone (StoryArc.missedBreak late) "nor long after"
          }

          test "after the last act's turning point the next turn page closes the book" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let ended =
                  { blank 1 with
                      Arced = Some [ ActEnded(1, 1); ActBegan(2, 1); ActEnded(2, 1); ActBegan(3, 1); ActEnded(3, 1) ]
                      Narration = "one" }

              let before = Evolve.ofPages (opening @ [ ended ])
              Expect.isTrue (StoryArc.closing before) "closing"

              let pages =
                  opening
                  @ [ { ended with
                          Summary = "The vault stands open." } ]

              let question = before.Arc.Value.Ending
              let note = ArcPrompts.lastPageNote before pages
              Expect.stringContains note "THIS IS THE LAST PAGE OF THE BOOK" "told"
              Expect.stringContains note question "the question"
              Expect.isFalse (note.Contains "What came of it") "nothing settled it"

              // What settled it is told by the page's own summary, never in the plan's words.
              let won = Evolve.fold before [ BeatReached(BeatKey "c1", 1) ]
              let note = ArcPrompts.lastPageNote won pages
              Expect.stringContains note $"{question}\nWhat came of it, on page 1: The vault stands open." "it came"
              let turn = (StoryArc.tryBeat (BeatKey "c1") won.Arc.Value).Value
              Expect.isFalse (note.Contains turn.What) "not the plan's words"
              Expect.stringContains note "they never learned it" "an older story's may say so"

              // What the heroes did about it answers the question (docs/design/deed-turns.md).
              let hero = before.Party.Head

              let facing cameOff =
                  Evolve.fold before [ MomentFaced(3, 1, Faced.Deed(hero, "hold the vault door", None, cameOff)) ]

              let note = ArcPrompts.lastPageNote (facing true) pages
              Expect.stringContains note "hold the vault door" "what they did"
              Expect.stringContains note "It came off." "and what came of it"
              Expect.isFalse (note.Contains "never learned") "so there is an answer"
              Expect.stringContains note "it went well for them" "whatever is rolled on this page"
              let lost = ArcPrompts.lastPageNote (facing false) pages
              Expect.stringContains lost "It failed" "a bad one too"
              Expect.stringContains lost "it went badly for them" "and it stands"
              let left = Evolve.fold before [ MomentFaced(3, 1, Faced.NothingLeft) ]
              Expect.stringContains (ArcPrompts.lastPageNote left pages) "they never learned it" "lost with no deed"

              Expect.equal (ArcPrompts.lastPageNote (Evolve.ofPages opening) opening) "" "no other page has it"

              // Beside it the DM's notes hold nothing that would begin something.
              let stirred =
                  { before with
                      Notebook =
                          { before.Notebook with
                              Scene =
                                  Some
                                      { Question = "Who knocks?"
                                        Endings = []
                                        Began = 1 }
                              Pending = [ Complication None ] } }

              Expect.equal (NotebookPrompts.notebookNote stirred pages false false false) "" "no scene, no complication"
              let going = Evolve.fold stirred [ ActBegan(3, 1) ]

              let going =
                  { going with
                      Arc =
                          going.Arc
                          |> Option.map (fun arc ->
                              { arc with
                                  Acts = arc.Acts |> List.map (fun act -> { act with Ended = None }) }) }

              Expect.stringContains
                  (NotebookPrompts.notebookNote going pages false false false)
                  "COMPLICATION"
                  "on any other page"

              let result = step calls (opening @ [ ended; { blank 2 with Narration = "two" } ])
              Expect.contains result.Arc (BookClosed 2) "closed"
          }

          test "the book closes only on a page that could end it (#569)" {
              let calls = plotter (fun _ -> false) (fakeWriter [ spine ])
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let ended =
                  { blank 1 with
                      Arced = Some [ ActEnded(1, 1); ActBegan(2, 1); ActEnded(2, 1); ActBegan(3, 1); ActEnded(3, 1) ]
                      Narration = "one" }

              let closes (page: Page) = (step calls (opening @ [ ended; page ])).Arc |> List.contains (BookClosed 2)
              let page = { blank 2 with Narration = "two" }
              Expect.isTrue (closes page) "closed"

              Expect.isFalse
                  (closes
                      { page with
                          Events = [ RoadTaken([], 60) ] })
                  "a journey by itself does not end the story (#569)"

              let fight =
                  FightBegan
                      { Round = 1
                        Order = []
                        Timers = []
                        StartedOnPage = 2
                        Fled = None
                        Edges = None }

              Expect.isFalse (closes { page with Events = [ fight ] }) "nor a page that leaves a fight on"

              // The round that ends the fight was played as a round: neither writer was told of an end.
              let begun = { page with Events = [ fight ] }

              let over =
                  { blank 3 with
                      Events = [ FightEnded FightEnd.Won ]
                      Narration = "three" }

              let after = opening @ [ ended; begun; over ]
              Expect.isTrue (Evolve.ofPages after).Combat.IsNone "the fight is over"
              Expect.isFalse ((step calls after).Arc |> List.exists _.IsBookClosed) "nor the round that ends one"
              let quiet = { blank 4 with Narration = "four" }
              Expect.contains (step calls (after @ [ quiet ])).Arc (BookClosed 4) "the page after it does"
          }

          test
              "a revision that falls due on an aftermath (#389) is asked for there, not lost; an event that waits needs none" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let quiet =
                  [ for number in 1 .. StoryArc.driftAfter - 2 ->
                        { blank number with
                            Narration = $"quiet {number}" } ]

              let number = StoryArc.driftAfter - 1

              let fall =
                  { blank number with
                      Events = allFall (Evolve.ofPages opening) }

              let before = opening @ quiet @ [ fall ]

              let made =
                  Expect.wantSome
                      (Aftermath.after (fun _ -> true) 7UL (number + 1) (Evolve.ofPages before))
                      "an aftermath is owed"

              let pages =
                  before
                  @ [ { blank (number + 1) with
                          Events = made.Events } ]

              Expect.isTrue (Aftermath.outsidePlot pages) "outside the plot"
              Expect.isNone (StoryArc.trigger pages) "eight pages without the story (#592)"

              let beat = (Evolve.ofPages pages).Arc.Value.Beats |> List.find (_.Turn >> not)

              let pages =
                  pages
                  |> List.map (fun page ->
                      if page.Number = number + 1 then
                          { page with
                              Arced = Some [ BeatGone(beat.Key, page.Number) ] }
                      else
                          page)

              Expect.equal (StoryArc.trigger pages) (Some(BeatLost beat.Key)) "a lost event falls due on it"
              fake.Asked.Clear()
              step calls pages |> ignore
              Expect.equal (agents fake) [ "revise" ] "the reviser is asked, and nothing else"
          }

          test "the book does not close on an aftermath (#389): the next page is told to end it, and closes it" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let opening = recorded (step calls [ openingPage () ]) [ openingPage () ]

              let fall =
                  { blank 1 with
                      Events = allFall (Evolve.ofPages opening)
                      Arced = Some [ ActEnded(1, 1); ActBegan(2, 1); ActEnded(2, 1); ActBegan(3, 1); ActEnded(3, 1) ]
                      Narration = "one" }

              let made =
                  Expect.wantSome
                      (Aftermath.after (fun _ -> true) 7UL 2 (Evolve.ofPages (opening @ [ fall ])))
                      "an aftermath is owed"

              let pages =
                  opening
                  @ [ fall
                      { blank 2 with
                          Events = made.Events
                          Narration = "two" } ]

              let pages = recorded (step calls pages) pages
              let after = Evolve.ofPages pages
              Expect.isFalse (StoryArc.closed after) "still open"

              Expect.stringContains (ArcPrompts.lastPageNote after pages) "THIS IS THE LAST PAGE OF THE BOOK" "told"

              let result = step calls (pages @ [ { blank 3 with Narration = "three" } ])
              Expect.contains result.Arc (BookClosed 3) "closed on the page that was told"
          }

          test
              "the Narrator sees no arc role and nothing the arc made that no words named; the Resolver's slice keeps them (#239)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let full = Slice.stateSlice after pages
              Expect.stringContains full "role-of-netta" "the Resolver's slice keeps the role"
              Expect.stringContains full "Salt Ledger" "and the sited ledger"
              let narrator = Slice.playersSlice (PlayersView.seen pages "" after) pages

              for words in [ "role-of"; "Netta Crane"; "Salt Ledger" ] do
                  Expect.isFalse (narrator.Contains words) $"the Narrator's slice holds no '{words}'"

              // The beat (or summary, or shot) brings them in: the Narrator sees them, never the role.
              let named = Slice.playersSlice (PlayersView.seen pages "Netta Crane lifts the Salt Ledger." after) pages

              Expect.stringContains named "Netta Crane" "named by the page's words"
              Expect.stringContains named "Salt Ledger" "the ledger too"
              Expect.isFalse (named.Contains "role-of") "still no role"

              // She joins, and the log keeps who she is (#582): so does the DM's side, and nobody else reads it.
              let netta = after.Characters.Values |> Seq.find (fun who -> who.Name = "Netta Crane")

              let beside =
                  { after with
                      Party = after.Party @ [ netta.Id ]
                      Characters =
                          after.Characters.Add(
                              netta.Id,
                              { netta with
                                  Kind = PlayerCharacter
                                  Concept = "role-of-netta"
                                  Location = after.PartyLocation
                                  Joined = Some after.Clock }
                          ) }

              Expect.stringContains
                  (Slice.stateSlice beside pages)
                  "Netta Crane [netta-crane]: role-of-netta"
                  "the Resolver's"

              let seen = PlayersView.seen pages "Netta Crane waits." beside

              for slice in [ Slice.playersSlice seen pages; Slice.playersState seen pages ] do
                  Expect.stringContains slice "someone who joined the party" "a companion"
                  Expect.isFalse (slice.Contains "role-of") "and no role"
          }

          test "a page that brings one of the cast in with their role: the Narrator sees them, never the role (#489)" {
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) (fakeWriter [ spine ])) [ opening ]) [ opening ]
              let before = Evolve.ofPages pages

              let context: Decide.Context =
                  { Rng = Rng.seeded 1UL
                    AttackedThisPage = Set.empty
                    Denials = None
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let after, events, refused =
                  Decide.applyOps
                      context
                      before
                      [ CreateCharacter
                            { Name = "Oriel Vane"
                              Pronouns = None
                              Concept = "role-of-oriel"
                              Visual = "a thin man with ringed fingers"
                              Description = "Role of Oriel."
                              StatBlock = None
                              Attitude = Indifferent
                              Place = Place "here"
                              Carrying = [] } ]

              Expect.isEmpty refused "made"
              Expect.stringContains (Slice.stateSlice after pages) "role-of-oriel" "the Resolver's slice keeps the role"
              let narrator = Slice.playersSlice (PlayersView.seenOn pages events "Oriel Vane waits." after) pages
              Expect.stringContains narrator "Oriel Vane" "seen"

              for words in [ "role-of-oriel"; "Role of Oriel" ] do
                  Expect.isFalse (narrator.Contains words) $"no '{words}'"

              // What happened on the page is told beside the state (#504).
              let oriel = (after.Characters.Values |> Seq.find (fun person -> person.Name = "Oriel Vane")).Id
              let look text = UpdateDescription(EntityRef.Character oriel, text)
              let _, looks, _ = Decide.applyOps context after [ look "Role of Oriel, now afraid."; look "He sweats." ]
              let told = events @ looks
              let seen = PlayersView.seenOn pages told "Oriel Vane waits." (Evolve.fold before told)
              let facts = Slice.playersFacts seen before (Evolve.fold before told) told |> String.concat "\n"
              Expect.stringContains facts "Oriel Vane appears: a thin man with ringed fingers" "by their look"
              Expect.stringContains facts "Now afraid." "what else the page says of them is told"
              Expect.stringContains facts "He sweats." "a look of its own is told"
              Expect.isFalse (facts.Contains "Role of Oriel") "never by their role"
          }

          test "the Interpreter's request names nothing the arc made that no words named, and no role (#247)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages
              let input = "Mira looks around the harbour."
              let schema, prompt = Interpret.interpretRequest after (Interpret.view after pages) input

              let made =
                  pages
                  |> List.collect (fun page -> page.Events @ (page.Arced |> Option.defaultValue []))
                  |> List.choose (fun event ->
                      match event with
                      | CharacterCreated who when who.Name = "Netta Crane" -> Some(Id.character who.Id, who.Name)
                      | ItemCreated thing when thing.Name = "Salt Ledger" -> Some(Id.item thing.Id, thing.Name)
                      | _ -> None)

              Expect.equal (made |> List.map snd |> List.sort) [ "Netta Crane"; "Salt Ledger" ] "the arc made both"
              Expect.isFalse (prompt.Contains "role-of") "no role"

              for id, name in made do
                  Expect.isFalse (prompt.Contains name) $"the prompt holds no '{name}'"
                  Expect.isFalse (schema.Contains $"\"{id}\"") $"the grammar holds no '{id}'"

              // Once a page's words name them, the players know them, and so does the Interpreter (never the role).
              let told =
                  pages
                  @ [ { blank pages.Length with
                          Narration = "Netta Crane lifts the Salt Ledger." } ]

              let knownSchema, knownPrompt = Interpret.interpretRequest after (Interpret.view after told) input

              for id, name in made do
                  Expect.stringContains knownPrompt name $"named: the prompt shows '{name}'"
                  Expect.stringContains knownSchema $"\"{id}\"" $"named: the grammar offers '{id}'"

              Expect.isFalse (knownPrompt.Contains "role-of") "still no role"
          }

          test "the target question offers no unnamed arc-made person, and no arc role in any label (#247)" {
              let fake = fakeWriter [ spine ]
              let opening = openingPage ()
              let pages = recorded (step (plotter (fun _ -> false) fake) [ opening ]) [ opening ]
              let after = Evolve.ofPages pages

              let check =
                  { Actor = after.Party.Head
                    Intent = "looks around"
                    Kind = Check("to look", SkillCheck Perception, Medium, Normal, None) }

              let labels (pages: Page list) =
                  Obstacles.offered (Interpret.view after pages).Seen.World check
                  |> List.map (fun candidate -> Id.obstacle candidate.Id + " " + candidate.Label)
                  |> String.concat "\n"

              let realLabels =
                  Obstacles.here after |> List.map (fun candidate -> candidate.Label) |> String.concat "\n"

              Expect.stringContains realLabels "role-of" "the real candidates carry the arc's role"
              let unnamed = labels pages
              Expect.isFalse (unnamed.Contains "role-of") "no role"
              Expect.isFalse (unnamed.Contains "Netta Crane") "no unnamed arc-made person"

              let told =
                  pages
                  @ [ { blank pages.Length with
                          Narration = "Netta Crane waves from the quay." } ]

              let named = labels told
              Expect.stringContains named "Netta Crane" "named: offered"
              Expect.isFalse (named.Contains "role-of") "named: still no role"
          }

          test "the opening's storyteller sees the opening's people, not their role (#239)" {
              let opening = openingPage ()
              let opened = Evolve.fold Evolve.empty opening.Events
              let slice = Slice.playersSlice (PlayersView.seen [ opening ] "Netta Crane" opened) []
              Expect.stringContains slice "Netta Crane" "shown: the brief asks for the people here"
              Expect.isFalse (slice.Contains "role-of") "no role"
              let unnamed = Slice.playersSlice (PlayersView.seen [ opening ] "" opened) []
              Expect.isFalse (unnamed.Contains "Netta Crane") "the opening names them, or nothing shows them"
          }

          test "the players' prompts hold no arc: the state slice, and the note before anything is due" {
              let opened = Evolve.fold Evolve.empty (openingPage ()).Events
              let slice = Slice.stateSlice opened [ openingPage () ]

              for words in
                  [ "throughline-secret-words"
                    "ending-question-words"
                    "turn-one-event"
                    "node-two-event"
                    "role-of-oriel"
                    "lead-to" ] do
                  Expect.isFalse (slice.Contains words) $"the slice holds no '{words}'"

              let note = NotebookPrompts.notebookNote opened [ openingPage () ] false false false

              for words in
                  [ "throughline-secret-words"
                    "ending-question-words"
                    "turn-one-event"
                    "node-one-event"
                    "act-one-question" ] do
                  Expect.isFalse (note.Contains words) $"the note holds no '{words}'"
          } ]

// ---------- The revealed look (#243, docs/design/revealed-look.md) ----------

/// A fake look writer: every prompt is kept; the answer is `answer prompt`.
let private lookWriter (prompts: ConcurrentQueue<string>) (answer: string -> Result<string, string>) : LookStep.Writer =
    fun _ prompt _ ->
        prompts.Enqueue prompt
        Task.FromResult(answer prompt)

let private withLooks (writer: LookStep.Writer) (calls: PlotStep.Plotter) = { calls with Looks = Some writer }

/// The opening page with the arc drafted from `drafting` and the opening's people made.
let private openingFrom (drafting: ArcDraft.Spine) =
    let fake = fakeWriter [ drafting ]

    let events, _ =
        Expect.wantOk (run (ArcStep.draft fake.Writer world [] world.PartyLocation 0 CancellationToken.None)) "drafted"

    let people = ArcStep.openingPeople (Evolve.fold world events)

    { blank 0 with
        Events = setupEvents @ events @ people }

let private person (world: World) name = world.Characters.Values |> Seq.find (fun character -> character.Name = name)

let private thing (world: World) name = world.Items.Values |> Seq.find (fun item -> item.Name = name)

/// The pages with the step's results on the last one, as the store merges them (its looks after its arc's events).
let private recordedWithLooks (result: PlotStep.PlotStep) (pages: Page list) =
    recorded
        { result with
            Arc = result.Arc @ result.Looks }
        pages

/// The opening and its plot step (no looks: nothing is named yet), then a turn page whose words name Netta and the
/// ledger.
let private namingPages (calls: PlotStep.Plotter) (opening: Page) =
    let opened = recorded (step { calls with Looks = None } [ opening ]) [ opening ]

    opened
    @ [ { blank 1 with
            Input = "We look around."
            Narration = "Netta Crane, gaunt and grey-haired, holds out the Salt Ledger." } ]

[<Tests>]
let lookTests =
    testList
        "revealed look step"
        [ test "what an arc person sells is asked by their look, once it is written, and never by their role (#328)" {
              let fake = fakeWriter [ spine ]
              let questions = ConcurrentQueue<string>()

              let calls =
                  { plotter (fun _ -> false) fake with
                      Shops =
                          Some(fun _ question _ _ ->
                              questions.Enqueue question
                              Task.FromResult(Some(Map [ "NOTHING", 1.0 ]))) }

              let ofNetta () = questions |> Seq.filter _.Contains("Netta Crane") |> Seq.toList
              let looking = calls |> withLooks (lookWriter (ConcurrentQueue()) (fun _ -> Ok "a gaunt herb seller"))
              let named = namingPages calls (openingFrom spine)
              let after = recordedWithLooks (step looking named) named
              Expect.isEmpty (ofNetta ()) "not before the page names them, nor before their look"
              step looking (after @ [ blank 2 ]) |> ignore
              let asked = ofNetta ()
              Expect.isNonEmpty asked "then they are asked about"

              for question in asked do
                  Expect.stringContains question "a gaunt herb seller" "by the look"
                  Expect.isFalse (question.Contains "role-of") "not the role"
          }

          test "once a page names them, what the arc made gets a look written for it, never told the role (#243)" {
              let fake = fakeWriter [ spine ]
              let prompts = ConcurrentQueue<string>()
              let look = "a gaunt figure in a sea-grey cloak"
              let calls = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok look))
              let opening = openingPage ()
              let first = step calls [ opening ]
              Expect.isEmpty first.Looks "no page names anyone yet: nothing is written blind"
              Expect.isEmpty (List.ofSeq prompts) "and the writer is not asked"

              let pages = namingPages calls opening
              let result = step calls pages
              Expect.isEmpty result.LookProblems "no problem"
              let after = Evolve.ofPages (recordedWithLooks result pages)
              let netta = person after "Netta Crane"
              let ledger = thing after "Salt Ledger"
              Expect.equal netta.Visual look "Netta is drawn from her look"
              Expect.equal netta.Description look "and described by it"
              Expect.equal netta.Concept "role-of-netta" "her role stays on the DM's side"
              Expect.equal ledger.Description look "the ledger has its look too"
              Expect.contains result.Looks (LookWritten(EntityRef.Character netta.Id, look, look)) "a look event"
              Expect.isFalse (result.Arc |> List.exists _.IsLookWritten) "kept apart from the arc's events"

              for prompt in prompts do
                  for secret in [ "role-of"; "throughline-secret-words"; "lead-to"; "situation-at-the-opening" ] do
                      Expect.isFalse (prompt.Contains secret) $"the writer is never told '{secret}'"

              let nettaPrompt = prompts |> Seq.find (fun prompt -> prompt.Contains "THE PERSON: Netta Crane")
              Expect.stringContains nettaPrompt "gaunt and grey-haired" "from the words that named her"

              Expect.isTrue
                  (prompts |> Seq.exists (fun prompt -> prompt.Contains "THE THING: Salt Ledger"))
                  "the ledger's"

              let named = Slice.playersSlice (PlayersView.seen pages "Netta Crane waits." after) pages
              Expect.stringContains named look "the Narrator sees her look"
          }

          test "the writer never reads a disguise or an aim: the role's and the wants' words stay the DM's (#243)" {
              let disguised =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Netta Crane" then
                                  { entry with
                                      Role = "a goblin spy posing as a halfling net-mender"
                                      Wants = "to see the elf queen dead" }
                              else
                                  entry) }

              // The request lists every people for everyone (#258), so the proof is that the secrets change nothing in it.
              let asked (drafting: ArcDraft.Spine) =
                  let prompts = ConcurrentQueue<string>()

                  let calls =
                      plotter (fun _ -> false) (fakeWriter [ drafting ])
                      |> withLooks (lookWriter prompts (fun _ -> Ok "a gaunt figure"))

                  step calls (namingPages calls (openingFrom drafting)) |> ignore
                  List.ofSeq prompts

              let prompts = asked disguised
              Expect.isNonEmpty prompts "asked"
              Expect.equal prompts (asked spine) "the same requests, whatever the role and the wants"

              for prompt in prompts do
                  for secret in [ "spy"; "net-mender"; "queen" ] do
                      Expect.isFalse (prompt.Contains secret) $"never '{secret}'"
          }

          test "a refusal is recorded and logged as a look's, not the plotter's; the next step asks again" {
              let fake = fakeWriter [ spine ]
              let prompts = ConcurrentQueue<string>()
              let failing = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Error "away"))
              let pages = namingPages failing (openingPage ())
              let first = step failing pages
              Expect.isNone first.Problem "not the plotter's problem"
              Expect.contains first.LookProblems "the look of Netta Crane: away" "the look's"
              let netta = person (Evolve.ofPages pages) "Netta Crane"
              Expect.contains first.Looks (LookRefused(EntityRef.Character netta.Id, "away")) "recorded"
              let stored = recordedWithLooks first pages
              Expect.equal (person (Evolve.ofPages stored) "Netta Crane").Visual PlayersView.publicLook "plain still"

              let look = "a gaunt woman, grey hair tied back with net-cord"
              let working = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok look))

              let next =
                  stored
                  @ [ { blank 2 with
                          Input = "We wait."
                          Narration = "Rain." } ]

              let second = step working next
              let after = Evolve.ofPages (recordedWithLooks second next)
              Expect.equal (person after "Netta Crane").Visual look "written at the next step"
          }

          test "a creature's look is its name, and the look writer is never asked for it (#258)" {
              let creatures =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Netta Crane" then { entry with Kind = ArcDraft.Creature } else entry) }

              let prompts = ConcurrentQueue<string>()

              let calls =
                  plotter (fun _ -> false) (fakeWriter [ creatures ])
                  |> withLooks (lookWriter prompts (fun _ -> Ok "a gaunt figure"))

              let pages = namingPages calls (openingFrom creatures)
              let result = step calls pages
              let netta = person (Evolve.ofPages (recordedWithLooks result pages)) "Netta Crane"
              Expect.equal (netta.Visual, netta.Description) ("Netta Crane", "Netta Crane") "its name alone, once named"
              Expect.isFalse (prompts |> Seq.exists _.Contains(": Netta Crane")) "never asked"
              Expect.isNonEmpty prompts "the others are"
          }

          test "a person is asked for fields, a place and a thing for one look, as before (#258)" {
              let fake = fakeWriter [ spine ]
              let kinds = ConcurrentQueue<CastKind * string>()

              let recording: LookStep.Writer =
                  fun ask prompt _ ->
                      kinds.Enqueue(ask.Kind, prompt)
                      Task.FromResult(Ok "a gaunt figure")

              let calls = plotter (fun _ -> false) fake |> withLooks recording
              step calls (namingPages calls (openingPage ())) |> ignore

              for kind, prompt in kinds do
                  Expect.equal (prompt.Contains "- Who: ") (kind = CastPerson) "fields for a person only"
                  Expect.equal (prompt.Contains "THE PERSON: ") (kind = CastPerson) "the kind is the entity's"

              Expect.isTrue (kinds |> Seq.exists (fun (kind, _) -> kind = CastPerson)) "a person asked"
              Expect.isTrue (kinds |> Seq.exists (fun (kind, _) -> kind = CastThing)) "a thing asked"

              // Every choice the schema offers is written out in the request, not picked blind.
              let personPrompt = kinds |> Seq.find (fun (kind, _) -> kind = CastPerson) |> snd

              for choices in
                  [ "one of Adult, Child, Band, Creature."
                    "one of Human, Dwarf, Elf, HalfElf, Halfling, Gnome, Orc, HalfOrc, Goblin, Hobgoblin, Kobold, Dragonborn, Tiefling, Goliath, Other."
                    "one of Young, MiddleAged, Old."
                    "one of Small, Slight, Tall, Sturdy, Stout, Average."
                    "one of CloudedEyes, MissingEye, MissingEar, MissingHand, ScarredFace, CrookedNose, WeatheredSkin, Freckles, Tattoo, NoMark." ] do
                  Expect.stringContains personPrompt choices "the whole list"

              // Pinned: the looks of places and things were measured with this request and schema (§6, §7 mark 6).
              let bible =
                  { world.Bible with
                      Genre = "Low fantasy."
                      Tone = "Grim." }

              for kind, heading, word in [ CastPlace, "PLACE", "place"; CastThing, "THING", "thing" ] do
                  Expect.equal
                      (LookPrompts.user
                          bible
                          { Kind = kind
                            Name = "Gull Tower"
                            Pronouns = None
                            Words = [ " Gull Tower leans. " ] })
                      (String.concat
                          "\n"
                          [ "THE WORLD: Low fantasy.. Grim."
                            ""
                            $"THE {heading}: Gull Tower"
                            ""
                            "THE STORY'S WORDS ABOUT IT:"
                            "- Gull Tower leans."
                            ""
                            $"WRITE NOW: Look: how the {word} looks, in one or two sentences." ])
                      $"a {word}'s request"

              Expect.equal
                  Schema.look
                  """{"type":"object","properties":{"Look":{"type":"string"}},"required":["Look"],"additionalProperties":false}"""
                  "and its schema"

              Expect.equal
                  (System.Security.Cryptography.SHA256.HashData(
                      System.Text.Encoding.UTF8.GetBytes LookPrompts.describer
                   )
                   |> System.Convert.ToHexString)
                  "61A582941BE71674D217F2CEC388AE63234F978C73C1BE49E1DD0622B0DAA46F"
                  "and its instructions (a hash: changing them needs a new measurement)"
          }

          test "looks alone are no notebook change: a step that only wrote looks leaves Notebook None (#243)" {
              let fake = fakeWriter [ spine ]
              let calls = plotter (fun _ -> false) fake
              let pages = namingPages calls (openingPage ())
              // The step once without looks, to learn what it records of its own.
              let without = step calls pages
              let stored = recorded without pages

              let next =
                  stored
                  @ [ { blank 2 with
                          Input = "We wait."
                          Narration = "Netta Crane nods." } ]

              let plain = step calls next

              let withLooks' =
                  step (calls |> withLooks (lookWriter (ConcurrentQueue()) (fun _ -> Ok "a gaunt figure"))) next

              Expect.isNonEmpty withLooks'.Looks "looks written"
              Expect.equal withLooks'.Notebook plain.Notebook "the notebook is as it is without them"
              Expect.equal withLooks'.Arc plain.Arc "and the arc's events"
          }

          test "no looks after a round page (#243)" {
              let fake = fakeWriter [ spine ]
              let prompts = ConcurrentQueue<string>()

              let calls =
                  plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok "a gaunt figure"))

              let pages = namingPages calls (openingPage ())

              let round =
                  (List.truncate 1 pages)
                  @ [ { (List.last pages) with
                          Round = Some 1 } ]

              let result = step calls round
              Expect.isEmpty result.Looks "none"
              Expect.isEmpty (List.ofSeq prompts) "the writer is not asked"
          }

          test "a writer that does not answer within the looks' deadline is a refusal (#243)" {
              let fake = fakeWriter [ spine ]
              let pages = namingPages (plotter (fun _ -> false) fake) (openingPage ())
              let never: LookStep.Writer = fun _ _ _ -> TaskCompletionSource<_>().Task
              use limit = new CancellationTokenSource(System.TimeSpan.FromMilliseconds 50.0)
              let looks = run (LookStep.write never pages limit.Token)
              Expect.isNonEmpty looks.Events "something recorded"
              Expect.isTrue (looks.Events |> List.forall _.IsLookRefused) "every one a refusal"
              Expect.stringContains (List.head looks.Problems) "no look within the deadline" "said so"
          }

          test
              "no word check: a look that shares a word with the role is kept; the role never reaches the prompt (#243)" {
              let secretLedger =
                  { spine with
                      Cast =
                          spine.Cast
                          |> List.map (fun entry ->
                              if entry.Name = "Salt Ledger" then
                                  { entry with
                                      Role = "the smuggler's tally of bribes, bound in cracked leather" }
                              else
                                  entry) }

              let fake = fakeWriter [ secretLedger ]
              let prompts = ConcurrentQueue<string>()
              let look = "a thick ledger bound in cracked leather"
              let calls = plotter (fun _ -> false) fake |> withLooks (lookWriter prompts (fun _ -> Ok look))
              let pages = namingPages calls (openingFrom secretLedger)
              let result = step calls pages
              Expect.isEmpty result.LookProblems "nothing refused"
              let after = Evolve.ofPages (recordedWithLooks result pages)
              Expect.equal (thing after "Salt Ledger").Description look "kept: the shared words are what it looks like"

              for prompt in prompts do
                  for secret in [ "smuggler"; "bribes"; "cracked leather" ] do
                      Expect.isFalse (prompt.Contains secret) $"the writer is never told '{secret}'"
          }

          test
              "a look written in page N's step is a new portrait; a redraw of page N uses it, the first draw did not (#243)" {
              let fake = fakeWriter [ spine ]
              let look = "a gaunt figure in a sea-grey cloak"

              let calls =
                  plotter (fun _ -> false) fake |> withLooks (lookWriter (ConcurrentQueue()) (fun _ -> Ok look))

              let opening =
                  { openingPage () with
                      Narration = "Netta Crane mends a net." }

              let pages = recordedWithLooks (step calls [ opening ]) [ opening ]
              let netta = person (Evolve.ofPages pages) "Netta Crane"
              let looks = (Portraits.looksOf pages)[netta.Id]

              Expect.equal
                  (looks |> List.map (fun drawn -> drawn.Page, drawn.Text))
                  [ 0, PlayersView.publicLook; 0, look ]
                  "two looks on page 0: the plain one page 0's first picture was drawn with, then the step's"

              let paths = (Portraits.paths pages)[netta.Id]
              Expect.equal paths.Head (Portraits.original netta.Id) "the plain look's portrait"
              Expect.notEqual paths[1] paths.Head "hers is a portrait of its own, never the plain one on disk"
              let path, latest = (Portraits.at pages 0)[netta.Id]
              Expect.equal path paths[1] "a redraw of page 0 (and every later picture) sits the look from page 0's step"

              Expect.stringContains
                  (Illustrate.portraitPrompt "ink" (Portraits.drawn latest netta))
                  look
                  "and its prompt draws her look"

              let before = Portraits.looksOf [ opening ]
              Expect.equal before[netta.Id].Length 1 "a page with no plot step has one look, as before"
          } ]
