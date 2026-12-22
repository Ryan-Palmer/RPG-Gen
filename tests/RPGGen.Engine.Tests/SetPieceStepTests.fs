/// Set pieces in play (#275): the turn's questions with fake odds, what the Resolver is told, the guards' arrival, the
/// drafting call and the plot step's part, on the drowned choir.
module RPGGen.Engine.Tests.SetPieceStepTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests
open RPGGen.Eval

let private chapel = SetPieceFixtures.atChoir world
let private piece = SetPieceFixtures.choir
let private bram = chapel.Party[1]
let private effect index = piece.Parts[index].Effect

let private acts who intent =
    { Actor = who
      Intent = intent
      Kind = NoRoll intent }

/// An action whose check failed, with its roll.
let private failed who intent =
    let check = SkillCheck Athletics

    let die =
        { Faces = [ 2 ]
          Kept = 2
          Modifier = 0
          Total = 2
          Advantage = Normal }

    { Actor = who
      Intent = intent
      Kind = Check(intent, check, Medium, Normal, None) },
    [ Checked(who, check, 15, die, false) ]

let private after (world: World) (played: (PlannedAction * RollResult list) list) : Mechanics.Outcome =
    { World = world
      Rolls = []
      Events = []
      Attacked = Set.empty
      Rested = false
      Played = played }

let private call: Llm.CallRecord =
    { Agent = "partcheck"
      Seconds = 0.0
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = false
      Salvaged = false
      Retried = None }

/// One page at the set piece: `says` answers a question by its agent and its words. The outcome and the agents asked.
let private playRolls (says: string -> string -> bool) (world: World) (played: (PlannedAction * RollResult list) list) =
    let asked = ConcurrentQueue<string>()


    let ask agent _ question _ =
        asked.Enqueue agent
        let yes = if says agent question then 1.0 else 0.0
        Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), call)

    let outcome =
        (SetPieceStep.playWith ask 3 "the typed words" (after world played) CancellationToken.None).Result

    outcome, List.ofSeq asked

let private play says world (actions: PlannedAction list) =
    playRolls says world (actions |> List.map (fun action -> action, [ Unrolled action.Actor ]))

/// YES to the part whose effect is asked about when the intent names its key ("lamp", "high", "low").
let private byName (agent: string) (question: string) =
    agent = "partcheck"
    && piece.Parts
       |> List.exists (fun part ->
           let (PartKey key) = part.Key

           question.Contains $"is this true: {part.Effect}?"
           && (question.Split '\n' |> Array.exists (fun line -> line.Contains " does: " && line.Contains key)))

let private lampLit = PartMet(BeatKey "a1", PartKey "lamp", mira, 2)

