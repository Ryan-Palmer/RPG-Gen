/// A page that is only a journey (#348, docs/design/travel.md section 13), and the lengths asked for behind the page.
module RPGGen.Engine.Tests.JourneyStepTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private here = world.PartyLocation
let private ford = LocationId "far-ford"

let private made =
    let exit toward label : Exit =
        { To = toward
          Label = label
          Tags = Set.empty }

    [ LocationCreated
          { world.Locations[here] with
              Id = ford
              Name = "Far Ford"
              Exits = [] }
      ExitAdded(here, exit ford "the long road")
      ExitAdded(ford, exit here "the road back") ]

let private road count =
    WayMeasured
        { One = here
          Other = ford
          Miles = count
          Terrain = Terrain.Open }

let private pagesWith events =
    [ { blank 0 with
          Events = setupEvents @ made @ events } ]

let private header = PipelineTests.header

let private draftWith seed pages =
    let journey = Expect.wantSome (Road.alone pages (Evolve.ofPages pages) ford) "a road"
    JourneyStep.draft { header with Seed = seed } pages "We go to Far Ford." journey

let private stopIn (page: Page) =
    page.Events
    |> List.tryPick (function
        | RoadStopped stop -> Some stop
        | _ -> None)

/// Drafts over many seeds: with a stop, and without.
let private drafts =
    lazy
        ([ 1UL .. 400UL ]
         |> List.map (fun seed -> draftWith seed (pagesWith [ road 8 ]))
         |> List.partition (fun (page, _) -> (stopIn page).IsSome))

let private odds answer (words: string list) =
    Some(Map [ for word in words -> word, (if word = answer then 0.97 else 0.01) ])

let private measured answer =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

    let ask: RoadStep.Ask =
        fun agent _ _ words ->
            asked.Enqueue agent
            Task.FromResult(odds (if agent = "waycheck" then answer else "YES") words)

    let events = (RoadStep.measureNew ask (pagesWith [])).GetAwaiter().GetResult()

    events
    |> List.filter (function
        | WayMeasured way -> Set [ way.One; way.Other ] = Set [ here; ford ]
        | _ -> false),
    List.ofSeq asked

/// One turn on the road to the ford, played with a Narrator that says one thing: the page and what it was asked.
let private playedOn pages seed (narration: string) =
    task {
        let requests = System.Collections.Concurrent.ConcurrentQueue<string>()
        let narrator = new NarrationTests.StubChat([ narration ]) :> IChatClient

        let listening =
            { new IChatClient with
                member _.GetResponseAsync(messages, options, ct) = narrator.GetResponseAsync(messages, options, ct)

                member _.GetStreamingResponseAsync(messages, options, ct) =
                    messages |> Seq.iter (fun message -> requests.Enqueue message.Text)
                    narrator.GetStreamingResponseAsync(messages, options, ct)

                member _.GetService(_, _) = null
                member _.Dispose() = () }

        let engine =
            { Shared.create (new HttpClient(new JoinStepTests.Answers([]))) Llm.defaults with
                Narrator = Llm.agent listening "narrator" "" 0.0f }

        let shown = System.Collections.Concurrent.ConcurrentQueue<string>()

        let! turned =
            Pipeline.turnOrAsk
                engine
                { header with Seed = seed }
                pages
                { Shared.PlayerTurn.first "We go to Far Ford." with
                    Toward = Some ford }
                (function
                | Shared.NarrationDelta delta -> shown.Enqueue delta
                | _ -> ())
                CancellationToken.None

        match turned with
        | Ok(Shared.Written page) -> return page, String.concat "\n" requests, String.concat "" shown
        | other -> return failtest $"no page: {other}"
    }

let private played seed narration = playedOn (pagesWith [ road 8 ]) seed narration

