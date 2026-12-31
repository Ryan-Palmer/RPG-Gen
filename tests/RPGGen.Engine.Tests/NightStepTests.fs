/// The events in the night (#338, docs/design/night-events.md): the writer's request, the plot step's part, and the page
/// that tells one.
module RPGGen.Engine.Tests.NightStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.Night
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private secret = "a lantern swings where nobody holds it"

let private sound: NightDraft.Night -> Result<NightDraft.Nights, string> =
    fun night -> Ok { Nights = [ night ] }

/// A writer that answers the nights call with these in turn, and is asked for nothing else.
let private writer (answers: Result<NightDraft.Nights, string> list) =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string list * string list * string>()
    let none _ = failwith "not asked"

    let calls: ArcStep.ArcWriter =
        { Places = fun _ _ -> none ()
          Spine = fun _ _ -> none ()
          Detail = fun _ _ _ -> none ()
          Act = fun _ _ _ _ -> none ()
          Routes = fun _ _ _ _ -> none ()
          Where = fun _ _ _ -> Task.FromResult(Error "no odds")
          Revise = fun _ _ _ -> none ()
          Reword = fun _ _ -> Task.FromResult(Error "no model")
          Nights =
            fun afters people prompt _ ->
                asked.Enqueue(afters, people, prompt)
                Task.FromResult answers[asked.Count - 1]
          Which = fun _ _ _ -> Task.FromResult []
          Odds = fun _ _ _ _ -> none ()
          Noted = ignore
          Published = []
          KnownLands = [] }

    calls, asked

let private cast key name kind bound : CastEntry =
    { Key = CastKey key
      Kind = kind
      Name = name
      Role = $"the role of {name}"
      Wants = None
      Bound = bound
      Safe = false
      Hub = None
      Pronouns = None }

/// A story in act 1, its opening page and one turn page, with a person and a place the party has not met.
let private pages =

    let arc: Arc =
        { Throughline = "a throughline"
          Ending = "Will it end?"
          Opening =
            { Place = CastKey "k1"
              Situation = "it begins"
              Present = [] }
          Acts =
            [ { Number = 1
                Question = "Who did it?"
                Front =
                  { Name = "the front"
                    Owner = None
                    Wants = ""
                    Steps = [ "one"; "two"; "three" ] }
                Detailed = true
                Before = None
                Land = None
                Began = Some 0
                Ended = None } ]
          Beats =
            [ { Key = BeatKey "a2"
                Act = 1
                What = "something is learned"
                Lead = "a lead"
                Turn = false
                Needs = [ CastKey "k2"; CastKey "k3" ]
                Routes = []
                Opened = None
                Pushed = None
                Reached = None
                Lost = None
                Waits = None } ]
          Cast =
            [ cast "k1" "Start" CastPlace (Some(Location world.PartyLocation, 0))
              cast "k2" "Wenna Reed" CastPerson None
              cast "k3" "The Salt Mill" CastPlace None
              cast "k4" "Pell" CastPerson None ]
          Closed = None
          Truth = None }

    [ { blank 0 with
          Events = setupEvents @ [ ArcDrafted arc ] }
      { blank 1 with Narration = "Rain." } ]

let private draft: NightDraft.Night =
    { After = "the party has met Wenna Reed"
      Kind = NightDraft.Kind.Sign
      Who = "nobody"
      Moment = InTheNight
      What = secret }

let private run answers =
    let calls, asked = writer answers
    (NightStep.step calls pages CancellationToken.None).GetAwaiter().GetResult(), asked.ToArray()