let private turnTests =
    testList
        "a turn"
        [ test "away from a set piece nothing is asked or told" {
              let outcome, asked = play byName world [ acts mira "lights the lamp" ]
              Expect.equal outcome SetPieceStep.nothing "nothing"
              Expect.isEmpty asked "no call"
          }

          test "a met part: its event, its fact for the Resolver, and no word of what is missing" {
              let outcome, asked = play byName chapel [ acts mira "lights the lamp" ]
              Expect.equal outcome.Events [ PartMet(BeatKey "a1", PartKey "lamp", mira, 3) ] "the lamp"
              Expect.equal asked (List.replicate 4 "partcheck") "the second order only after a YES"
              Expect.stringContains outcome.Note $"makes this so: {effect 0}" "told"
              Expect.stringContains outcome.Note "Drowned Warden" "the guard's exact name"
              Expect.stringContains outcome.Note "The way stays shut" "shut"
              Expect.isFalse (outcome.Note.Contains(effect 1)) "the bells are for the party to find"
          }

          test "both bells by two members open the way, and the beat is told; one bell alone slips" {
              let lit = Evolve.fold chapel [ lampLit ]
              let outcome, _ = play byName lit [ acts mira "strikes the high bell"; acts bram "strikes the low bell" ]
              Expect.contains outcome.Events (SetPieceWon(BeatKey "a1", Solved, 3)) "open"
              Expect.stringContains outcome.Note "THE WAY OPENS" "told"
              Expect.stringContains outcome.Note "The way opens." "the beat itself"

              let alone, _ = play byName lit [ acts mira "strikes the high bell" ]
              Expect.isEmpty alone.Events "nothing holds, and no alarm"
              Expect.stringContains alone.Note $"for a moment only, and then it is undone: {effect 1}" "slipped"
          }

          test "a wrong try raises the alarm; looking about does not; the last step wakes the guard" {
              let tries agent _ = agent = "trycheck"
              let raised, asked = play tries chapel [ acts mira "shouts at the gate" ]
              Expect.equal raised.Events [ AlarmRaised(BeatKey "a1", 3) ] "one step"
              Expect.equal (asked |> List.countBy id) [ "partcheck", 3; "trycheck", 2 ] "the calls"
              Expect.stringContains raised.Note piece.Alarm[0] "the first step"

              let idle, _ = play (fun _ _ -> false) chapel [ acts mira "looks about" ]
              Expect.isEmpty idle.Events "no step"

              let nearly = Evolve.fold chapel (List.replicate 3 (AlarmRaised(BeatKey "a1", 2)))
              let woke, _ = play tries nearly [ acts mira "shouts at the gate" ]
              Expect.exists woke.Events _.IsAttitudeChanged "hostile"
              Expect.isTrue (woke.Fight |> List.exists _.IsStartFight) "their fight"
              Expect.stringContains woke.Note "The guards attack" "told"
          }

          test "doing again what is already done raises no alarm, nor does a try beside an act that meets a part" {
              let says agent question = byName agent question || agent = "trycheck"
              let lit = Evolve.fold chapel [ lampLit ]
              let again, asked = play says lit [ acts mira "lights the lamp"; acts bram "shouts at the gate" ]
              Expect.isEmpty again.Events "no part twice, and no alarm"
              Expect.isFalse (List.contains "trycheck" asked) "not asked whether it was a try"
              let help, _ = play says chapel [ acts mira "lights the lamp"; acts bram "holds a roof over it" ]
              Expect.equal help.Events [ PartMet(BeatKey "a1", PartKey "lamp", mira, 3) ] "the helper costs nothing"
          }

          test "an act whose roll failed meets nothing, raises nothing and is asked nothing" {
              let failing = failed bram "strikes a flame"
              let alone, asked = playRolls (fun _ _ -> true) chapel [ failing ]
              Expect.isEmpty alone.Events "no alarm"
              Expect.isEmpty asked "nothing asked"

              // An act beside it is still judged.
              let own, _ = playRolls byName chapel [ (acts mira "lights the lamp", [ Unrolled mira ]); failing ]
              Expect.contains own.Events (PartMet(BeatKey "a1", PartKey "lamp", mira, 3)) "her own deed stands"
          }

          test "no answer (a failed call) meets nothing and raises nothing" {

              let ask _ _ _ _ = Task.FromResult(None, call)

              let outcome =
                  (SetPieceStep.playWith
                      ask
                      3
                      ""
                      (after chapel [ acts mira "acts", [ Unrolled mira ] ])
                      CancellationToken.None)
                      .Result

              Expect.isEmpty outcome.Events "nothing"
          } ]

// ---------- The draft ----------

let private place key name bound : CastEntry =
    { Key = CastKey key
      Kind = CastPlace
      Name = name
      Role = "a place"
      Wants = None
      Bound = bound
      Safe = false
      MayJoin = false }

let private plain =
    let arc = chapel.Arc.Value

    { arc with
        Cast = [ place "k1" "The Beach" (Some(Location world.PartyLocation, 0)); place "k2" "Salt Mill" None ]
        Beats =
            [ { arc.Beats.Head with
                  Needs = [ CastKey "k2" ]
                  SetPiece = None } ] }

let private draft: ArcDraft.Obstacle =
    let part effect : ArcDraft.ObstaclePart =
        { Now = $"{effect}, not yet"
          Open = effect
          Note = $"how {effect} works"
          Lesson = $"the lesson of {effect}"
          Clues = [ "one clue"; "another clue" ] }

    { Beat = "a1"
      Situation = "Two millstones turn by themselves before the door."
      Parts = [ part "the left stone is still"; part "the right stone is still" ]
      Teamwork = ArcDraft.Teamwork.Apart
      Alarm = [ "The stones turn faster."; "Salt dust fills the room."; "The keeper attacks." ]
      Guards =
        [ { Name = "Salt Keeper"
            Who = "a man grey with salt" } ]
      GuardBlock = (SetPieces.guardBlocks world).Head }

