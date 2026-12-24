/// Set pieces in play (#275): the turn's questions with fake odds, what the Resolver is told, the guards' arrival, the
/// choice of a shape and the plot step's part, on the drowned choir.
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

          test "a group check: a failed act beside a good one is asked what it aimed at, and is carried" {
              let lit = Evolve.fold chapel [ lampLit ]
              let good = acts mira "strikes the high bell", [ Unrolled mira ]
              let outcome, asked = playRolls byName lit [ good; failed bram "strikes the low bell" ]
              Expect.contains outcome.Events (PartMet(BeatKey "a1", PartKey "low", bram, 3)) "his bell too"
              Expect.contains outcome.Events (SetPieceWon(BeatKey "a1", Solved, 3)) "open"

              Expect.stringContains
                  outcome.Note
                  $"went against {chapel.Characters[bram].Name}"
                  "the Resolver is told whose"

              Expect.stringContains outcome.Note "never as failed" "and to tell it as done"
              Expect.isFalse (List.contains "trycheck" asked) "no alarm to ask about"

              // Aimed at something else: the bell slips, as before.
              let other, _ = playRolls byName lit [ good; failed bram "climbs the gate" ]
              Expect.isEmpty other.Events "nothing holds"
              Expect.stringContains other.Note "for a moment only" "told so"

              // The lamp has no team: a failed act beside it is not asked about.
              let lamp, asked =
                  playRolls
                      byName
                      chapel
                      [ (acts mira "lights the lamp", [ Unrolled mira ]); failed bram "strikes the low bell" ]

              Expect.equal lamp.Events [ PartMet(BeatKey "a1", PartKey "lamp", mira, 3) ] "the lamp alone"
              Expect.equal asked.Length 4 "her own act's questions only"
          }

          test "a climb that came off and a blow that missed: the bell has not rung, and no alarm is raised" {
              let lit = Evolve.fold chapel [ lampLit ]
              let climb = acts mira "climbs up to the high bell", [ Unrolled mira ]
              let says agent question = byName agent question || agent = "trycheck"

              let outcome, asked =
                  playRolls says lit [ climb; failed mira "strikes the high bell"; failed bram "strikes the low bell" ]

              Expect.isEmpty outcome.Events "neither bell"
              Expect.isFalse (outcome.Note.Contains(effect 1)) "nor for a moment"
              Expect.isFalse (List.contains "trycheck" asked) "nothing asked"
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

// ---------- The choice of a shape ----------

let private place key name bound : CastEntry =
    { Key = CastKey key
      Kind = CastPlace
      Name = name
      Pronouns = None
      Role = "a place"
      Wants = None
      Bound = bound
      Safe = false
      Hub = None }

let private plain =
    let arc = chapel.Arc.Value

    { arc with
        Cast = [ place "k1" "The Beach" (Some(Location world.PartyLocation, 0)); place "k2" "Salt Mill" None ]
        Beats =
            [ { arc.Beats.Head with
                  Needs = [ CastKey "k2" ]
                  SetPiece = None } ] }

let private choice: ArcDraft.Obstacle =
    { Choice = "a1 chapel"
      Setting = "chapel"
      Feature = "saint"
      Guard = "warden" }

/// `suits`: whether a place suits a shape, by the question asked.
let private withFits (suits: string -> bool) (choices: Result<ArcDraft.Obstacle, string> list) (arc: Arc) =
    let prompts = ConcurrentQueue<string>()
    let noted = ConcurrentQueue<string>()
    let allowed = ConcurrentQueue<string list>()

    let writer =
        { (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer with
            Obstacle =
                fun offered prompt _ ->
                    allowed.Enqueue(offered |> List.map SetPieces.choiceKey)
                    let index = min prompts.Count (choices.Length - 1)
                    prompts.Enqueue prompt
                    Task.FromResult choices[index]
            Odds =
                fun _ _ question _ ->
                    QuestionPrompts.yesNoOrders
                    |> List.map (fun order -> Some(Map [ (if suits (question order) then "YES" else "NO"), 1.0 ]))
                    |> Task.FromResult
            Noted = noted.Enqueue }

    let beats, guards =
        (ArcStep.withObstacle None writer world [] 0 arc arc.Beats CancellationToken.None).Result

    beats, guards, List.ofSeq prompts, List.ofSeq noted, List.concat allowed

let private withChoices choices arc =
    let beats, guards, prompts, noted, _ = withFits (fun _ -> true) choices arc
    beats, guards, prompts, noted

let private choiceTests =
    testList
        "the choice of a shape"
        [ test "a good choice is kept; a bad one is asked once more; two bad ones leave the plain act" {
              let kept, guards, prompts, noted = withChoices [ Ok choice ] plain
              Expect.isSome kept.Head.SetPiece "kept"
              Expect.equal (guards.Length, prompts.Length, noted) (1, 1, [ "setPiece drafted" ]) "one call"

              let bad =
                  Ok
                      { choice with
                          Setting = "a mill, long shut" }

              let again, _, prompts, _ = withChoices [ bad; Ok choice ] plain
              Expect.isSome again.Head.SetPiece "the retry passes"
              Expect.equal prompts.Length 2 "two calls"
              Expect.stringContains prompts[1] "the Setting of chapel is one of" "told why"

              for failing in [ bad; Error "no answer" ] do
                  let beats, guards, prompts, noted = withChoices [ failing ] plain
                  Expect.equal (beats, guards, prompts.Length) (plain.Beats, [], 2) "a plain act"
                  Expect.stringStarts noted.Head "setPiece dropped" "noted"
          }

          test "the model chooses only among the shapes that suit the place; with none, nothing is asked of it" {
              let sceneOf key = Shapes.scene (Shapes.tryShape key).Value
              let suits (question: string) = question.Contains(sceneOf "chapel") || question.Contains(sceneOf "thorns")
              let kept, _, _, _, allowed = withFits suits [ Ok choice ] plain
              Expect.isSome kept.Head.SetPiece "kept"
              Expect.equal allowed [ "a1 chapel"; "a1 thorns" ] "the two that suit"

              let beats, guards, prompts, noted, _ = withFits (fun _ -> false) [ Ok choice ] plain
              Expect.equal (beats, guards, prompts) (plain.Beats, [], []) "a plain act, and no call"
              Expect.equal noted [ "setPiece none fits" ] "noted"
          }

          test "at most one a story, and none without a place for it" {
              let _, _, prompts, _ = withChoices [ Ok choice ] chapel.Arc.Value
              Expect.isEmpty prompts "it has one"
              let beat = { plain.Beats.Head with Needs = [] }
              let _, _, prompts, _ = withChoices [ Ok choice ] { plain with Beats = [ beat ] }
              Expect.isEmpty prompts "nowhere to stand"
          }

          test "the prompt shows what each shape needs and never how it is solved" {
              let _, _, prompts, _ = withChoices [ Ok choice ] plain

              for shape in Shapes.all do
                  Expect.stringContains prompts.Head (Shapes.gaps shape) shape.Key

                  for part in shape.Parts do
                      Expect.isFalse (prompts.Head.Contains part.Part.Note) "not how it works"
                      Expect.isFalse (prompts.Head.Contains part.Part.Hint.Lesson) "nor its lesson"
          }

          test "the schema's lists are code's, and an answer in its shape reads" {
              let fits: SetPieces.Fit list =
                  [ for key in [ "chapel"; "quay" ] do
                        ({ Beat = plain.Beats.Head
                           Shape = (Shapes.tryShape key).Value }
                        : SetPieces.Fit) ]

              let text = Schema.arcObstacle fits

              for word in [ "a1 chapel"; "a1 quay"; "temple"; "jetty"; "saint"; "swan"; "warden"; "ferryman" ] do
                  Expect.stringContains text $"\"{word}\"" word

              for word in [ "a1 market"; "alley"; "giant"; "porter" ] do
                  Expect.isFalse (text.Contains $"\"{word}\"") $"{word}: of a shape that does not fit"

              Expect.equal (Json.deserialize<ArcDraft.Obstacle>(Json.serialize choice)) (Ok choice) "round trip"
          } ]

// ---------- The plot step ----------

/// The story's arc with the chosen set piece, its place not in the world yet.
let private storyArc =
    let beats, guards, _, _ = withChoices [ Ok choice ] plain

    { plain with
        Beats = beats
        Cast = plain.Cast @ guards }

let private drawn = storyArc.Beats |> List.pick _.SetPiece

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
              let keeper = world'.Characters.Values |> Seq.find (fun who -> who.Name = "Drowned Warden")
              Expect.equal keeper.Location (LocationId "salt-mill") "there"
              Expect.notEqual keeper.Attitude Hostile "calm"
              Expect.equal keeper.StatBlock (Some drawn.GuardBlock) "the strength of its kind"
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
              let note = ArcPrompts.noteLines opened 1 |> String.concat "\n"
              Expect.stringContains note $"in plain sight: {drawn.Situation}" "what bars the way"
              Expect.isFalse (note.Contains "NEXT TURN") "not the next turn"

              let pushed = ArcPrompts.noteLines (Evolve.fold opened [ BeatPushed(BeatKey "a1", 0) ]) 1
              Expect.stringContains (String.concat "\n" pushed) "brings them to Salt Mill" "led there"

              for part in drawn.Parts do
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
              Expect.stringContains (ArcPrompts.noteLines other 1 |> String.concat "\n") drawn.Situation "told"
          } ]

[<Tests>]
let tests = testList "set pieces in play (#275)" [ turnTests; choiceTests; plotTests ]