[<Tests>]
let tests =
    testList
        "a journey's page (#348)"
        [ test "how long it takes, as somebody would say it" {
              for minutes, words in
                  [ 20, "half an hour"
                    60, "an hour"
                    95, "an hour and a half"
                    160, "two and a half hours"
                    480, "eight hours" ] do
                  Expect.equal (JourneyStep.howLong minutes) words $"{minutes}"
          }

          test "one with nothing on the way ends at the place, and says so" {
              for page, telling in snd drafts.Value do
                  let after = Evolve.ofPages (pagesWith [ road 8 ] @ [ page ])
                  Expect.equal after.PartyLocation ford "there"
                  Expect.stringContains page.Beat "they come to Far Ford" "told"
                  Expect.stringContains telling.Note "Nothing happens on the way" "and the Narrator is held to it"

                  Expect.stringContains
                      telling.Note
                      "they have come to Far Ford and are there"
                      "arrived, not in sight of it"

                  Expect.equal page.Cast (Some []) "nobody new"
          }

          test "the nights are told in their order: the walking before each camp, and what is left after the last" {
              let beat miles =
                  [ 1UL .. 400UL ]
                  |> List.map (fun seed -> draftWith seed (pagesWith [ road miles ]) |> fst)
                  |> List.find (stopIn >> Option.isNone)
                  |> _.Beat

              Expect.stringContains
                  (beat 33)
                  "They walk for eight hours and camp by the road for the night. The day after, they walk for three hours,"
                  "one night"

              Expect.stringContains
                  (beat 60)
                  "camp by the road for the night. They walk all the next day and camp again. The day after, they walk for four hours,"
                  "two"

              Expect.stringContains (beat 84) "They walk all day for two days more and camp each night." "three"
          }

          test "code tells the nights, each as many as there were, and the Narrator goes on after them" {
              for miles, words in [ 33, [ "first day" ]; 60, [ "first day"; "next day" ]; 84, [ "Two more days" ] ] do
                  let ways =
                      [ 1UL .. 60UL ]
                      |> List.map (fun seed -> draftWith seed (pagesWith [ road miles ]))
                      |> List.filter (fun (page, _) -> (stopIn page).IsNone)
                      |> List.map snd

                  Expect.equal (ways |> List.distinctBy _.Nights).Length 3 "three ways to say it"

                  for telling in ways do
                      for word in words do
                          Expect.stringContains (telling.Nights.ToLower()) (word.ToLower()) $"{miles} miles"

                      Expect.isFalse (telling.Note.Contains telling.Nights) "the Narrator is not shown them, to copy"
                      Expect.isFalse (telling.Beat.Contains "camp") "and is given only the last day"
                      Expect.stringContains telling.Beat "This walk begins" "with its hours"
                      Expect.equal (JourneyStep.whole telling "On.") $"{telling.Nights}\n\nOn." "first on the page"
          }

          test "a first day with no walking left in it is not called a day's walk, nor are the days after it like it" {
              for miles in [ 60; 84 ] do
                  let _, telling =
                      [ 1UL .. 400UL ]
                      |> List.map (fun seed -> draftWith seed (pagesWith [ road miles; RoadTaken([], 470) ]))
                      |> List.find (fst >> stopIn >> Option.isNone)

                  Expect.stringStarts telling.Nights "There was no walking left in the first day" $"{miles} miles"
                  Expect.isFalse (telling.Nights.Contains "same way" || telling.Nights.Contains "too") telling.Nights
          }

          test "one that is stopped tells the thing and leaves the choice; the world holds after each" {
              let before = Evolve.ofPages (pagesWith [ road 8 ])
              let stopped = fst drafts.Value
              Expect.isGreaterThan stopped.Length 20 "enough to look at"

              for page, telling in stopped do
                  let stop = (stopIn page).Value
                  let after = Evolve.fold before page.Events
                  Expect.equal (Invariants.check before after) (Invariants.check before before) "nothing new is broken"
                  Expect.equal after.PartyLocation stop.Place "at the roadside"
                  Expect.equal after.Going (Some ford) "going on is to the ford"
                  Expect.isFalse (page.Beat.Contains "{") "every slot is filled"
                  Expect.isFalse (page.Beat.Contains after.Locations[stop.Place].Name) "our name is not in the beat"

                  match stop.Row with
                  | Some id ->
                      let row = Tables.OnTheRoad.met |> List.find (fun row -> row.Id = id)
                      Expect.stringContains page.Beat row.Choice "what is at stake"
                      Expect.equal page.Cast.Value.Length row.People.Length "its people are in the picture"

                      Expect.stringEnds (JourneyStep.whole telling "They walk.") telling.Met "code tells it, at the end"
                      let halt = if row.People.IsEmpty then "something" else "somebody|company"
                      Expect.isMatch (telling.Met.Split('.')[0]) halt "the walk stops first, for a person or a thing"
                      let given = telling.Beat + telling.Note

                      Expect.isFalse
                          (telling.Met = "" || given.Contains row.Choice)
                          "the Narrator is not told what it is"

                      for person in page.Cast.Value do
                          let known = Evolve.fold before telling.Events
                          Expect.isFalse (known.Characters.ContainsKey person) "nor who is there"
                  | None ->
                      Expect.isTrue (stop.Kind.IsThreat || stop.Kind.IsWeather) "code's own"
                      Expect.equal telling.Met "" "the Narrator tells it"
                      Expect.stringContains telling.Note "Do not tell what the party does" "the choice is the player's"
          }

          test "only the button for a place with a real road is a journey; a place they cannot set out for is refused" {
              let turn toward : Shared.PlayerTurn =
                  { Shared.PlayerTurn.first "We go to Far Ford." with
                      Toward = toward }

              let journeyOf pages toward = Pipeline.journeyOf pages (turn toward)
              Expect.equal (journeyOf (pagesWith [ road 8 ]) None) (Ok None) "words alone"
              Expect.equal (journeyOf (pagesWith []) (Some ford)) (Ok None) "no length: as before"
              Expect.isTrue (Expect.wantOk (journeyOf (pagesWith [ road 8 ]) (Some ford)) "ok").IsSome "a journey"
              Expect.isError (journeyOf (pagesWith [ road 8 ]) (Some here)) "they are there"
              Expect.isError (journeyOf (pagesWith []) (Some(LocationId "nowhere"))) "no such place"
          }

          test "every place the map offers can be set out for, and no other: from the far end and from a roadside too" {
              let opened = pagesWith [ road 8 ]
              let went toward = PartyMoved(toward, world.Party)

              let more number events = { blank number with Events = events }

              let stopped = fst drafts.Value |> List.head |> fst |> _.Events |> more 1

              for pages in
                  [ opened
                    opened @ [ more 1 [ went ford ] ]
                    opened @ [ more 1 [ went ford; went here ] ]
                    opened @ [ stopped ] ] do
                  for place in (Chart.ofPages pages (Evolve.ofPages pages)).Places do
                      let sent: Shared.PlayerTurn =
                          { Shared.PlayerTurn.first "We go." with
                              Toward = Some place.Id }

                      Expect.equal (Pipeline.journeyOf pages sent).IsOk place.MaySetOut $"{place.Name}"
          }

          testTask "in a turn only the Narrator writes, and it is told the journey" {
              let! page, request, _ = played header.Seed "The road is long, and then the ford."
              Expect.equal page.Narration "The road is long, and then the ford." "told"
              Expect.isEmpty page.Actions "nothing was interpreted"
              Expect.stringContains request "JOURNEY:" "with its note"
          }

          testTask
              "a place that the journey is not about is not in what the Narrator is sent, though they have been there" {
              let mill = LocationId "old-mill"

              let went =
                  [ road 8
                    LocationCreated
                        { world.Locations[here] with
                            Id = mill
                            Name = "Gorse Mill"
                            Exits = [] }
                    ExitAdded(
                        here,
                        { To = mill
                          Label = "the lane to Gorse Mill"
                          Tags = Set.empty }
                    )
                    PartyMoved(mill, world.Party)
                    PartyMoved(here, world.Party) ]

              let! _, (request: string), _ = playedOn (pagesWith went) header.Seed "The road ran on."
              Expect.isFalse (request.Contains "Gorse Mill") "not listed, not a way out"
              Expect.stringContains request "Far Ford" "the goal is"
          }

          testTask "what the road table stops them with is code's to tell: nothing the Narrator is sent holds any of it" {
              let isKind kind (page: Page, _) =
                  stopIn page |> Option.exists (fun stop -> stop.Row.IsSome && kind stop.Kind)

              for kind in [ (fun (kind: RoadKind) -> kind.IsTraveller); _.IsNews; _.IsNeed; _.IsSight; _.IsFind ] do
                  let index = fst drafts.Value |> List.findIndex (isKind kind)
                  let draft = (fst drafts.Value)[index] |> fst

                  let seed =
                      [ 1UL .. 400UL ]
                      |> List.find (fun seed -> (draftWith seed (pagesWith [ road 8 ]) |> fst).Beat = draft.Beat)

                  let! (page: Page), (request: string), (shown: string) = played seed "The road ran on."
                  let row = Tables.OnTheRoad.met |> List.find (fun row -> Some row.Id = (stopIn page).Value.Row)

                  for words in
                      [ row.Text; row.Text.Split(". ")[0]; row.Choice ]
                      @ (row.People |> List.map (fun (met: Tables.Rows.Met) -> met.Look)) do
                      Expect.isFalse (request.Contains words) $"{row.Id}: {words}"

                  for CharacterId person in page.Cast.Value do
                      Expect.isFalse (request.Contains $"[{person}]") $"{row.Id}: who is there"

                  Expect.stringStarts page.Narration "The road ran on.\n\n" "the walk first"
                  Expect.equal shown page.Narration "what the reader saw come in is the page"
          }

          test "a new way is measured from the answer: a few steps has no miles, a day is asked about its land" {
              Expect.equal (measured "STEPS" |> fst) [] "steps"
              let day, asked = measured "ROAD"
              Expect.equal day.Length 1 "one length for the way, not two"
              Expect.contains asked "roughcheck" "and its land"
              Expect.equal (measured "ROAD" |> fst) day "the same each time"

              match day with
              | [ WayMeasured way ] -> Expect.equal way.Terrain Terrain.Rough "rough"
              | _ -> ()
          } ]