[<Tests>]
let tests =
    testList
        "events in the night (#338)"
        [ test "written once for an act, from closed lists the request shows" {
              let (events, problem), asked = run [ sound draft ]
              Expect.isNone problem "no problem"

              match events with
              | [ NightsWritten(1, [ night ]) ] -> Expect.equal night.What secret "kept"
              | other -> failtestf "%A" other

              let afters, people, prompt = Array.exactlyOne asked
              Expect.equal afters [ "the party has met Wenna Reed"; "the party has been to The Salt Mill" ] "afters"
              Expect.equal people [ "Pell" ] "people: not one a waiting beat brings"

              for word in afters @ people do
                  Expect.stringContains prompt $"  - {word}\n" "shown"

              let schema = Schema.nights afters people

              for word in "nobody" :: afters @ people do
                  Expect.stringContains schema $"\"{word}\"" "in the grammar"
          }

          test "a draft code refuses is asked for once more with the reason, and then the act has none" {
              let wrong =
                  sound
                      { draft with
                          Kind = NightDraft.Kind.Person }

              let (events, problem), asked = run [ wrong; wrong ]
              Expect.equal events [ NightsWritten(1, []) ] "none"
              Expect.isSome problem "logged"
              let _, _, again = asked[1]
              Expect.stringContains again "is nobody who can come" "told why"
          }

          test "its words are in no request until the page that tells it" {
              let (events, _), _ = run [ sound draft ]

              let ready =
                  [ pages[0]
                    { pages[1] with
                        Arced = Some(events @ [ NightReady(NightKey "n1", 1) ]) } ]

              let world = Evolve.ofPages ready

              for request in
                  [ Slice.resolversState false world ready
                    Slice.stateSlice world ready
                    NotebookPrompts.notebookNote world ready false false false
                    NotebookPrompts.notebookText world
                    ArcPrompts.arcText world.Arc.Value
                    NightPrompts.resolverNote world [] ] do
                  Expect.isFalse (request.Contains secret) "silent"

              let told = Night.rest (Rng.fixedRolls [ 5; 5 ]) world LongRest
              let after = Evolve.fold world told
              let note = NightPrompts.resolverNote after told
              Expect.stringContains note secret "told to the Resolver"
              Expect.stringContains note "It is still night" "in its moment"
              let facts = String.concat "\n" (Slice.facts world after told)
              Expect.isFalse (facts.Contains secret) "the Narrator has it from the beat"
              Expect.stringContains facts "still night" "but knows the hour"
          }
          test "foes at the camp (real-dangers.md, slice 4): the page names them, some way off, with no blow" {
              let world = Evolve.ofPages pages

              let foe =
                  { Name = "Tall Bandit"
                    Pronouns = None
                    Concept = "a bandit"
                    Visual = "a tall bandit"
                    Description = "a tall bandit"
                    StatBlock = Some "bandit"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] }

              let told = Raid.broken (Rng.fixedRolls [ 5; 5 ]) world 240 [ foe ]
              let after = Evolve.fold world told
              let note = NightPrompts.resolverNote after told
              Expect.stringContains note "Tall Bandit [tall-bandit]" "who"
              Expect.stringContains note "No blow lands on this page" "a warning only"
              Expect.stringContains note "aloud what they want" "a bandit can talk"
              Expect.stringContains (String.concat "\n" (Slice.facts world after told)) "still night" "the hour"
              Expect.equal (NightPrompts.resolverNote after []) "" "no other page"
          }
          test "a stranger's secret role is not in the Narrator's request on the page that brings them" {
              let visit =
                  { Key = NightKey "n1"
                    Kind = Comes(CastKey "k4")
                    After = Met(CastKey "k2")
                    Moment = InTheNight
                    What = secret
                    Ready = Some 1
                    Told = None }

              let world = Evolve.fold (Evolve.ofPages pages) [ NightsWritten(1, [ visit ]) ]
              let told = Night.rest (Rng.fixedRolls [ 5; 5 ]) world LongRest
              let after = Evolve.fold world told

              let request (beat: string) = Slice.narratorsState false (PlayersView.seenOn pages told beat after) pages

              Expect.stringContains (request "Pell is at the fire.") "Pell" "shown, once the beat names them"
              Expect.isFalse ((request "Pell is at the fire.").Contains "the role of Pell") "not their role"
              Expect.isFalse ((request "A stranger is at the fire.").Contains "Pell") "nor their name before that"
          }
          test "the step after a page that left its event out makes it ready again (#437)" {
              let night =
                  { Key = NightKey "n1"
                    Kind = Sign
                    After = Met(CastKey "k2")
                    Moment = InTheNight
                    What = secret
                    Ready = Some 1
                    Told = None }

              let start =
                  [ pages[0]
                    { pages[1] with
                        Events = [ NightsWritten(1, [ night ]) ] } ]

              let after narration =
                  let events = Night.rest (Rng.fixedRolls [ 5; 5 ]) (Evolve.ofPages start) LongRest

                  let pages =
                      start
                      @ [ { blank 2 with
                              Events = events
                              Narration = narration } ]

                  (NightStep.step (fst (writer [])) pages CancellationToken.None).GetAwaiter().GetResult() |> fst

              Expect.equal (after "They sleep.\n\nMorning comes.") [ NightReady(NightKey "n1", 2) ] "left out"
              Expect.isEmpty (after $"They sleep.\n\nIn the dark {secret}.") "told"
          }

          test "a server stopped between the night's page and the morning goes on from the same night" {
              let root =
                  Store.StoriesRoot(
                      System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rpggen-night-{System.Guid.NewGuid():N}")
                  )

              let night =
                  { Key = NightKey "n1"
                    Kind = Sign
                    After = Met(CastKey "k2")
                    Moment = InTheNight
                    What = secret
                    Ready = Some 1
                    Told = None }

              let rest (pages: Page list) = Night.rest (Rng.fixedRolls [ 5; 5 ]) (Evolve.ofPages pages) LongRest

              let start =
                  [ pages[0]
                    { pages[1] with
                        Events = [ NightsWritten(1, [ night ]) ] } ]

              let woken = start @ [ { blank 2 with Events = rest start } ]

              try
                  let header: StoryHeader =
                      { LogVersion = 1
                        Id = "night"
                        Title = "A night"
                        Seed = 7UL
                        Created = System.DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }

                  Expect.isOk (Store.create root header) "created"

                  for page in woken do
                      Expect.isOk (Store.append root "night" page) "stored"

                  let loaded = (Expect.wantOk (Store.load root "night") "loads").Pages
                  let world = Evolve.ofPages loaded
                  Expect.equal (World.nightLeft world) 500 "from 21:40 to 06:00"
                  Expect.equal (rest loaded) (rest woken) "the same sleep"

                  let morning = Evolve.fold world (rest loaded)

                  Expect.equal
                      (World.minutes morning.Clock)
                      (World.minutes (Evolve.ofPages start).Clock + 12 * 60 + 20)
                      "the morning"

                  Expect.contains
                      (Slice.facts world morning (rest loaded))
                      "the party sleeps until morning"
                      "the page is told the morning, not the hours"

                  Expect.equal (World.nightLeft morning) 0 "slept out"
                  Expect.isFalse (rest loaded |> List.exists _.IsNightTold) "told once"
              finally
                  let (Store.StoriesRoot folder) = root

                  if System.IO.Directory.Exists folder then
                      System.IO.Directory.Delete(folder, true)
          } ]