let private withOdds odds (drafts: Result<ArcDraft.Obstacle, string> list) (arc: Arc) =
    let count = ref 0
    let noted = ConcurrentQueue<string>()

    let writer =
        { (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer with
            Obstacle =
                fun _ _ _ _ ->
                    let index = min count.Value (drafts.Length - 1)
                    count.Value <- count.Value + 1
                    Task.FromResult drafts[index]
            Odds = fun _ _ _ _ -> Task.FromResult odds
            Noted = noted.Enqueue }

    let beats, guards = (ArcStep.withObstacle writer world [] 0 arc arc.Beats CancellationToken.None).Result

    beats, guards, count.Value, List.ofSeq noted

let private withDrafts = withOdds []

let private draftTests =
    testList
        "the draft"
        [ test "a good draft is kept; a bad one is asked once more; two bad ones leave the plain act" {
              let kept, guards, calls, noted = withDrafts [ Ok draft ] plain
              Expect.isSome kept.Head.SetPiece "kept"
              Expect.equal (guards.Length, calls, noted) (1, 1, [ "setPiece drafted" ]) "one call"

              let bad = Ok { draft with Guards = [] }
              let again, _, calls, _ = withDrafts [ bad; Ok draft ] plain
              Expect.isSome again.Head.SetPiece "the retry passes"
              Expect.equal calls 2 "two calls"

              for failing in [ bad; Error "no answer" ] do
                  let beats, guards, calls, noted = withDrafts [ failing ] plain
                  Expect.equal (beats, guards, calls) (plain.Beats, [], 2) "a plain act"
                  Expect.stringStarts noted.Head "setPiece dropped" "noted"
          }

          test "a part that says its shut state twice, and two parts that say the same, are refused by code" {
              let parts edit = { draft with Parts = edit draft.Parts }

              let still =
                  parts (
                      List.map (fun part ->
                          { part with
                              Now = part.Open.ToUpper() + "." })
                  )

              let twins = parts (fun parts -> [ parts[0]; { parts[1] with Open = parts[0].Open } ])

              for bad, problem in [ still, "p1 is the same while"; twins, "both parts say the same" ] do
                  let _, _, _, noted = withDrafts [ Ok bad ] plain
                  Expect.stringContains noted.Head problem problem
          }

          test "a part sure to be still shut sends the draft back; an unsure answer or none keeps it" {
              let odds yes = [ Some(Map [ "YES", yes; "NO", 1.0 - yes ]); Some(Map [ "YES", yes; "NO", 1.0 - yes ]) ]
              let beatsFor answer = withOdds answer [ Ok draft ] plain
              let beats, _, calls, noted = beatsFor (odds 0.95)
              Expect.equal (beats, calls) (plain.Beats, 2) "asked again, then dropped"
              Expect.stringContains noted.Head "p2: Open says that the thing is still as it was" "why"

              for answer in [ odds 0.6; odds 0.0; [ None; None ] ] do
                  let beats, _, calls, _ = beatsFor answer
                  Expect.isSome beats.Head.SetPiece "kept"
                  Expect.equal calls 1 "one call"
          }

          test "at most one a story, and none without a place for it" {
              let _, _, calls, _ = withDrafts [ Ok draft ] chapel.Arc.Value
              Expect.equal calls 0 "it has one"
              let beat = { plain.Beats.Head with Needs = [] }
              let _, _, calls, _ = withDrafts [ Ok draft ] { plain with Beats = [ beat ] }
              Expect.equal calls 0 "nowhere to stand"
          }

          test "the schema's lists are code's, and an answer in its shape reads" {
              let text = Schema.arcObstacle [ "a2" ] [ "guard"; "thug" ]

              for word in [ "\"a2\""; "\"thug\""; "\"Now\""; "\"Open\""; "\"AtOnce\"" ] do
                  Expect.stringContains text word word

              Expect.equal (Json.deserialize<ArcDraft.Obstacle>(Json.serialize draft)) (Ok draft) "round trip"
          } ]

// ---------- The plot step ----------

/// The story's arc with the drafted set piece, its place not in the world yet.
let private storyArc =
    let beats, guards, _, _ = withDrafts [ Ok draft ] plain

    { plain with
        Beats = beats
        Cast = plain.Cast @ guards }

let private page number events =
    { blank number with
        Events = events
        Beat = "it happens"
        Narration = $"page {number}" }

/// The page on which the party comes to the salt mill, as the Resolver makes it.
let private arrival =
    let mill =
        { world.Locations[world.PartyLocation] with
            Id = LocationId "salt-mill"
            Name = "Salt Mill"
            Exits = [] }

    page
        1
        [ LocationCreated mill
          PartyMoved(mill.Id, world.Party)
          CastBound(CastKey "k2", Location mill.Id, 1) ]

let private opening = page 0 (setupEvents @ [ ArcDrafted storyArc ])

let private plotTests =
    testList
        "the plot step"
        [ test "the guards are made calm at the place once it is in the world, and once only" {
              Expect.isEmpty (ArcStep.postGuards (Evolve.ofPages [ opening ]) 0) "the place is not there yet"
              let there = Evolve.ofPages [ opening; arrival ]
              let posted = ArcStep.postGuards there 1
              let world' = Evolve.fold there posted
              let keeper = world'.Characters.Values |> Seq.find (fun who -> who.Name = "Salt Keeper")
              Expect.equal keeper.Location (LocationId "salt-mill") "there"
              Expect.notEqual keeper.Attitude Hostile "calm"
              Expect.equal keeper.StatBlock (Some draft.GuardBlock) "the draft's strength"
              Expect.isEmpty (ArcStep.postGuards world' 1) "once"
              Expect.isEmpty (SetPieces.forced there 1) "and the way is not open before they come"
          }

          test "a solved set piece reaches its beat with no beat question" {
              let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
              let won = page 1 [ SetPieceWon(BeatKey "a1", Solved, 1) ]
              let start = page 0 (setupEvents @ SetPieceFixtures.choirEvents world)
              let result = ArcStepTests.step (ArcStepTests.plotter (fun _ -> false) fake) [ start; won ]
              Expect.contains result.Arc (BeatReached(BeatKey "a1", 1)) "reached"
              Expect.isFalse (fake.Asked |> Seq.exists (fst >> (=) "beatcheck")) "not asked"
          }

          test "a beat behind a shut way is never the note's next turn; its place is told with what bars it" {
              let opened = Evolve.fold (Evolve.ofPages [ opening ]) [ BeatOpened(BeatKey "a1", 0) ]
              let note = ArcPrompts.noteLines opened |> String.concat "\n"
              Expect.stringContains note $"in plain sight: {draft.Situation}" "what bars the way"
              Expect.isFalse (note.Contains "NEXT TURN") "not the next turn"

              let pushed = ArcPrompts.noteLines (Evolve.fold opened [ BeatPushed(BeatKey "a1", 0) ])
              Expect.stringContains (String.concat "\n" pushed) "brings them to Salt Mill" "led there"

              for part in draft.Parts do
                  Expect.isFalse (note.Contains part.Note) "never how it works"

              // Another beat at the same place is the aim: what bars the way there is told all the same.
              let shared =
                  { storyArc with
                      Beats =
                          { storyArc.Beats.Head with
                              Key = BeatKey "a0"
                              SetPiece = None }
                          :: storyArc.Beats }

              let other = Evolve.ofPages [ page 0 (setupEvents @ [ ArcDrafted shared; BeatOpened(BeatKey "a0", 0) ]) ]

              Expect.equal (StoryArc.aim other |> Option.map _.Key) (Some(BeatKey "a0")) "the other beat"
              Expect.stringContains (ArcPrompts.noteLines other |> String.concat "\n") draft.Situation "told"
          } ]

[<Tests>]
let tests = testList "set pieces in play (#275)" [ turnTests; draftTests; plotTests ]
