/// What the party believes, in the plot step and in what the storyteller is told (#337, docs/design/belief.md): formed with
/// the act, turned by a lead, and never told apart from the truth before that.
module RPGGen.Engine.Tests.BeliefStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests
open RPGGen.Engine.Tests.ArcStepTests

let private lead = "A carter's bill for the Cinder Quarry lies in the ash."

let private draft: ArcDraft.Belief =
    { Truth = "stop the founder"
      Place = "Ferry House"
      Lead = lead
      Goal = "take the bell back"
      ToldBy = "Netta Crane"
      Cast = [ castDraft "Ferry House" ArcDraft.Place "where they think it is" ] }

/// The fake spine, its turning point at a place.
let private placed =
    let first = spine.Acts.Head

    { spine with
        Cast = spine.Cast @ [ castDraft "Cinder Quarry" ArcDraft.Place "where the bell is" ]
        Acts =
            { first with
                TurningPoint =
                    { first.TurningPoint with
                        Needs = "Cinder Quarry" :: first.TurningPoint.Needs } }
            :: spine.Acts.Tail }

let private run (work: Task<'result>) = work.GetAwaiter().GetResult()

let private writing (reply: ArcDraft.Belief) =
    let asked = ConcurrentQueue<Soundness * string list * string>()

    asked,
    { (fakeWriter [ placed ]).Writer with
        Belief =
            fun soundness tellers prompt _ ->
                asked.Enqueue(soundness, tellers, prompt)
                Task.FromResult(Ok reply) }

let private writer = snd (writing draft)

/// The opening page, its act 1 with the first belief that code rolled as `soundness`.
let private opening (soundness: Soundness) =
    let events, _ =
        Expect.wantOk (run (ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None)) "drafted"

    let events = events |> List.filter (fun event -> not event.IsBeliefFormed)
    let detailed = Evolve.fold world events
    let formed = run (ArcStep.believing None writer detailed [] 1 0 soundness CancellationToken.None)
    let world = Evolve.fold detailed formed

    { blank 0 with
        Events = setupEvents @ events @ formed @ ArcStep.openingPeople world }

let private play (pages: Page list) =
    recorded
        (step
            (plotter
                (fun _ -> false)
                { (fakeWriter [ placed ]) with
                    Writer = writer })
            pages)
        pages

let private note (pages: Page list) = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages false

let private goTo (name: string) (pages: Page list) =
    let world = Evolve.ofPages pages
    let place = world.Locations.Values |> Seq.find (fun place -> place.Name = name)

    play (
        pages
        @ [ { blank pages.Length with
                Events = [ PartyMoved(place.Id, world.Party) ] } ]
    )

let private believed (pages: Page list) = (Beliefs.current (Evolve.ofPages pages)).Value.Goal

[<Tests>]
let tests =
    testList
        "belief step"
        [ test "a mistaken belief is walked to, a lead is told there, and the page after it turns the belief" {
              let start = play [ opening Mistaken ]
              let turn = (StoryArc.turnOf 1 (Evolve.ofPages start).Arc.Value).Value
              let first = note start

              Expect.stringContains
                  first
                  "they must take the bell back, at Ferry House (Netta Crane told them)"
                  "theirs"

              for secret in [ "Cinder Quarry"; turn.What; turn.Lead; draft.Truth; lead ] do
                  Expect.isFalse (first.Contains secret) $"the page is not told: {secret}"

              let arrived = goTo "Ferry House" start
              Expect.equal (believed arrived) draft.Goal "the page comes first"
              let telling = note arrived

              Expect.stringContains
                  telling
                  $"AT Ferry House: this happens now, in front of the party: {lead}"
                  "the lead"

              Expect.isFalse (telling.Contains "WHAT THE PARTY BELIEVES") "nothing against it"

              let told = play (arrived @ [ blank 2 ])
              Expect.equal (believed told) draft.Truth "then the journal"

              Expect.stringContains
                  (note told)
                  "they must stop the founder, at Cinder Quarry"
                  "the page goes on from it"

              let met = goTo "Cinder Quarry" told
              Expect.stringContains (note met) turn.What "the turning point waits there"
          }

          test "the page is told nothing of how good the belief is" {
              let start = opening Mistaken

              let relabelled =
                  { start with
                      Events =
                          start.Events
                          |> List.map (fun event ->
                              match event with
                              | BeliefFormed(plan, first, cast) ->
                                  BeliefFormed(
                                      { plan with
                                          Soundness = Sound
                                          Lead = None },
                                      first,
                                      cast
                                  )
                              | other -> other) }

              Expect.equal (note (play [ start ])) (note (play [ relabelled ])) "the note"

              let brief page = ArcPrompts.openingBrief (Evolve.ofPages [ page ])
              Expect.equal (brief start) (brief relabelled) "the opening's brief"
              Expect.isFalse ((brief start).Contains "Cinder Quarry") "nor where it really is"
          }

          test "the turning point is not leaned toward before it is told" {
              let world = Evolve.ofPages [ opening Mistaken ]

              let reached =
                  StoryArc.beatsOf 1 world.Arc.Value
                  |> List.filter (fun beat -> not beat.Turn)
                  |> List.map (fun beat -> BeatReached(beat.Key, 1))
                  |> Evolve.fold world

              Expect.isNone (StoryArc.aim reached) "a belief stands"
              Expect.isSome (StoryArc.aim { reached with Beliefs = [] }) "without one it is, as before"
          }

          test "a belief that cannot be drafted is code's own, and true" {
              let asked, writer = writing { draft with Truth = "" }
              let world = Evolve.ofPages [ opening Mistaken ]
              let formed = run (ArcStep.believing None writer world [] 1 0 HalfRight CancellationToken.None)
              Expect.equal asked.Count 2 "asked twice"

              match formed with
              | [ BeliefFormed(plan, first, []) ] ->
                  Expect.equal (plan.Soundness, first.Goal) (Sound, Beliefs.plainGoal) "plain"
              | other -> failtest $"%A{other}"
          }

          test "each roll asks only for what it needs" {
              let schema soundness = Schema.arcBelief soundness [ "Netta Crane" ]
              Expect.stringContains (schema Sound) "Netta Crane" "who told them"
              Expect.notEqual (schema Sound) (schema HalfRight) "a goal of its own"
              Expect.notEqual (schema HalfRight) (schema Mistaken) "a place and a lead"

              let prompt soundness =
                  let asked, writer = writing draft
                  let world = Evolve.ofPages [ opening Mistaken ]
                  run (ArcStep.believing None writer world [] 1 0 soundness CancellationToken.None) |> ignore
                  let _, _, prompt = Seq.head asked
                  prompt

              Expect.isFalse ((prompt Sound).Contains "- Goal:") "sound"
              Expect.isFalse ((prompt HalfRight).Contains "- Lead:") "half right"
              Expect.stringContains (prompt Mistaken) "it names Cinder Quarry" "mistaken"
          } ]
