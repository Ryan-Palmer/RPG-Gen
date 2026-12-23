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
          Routes = fun _ _ _ _ -> none ()
          Revise = fun _ _ _ -> none ()
          Nights =
            fun afters people prompt _ ->
                asked.Enqueue(afters, people, prompt)
                Task.FromResult answers[asked.Count - 1]
          Hooks = None
          Odds = fun _ _ _ _ -> none ()
          Noted = ignore }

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
                    Steps = [ "one"; "two"; "three" ]
                    Pace = ClockPace.Steady
                    TimeBound = false }
                Detailed = true
                Began = Some 0
                Ended = None } ]
          Beats = []
          Cast =
            [ cast "k1" "Start" CastPlace (Some(Location world.PartyLocation, 0))
              cast "k2" "Wenna Reed" CastPerson None
              cast "k3" "The Salt Mill" CastPlace None ]
          Closed = None }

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
              Expect.equal people [ "Wenna Reed" ] "people"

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
                  [ Slice.resolversState world ready
                    Slice.stateSlice world ready
                    NotebookPrompts.notebookNote world ready false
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
          } ]
