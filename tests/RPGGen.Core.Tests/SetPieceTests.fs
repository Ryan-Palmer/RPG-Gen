/// Set pieces (#254, docs/design/set-pieces.md): what counts as an attempt, the teams' rules, the alarm and the hints, on
/// the two hand-written fixtures.
module RPGGen.Core.Tests.SetPieceTests

open Expecto
open FsCheck
open FsCheck.FSharp
open RPGGen.Core
open RPGGen.Core.Puzzle
open RPGGen.Eval

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private riddle, left, right = PartKey "riddle", PartKey "left", PartKey "right"

/// The knights with the door's part as one that can be played: its key and rules are the same, and it has no answer.
let private playable (piece: SetPiece) =
    { piece with
        Parts = piece.Parts |> List.map (fun part -> { part with Answer = None }) }

let private knights = playable SetPieceFixtures.knights

let private meets who parts : SetPieces.Verdict =
    { By = who
      Meets = parts
      Aims = []
      Tried = false }

let private tried who : SetPieces.Verdict =
    { By = who
      Meets = []
      Aims = []
      Tried = true }

let private idle who : SetPieces.Verdict =
    { By = who
      Meets = []
      Aims = []
      Tried = false }

/// A failed act that aimed at these.
let private aims who parts : SetPieces.Verdict =
    { By = who
      Meets = []
      Aims = parts
      Tried = false }

let private die =
    { Faces = [ 9 ]
      Kept = 9
      Modifier = 0
      Total = 9
      Advantage = Normal }

let private action who kind =
    { Actor = who
      Intent = "acts"
      Kind = kind }

let private check = SkillCheck Performance

/// The set piece after a page's result.
let private after page (piece: SetPiece) (settled: SetPieces.Settled) =
    { piece with
        Raised = piece.Raised + (if settled.Raised then 1 else 0)
        Parts =
            piece.Parts
            |> List.map (fun part ->
                match settled.Met |> List.tryFind (fun (key, _) -> key = part.Key) with
                | Some(_, who) ->
                    { part with
                        Met = Some { By = who; Page = page } }
                | None -> part)
        Won = if settled.Solved then Some(page, Solved) else piece.Won }

let private attemptTests =
    testList
        "attempts"
        [ test "a refusal, a rest and a stranger's act are none; a failed roll is one that cannot meet a part" {
              let rolled success = Checked(mira, check, 15, die, success)

              let played =
                  [ action mira (NoRoll "speaks"), [ Unrolled mira ]
                    action mira (Impossible "no wings"), [ Refused(mira, "no wings") ]
                    action bram (TakeRest ShortRest), [ Unrolled bram ]
                    action (CharacterId "old-tam") (NoRoll "waves"), [ Unrolled(CharacterId "old-tam") ]
                    action mira (Check("dance", check, Medium, Normal, None)), [ rolled true ]
                    action mira (Check("dance", check, Medium, Normal, None)), [ rolled false ] ]

              Expect.equal
                  (SetPieces.attempts [ mira; bram ] played |> List.map _.CameOff)
                  [ true; true; false ]
                  "three attempts, the last one failed"
          }

          test "a spell comes off unless everyone it aims at saves against it" {
              let cast = action mira (Cast(SpellId "charm-person", []))
              let save success = Checked(CharacterId "old-tam", SavingThrow Wisdom, 13, die, success)
              let cameOff rolls = (SetPieces.attempts [ mira ] [ cast, rolls ]).Head.CameOff
              Expect.isFalse (cameOff [ save true ]) "saved"
              Expect.isTrue (cameOff [ save false ]) "failed the save"
              Expect.isTrue (cameOff [ save true; save false ]) "one of two failed"
          } ]

let private settleTests =
    testList
        "settle"
        [ test "the riddle holds on its own page; the knights only together, by two members" {
              let first = SetPieces.settle 2 knights [ meets mira [ riddle ] ]
              Expect.equal first.Met [ riddle, mira ] "the riddle is met"
              Expect.isFalse first.Solved "the knights still watch"
              let answered = after 4 knights first

              let one = SetPieces.settle 2 answered [ meets mira [ left ] ]
              Expect.isEmpty one.Met "one knight alone does not hold"
              Expect.equal one.Slipped [ left ] "it looks back"
              Expect.isFalse one.Raised "a slip is not a wrong try"

              let alone = SetPieces.settle 2 answered [ meets mira [ left; right ] ]
              Expect.isEmpty alone.Met "one member cannot do both"

              let both = SetPieces.settle 2 answered [ meets mira [ left ]; meets bram [ right ] ]
              Expect.equal both.Met [ left, mira; right, bram ] "both at once, by two"
              Expect.isTrue both.Solved "the way opens"
          }

          test "code finds the sharing that works when a member met both" {
              let both = SetPieces.settle 2 knights [ meets mira [ left; right ]; meets bram [ left ] ]
              Expect.equal both.Met [ left, bram; right, mira ] "Mira is credited with the right knight"
          }

          test "a group check: one good act carries the other member's failed one, and only in a team that acts at once" {
              let carried = SetPieces.settle 2 knights [ meets mira [ left ]; aims bram [ right ] ]
              Expect.equal carried.Met [ left, mira; right, bram ] "both hold"
              Expect.equal carried.Carried [ right ] "his was carried"
              Expect.isEmpty carried.Slipped "nothing slips"

              let nothing what (verdicts: SetPieces.Verdict list) =
                  Expect.isEmpty (SetPieces.settle 2 knights verdicts).Met what

              nothing "two failed acts" [ aims mira [ left ]; aims bram [ right ] ]
              nothing "one member's act for both" [ meets mira [ left ]; aims mira [ right ] ]
              nothing "his act aimed at the same part" [ meets mira [ left ]; aims bram [ left ] ]
              nothing "a part with no team" [ aims mira [ riddle ] ]

              Expect.equal
                  (SetPieces.settle
                      2
                      knights
                      [ aims bram [ left ]; meets mira [ right ]; meets (CharacterId "y") [ left ] ])
                      .Carried
                  []
                  "a good act comes before a failed one"

              Expect.equal (SetPieces.carriable knights [ left ]) [ right ] "asked about the other knight only"
              Expect.isEmpty (SetPieces.carriable knights [ riddle ]) "the riddle has no team"
          }

          test
              "a member's last act aimed at a part decides it: a climb that came off does not ring the bell the blow missed" {
              let act who cameOff : SetPieces.Attempt =
                  { Action = action who (NoRoll "acts")
                    CameOff = cameOff }

              let judge acts =
                  SetPieces.verdicts (acts |> List.map (fun (who, cameOff, parts) -> act who cameOff, parts, false))

              let climb = mira, true, [ left ]
              let miss = mira, false, [ left ]
              let settled acts = (SetPieces.settle 2 knights (judge acts)).Met

              Expect.equal (judge [ climb; miss ]) [ idle mira; aims mira [ left ] ] "missed"
              Expect.equal (judge [ miss; climb ]) [ idle mira; meets mira [ left ] ] "a second try that came off"
              Expect.isEmpty (settled [ climb; miss; bram, false, [ right ] ]) "two blows, both missed"
              Expect.equal (settled [ climb; miss; bram, true, [ right ] ]).Length 2 "his carries hers"

              Expect.equal
                  (judge [ climb; bram, false, [ left ] ])
                  [ meets mira [ left ]; aims bram [ left ] ]
                  "her own acts only"
          }

          test "with one member alive the different-members rule lapses, the same page does not" {
              let both = SetPieces.settle 1 knights [ meets mira [ left; right ] ]
              Expect.equal both.Met [ left, mira; right, mira ] "she may do both"
              Expect.isEmpty (SetPieces.settle 1 knights [ meets mira [ left ] ]).Met "but on one page"
          }

          test "wrong tries raise the alarm one step a page and wake the guards on the last" {
              let page = SetPieces.settle 2 knights [ tried mira; tried bram ]
              Expect.isTrue page.Raised "raised"
              Expect.isFalse (SetPieces.settle 2 knights [ idle mira ]).Raised "looking costs nothing"
              let beside = SetPieces.settle 2 knights [ meets mira [ left ]; tried bram ]
              Expect.isFalse beside.Raised "nor does a try beside an act that meets a part, though it slips"

              let pieces =
                  List.scan
                      (fun piece page -> after page piece (SetPieces.settle 2 piece [ tried mira ]))
                      knights
                      [ 1..6 ]

              Expect.equal (pieces |> List.map _.Raised) [ 0; 1; 2; 3; 4; 4; 4 ] "one a page, then no more"
              Expect.isTrue (SetPieces.settle 2 pieces[3] [ tried mira ]).Woke "the fourth wakes them"
              Expect.isTrue (SetPieces.woken pieces[4]) "awake"

              let late = SetPieces.settle 2 pieces[4] [ meets mira [ riddle ] ]
              Expect.isEmpty late.Met "nothing is judged once they are awake"
          } ]

/// Random answers for three members over the knights with some state already.
let private pages =
    gen {
        let members = [ mira; bram; CharacterId "ysolde" ]
        let someParts = Gen.subListOf [ riddle; left; right ]

        let! verdicts =
            members
            |> List.map (fun who ->
                gen {
                    let! parts = someParts
                    let! wasTried = Gen.elements [ true; false ]
                    let! cameOff = Gen.frequency [ 2, Gen.constant true; 1, Gen.constant false ]

                    return
                        ({ By = who
                           Meets = if cameOff then parts else []
                           Aims = if cameOff then [] else parts
                           Tried = cameOff && parts.IsEmpty && wasTried }
                        : SetPieces.Verdict)
                })
            |> Gen.collectToList id

        return verdicts
    }

let private story = Gen.listOfLength 6 pages

let private propertyTests =
    testList
        "properties"
        [ testCase
              "over random stories the teams hold, marks are never lost and the alarm is one step a page"
              (fun () ->
                  Prop.forAll (Arb.fromGen (Gen.zip (Gen.elements [ 1; 2; 3 ]) story)) (fun (living, verdicts) ->
                      verdicts
                      |> List.indexed
                      |> List.fold
                          (fun (piece, sound) (page, answers) ->
                              let settled = SetPieces.settle living piece answers
                              let next = after page piece settled
                              let part key = next.Parts |> List.find (fun part -> part.Key = key)

                              let together =
                                  (part left).Met |> Option.map _.Page = ((part right).Met |> Option.map _.Page)

                              let different =
                                  living < 2
                                  || (part left).Met.IsNone
                                  || (part left).Met |> Option.map _.By <> ((part right).Met |> Option.map _.By)

                              let kept =
                                  List.zip piece.Parts next.Parts
                                  |> List.forall (fun (old, now) -> old.Met.IsNone || old.Met = now.Met)

                              let earned =
                                  settled.Met
                                  |> List.forall (fun (key, who) ->
                                      answers
                                      |> List.exists (fun answer ->
                                          answer.By = who
                                          && List.contains
                                              key
                                              (if List.contains key settled.Carried then
                                                   answer.Aims
                                               else
                                                   answer.Meets)))
                                  && 2 * settled.Carried.Length <= settled.Met.Length

                              let step = next.Raised - piece.Raised

                              let still = SetPieces.playable piece || next = piece

                              next,
                              sound && together && different && kept && earned && still && (step = 0 || step = 1))
                          (knights, true)
                      |> snd)
                  |> Check.QuickThrowOnFailure)

          testCase "no larger legal sharing is missed: two members who met both always win both knights" (fun () ->
              Prop.forAll (Arb.fromGen pages) (fun answers ->
                  let met key who =
                      answers |> List.exists (fun answer -> answer.By = who && List.contains key answer.Meets)

                  let aimed key who =
                      answers |> List.exists (fun answer -> answer.By = who && List.contains key answer.Aims)

                  let members = answers |> List.map _.By

                  let possible =
                      List.allPairs members members
                      |> List.exists (fun (first, second) ->
                          first <> second
                          && (met left first && (met right second || aimed right second)
                              || aimed left first && met right second))

                  let marked = SetPieces.settle 3 knights answers |> _.Met |> List.map fst
                  List.contains left marked = possible && List.contains right marked = possible)
              |> Check.QuickThrowOnFailure) ]

let private problemTests =
    testList
        "problems"
        [ test "the choir and the knights without the riddle pass; each rule refuses" {
              Expect.isEmpty (SetPieces.problems 2 knights) "the knights"
              Expect.isEmpty (SetPieces.problems 2 SetPieceFixtures.choir) "the choir"

              let refused what piece = Expect.isNonEmpty (SetPieces.problems 2 piece) what
              Expect.isNonEmpty (SetPieces.problems 1 knights) "a party of one"
              refused "no guards" { knights with Guards = [] }
              refused "a short alarm" { knights with Alarm = [ "they wake" ] }
              refused "no parts" { knights with Parts = [] }

              // Two teams of different members over one part can lock: who met it may be the only one left for the other.
              let apart keys = DifferentMembers(List.map PartKey keys)

              Expect.equal
                  (SetPieces.problems
                      3
                      { knights with
                          Teams = [ apart [ "riddle"; "left" ]; apart [ "left"; "right" ] ] })
                  [ "a part is in two teams of different members" ]
                  "overlapping teams"

              refused
                  "an unknown part"
                  { knights with
                      Teams = [ SamePage [ left; PartKey "door" ] ] }

              Expect.equal
                  (SetPieces.problems 2 SetPieceFixtures.knights)
                  [ "riddle is met by giving an answer, which the question cannot judge" ]
                  "a riddle, and nothing else"
          } ]

let private hintTests =
    testList
        "hints"
        [ test "one hint at a time, for the first unmet part, and the next once it is earned" {
              let hall = LocationId "hall"
              let first = SetPieces.withHint hall knights DmNotebook.Empty
              Expect.equal (first.Secrets |> List.map _.Truth) [ knights.Parts[0].Hint.Lesson ] "the riddle's"
              Expect.equal first.Secrets.Head.Clues.Head.Site (AtPlace hall) "found in the hall"
              Expect.equal (SetPieces.withHint hall knights first) first "no second while one is open"

              let earned =
                  { first with
                      Secrets = first.Secrets |> List.map (fun secret -> { secret with EarnedOn = Some 5 }) }

              let second = SetPieces.withHint hall knights earned

              Expect.equal
                  (second.Secrets |> List.last |> _.Truth)
                  knights.Parts[1].Hint.Lesson
                  "then the left knight's"
          } ]

// ---------- In the story ----------

/// The hall as the fixture has it, riddle and all.
let private riddled = SetPieceFixtures.atKnights Fixture.world

let private hall =
    let arc = riddled.Arc.Value

    { riddled with
        Arc =
            Some
                { arc with
                    Beats =
                        arc.Beats
                        |> List.map (fun beat ->
                            { beat with
                                SetPiece = beat.SetPiece |> Option.map playable }) } }

let private guards = [ CharacterId "left-knight"; CharacterId "right-knight" ]

let private blank: Page =
    { Number = 0
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Setting = None
      Plotted = None
      Arced = None
      Interpreted = None
      Counter = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

/// The opening page: everything that makes the hall's world.
let private opened =
    { blank with
        Events =
            Fixture.setupEvents
            @ [ LocationCreated hall.Locations[hall.PartyLocation]
                PartyMoved(hall.PartyLocation, hall.Party)
                yield! guards |> List.map (fun id -> CharacterCreated hall.Characters[id])
                ArcDrafted hall.Arc.Value ] }

/// The story with one more turn page of these answers, and the notebook after it. `found`: every clue on offer is found.
let private turn (found: bool) (pages: Page list, _: DmNotebook) (verdicts: SetPieces.Verdict list) =
    let number = pages.Length
    let world = Evolve.ofPages pages

    let page =
        { blank with
            Number = number
            Events =
                match SetPieces.play world number verdicts with
                | Some(_, events, _) -> events
                | None -> [] }

    let answers =
        { Notebook.noAnswers with
            Found = if found then Notebook.cluesOnOffer world number |> List.map fst else [] }

    let after = Notebook.advance (pages @ [ page ]) answers |> SetPieces.hinted (pages @ [ page ])
    pages @ [ { page with Plotted = Some after } ], after

let private play found = List.fold (turn found) ([ opened ], DmNotebook.Empty)

let private piece (pages: Page list) = (Evolve.ofPages pages).Arc.Value.Beats.Head.SetPiece.Value

let private storyTests =
    testList
        "in the story"
        [ test "the party faces the set piece only while it stands there with the way shut" {
              Expect.isSome (SetPieces.here hall) "in the hall"
              Expect.isNone (SetPieces.here Fixture.world) "no arc"
              let away = Evolve.fold hall [ PartyMoved(LocationId "cliff-foot", hall.Party) ]
              Expect.isNone (SetPieces.here away) "back on the beach"
              let won = Evolve.fold hall [ SetPieceWon(BeatKey "a1", Solved, 3) ]
              Expect.isNone (SetPieces.here won) "the way is open"
          }

          test "a set piece with a riddle is never faced: nothing is played, forced or hinted" {
              Expect.isNone (SetPieces.here riddled) "not faced"
              Expect.isNone (SetPieces.play riddled 1 [ meets mira [ riddle ]; tried bram ]) "no part, no alarm"
              let fallen = Evolve.fold riddled (guards |> List.map (fun id -> LifeChanged(id, Dead)))
              Expect.isEmpty (SetPieces.forced fallen 1) "not forced"

              let page number events =
                  { blank with
                      Number = number
                      Events = events }

              let start =
                  { opened with
                      Events =
                          opened.Events
                          |> List.map (fun event -> if event.IsArcDrafted then ArcDrafted riddled.Arc.Value else event) }

              let pages = start :: [ for number in 1..4 -> page number [] ]
              Expect.equal (SetPieces.hinted pages DmNotebook.Empty) DmNotebook.Empty "no hint"
          }

          test "a solved story: the riddle, a slip, then both knights" {
              let pages, _ =
                  play
                      false
                      [ [ meets mira [ riddle ] ]
                        [ meets bram [ left ] ]
                        [ meets bram [ left ]; meets mira [ right ] ] ]

              Expect.equal (piece pages).Won (Some(3, Solved)) "won on page 3"

              Expect.equal
                  ((piece pages).Parts |> List.map _.Met)
                  [ Some { By = mira; Page = 1 }; Some { By = bram; Page = 3 }; Some { By = mira; Page = 3 } ]
                  "who met what, and when"
          }

          test "a party that only guesses has a clue on offer from the page after its first wrong try" {
              let pages, _ = play false (List.replicate 4 [ tried mira ])
              Expect.isTrue (SetPieces.woken (piece pages)) "awake after four"

              // The world before each page, as the Resolver is shown it.
              let offered =
                  [ 1..4 ]
                  |> List.filter (fun number ->
                      not (Notebook.cluesOnOffer (Evolve.ofPages (List.truncate number pages)) number).IsEmpty)

              Expect.equal offered [ 2; 3; 4 ] "so on two pages or more with the shortest alarm"
          }

          test "a wrong try, then looking about: the lesson is earned and the alarm stands still" {
              let pages, notebook = play true [ [ tried mira ]; [ idle mira ]; [ idle bram ]; [ idle mira ] ]
              Expect.equal (piece pages).Raised 1 "one step only"
              Expect.equal notebook.Secrets.Head.EarnedOn (Some 4) "found on 2, rest on 3, found on 4"
          }

          test "two pages with no part met bring a hint; a met part starts the count again" {
              let hints verdicts = (play false verdicts |> snd).Secrets.Length
              Expect.equal (hints [ [ idle mira ] ]) 0 "one page"
              Expect.equal (hints [ [ idle mira ]; [ idle mira ] ]) 1 "two"
              Expect.equal (hints [ [ idle mira ]; [ meets mira [ riddle ] ]; [ idle mira ] ]) 0 "a part between"
          }

          test "the last alarm step turns the guards hostile and starts their fight" {
              let pages, _ = play false (List.replicate 3 [ tried mira ])
              let world = Evolve.ofPages pages
              let _, events, fight = (SetPieces.play world 4 [ tried bram ]).Value
              Expect.equal fight [ StartFight(guards, false, "The knights wake and attack.") ] "the fight"
              let awake = Evolve.fold world events
              let began, _ = Combat.ambush 7UL 4 awake fight
              Expect.exists began _.IsFightBegan "Combat takes it"
              Expect.isEmpty (SetPieces.forced awake 4) "and the way stays shut"
          }

          test "no danger strikes on the page where the guards wake, so one fight holds one group (#286)" {
              // The chapel's one guard is under a danger's XP limit, so only being the story's own rules out the strike.
              let shape = (Shapes.tryShape "chapel").Value
              let chapel = Evolve.fold Fixture.world (SetPieceFixtures.shapeEvents shape Fixture.world)
              let _, piece = (SetPieces.here chapel).Value

              let wolf =
                  [ CharacterMoved(CharacterId "wolf", chapel.PartyLocation)
                    AttitudeChanged(CharacterId "wolf", Hostile) ]

              let striking =
                  { chapel.Notebook with
                      Danger =
                          Some
                              { Foe = CharacterId "wolf"
                                Stage = DangerStage.Striking(1, 0) } }

              let opening =
                  { NotebookTests.blank with
                      Events = Fixture.setupEvents @ SetPieceFixtures.shapeEvents shape Fixture.world @ wolf }

              let pages =
                  [ opening
                    { NotebookTests.blank with Number = 1 }
                    { NotebookTests.blank with
                        Number = 2
                        Plotted = Some striking } ]

              let now = Evolve.ofPages pages
              Expect.isTrue (Dangers.strikes pages now []) "the wolf would strike on page 3"
              Expect.isNonEmpty (Dangers.attack now []) "and start its fight"

              let guards = SetPieces.present now piece |> List.map _.Id
              Expect.isNonEmpty guards "the guard is there"
              let awake = Evolve.fold now [ for guard in guards -> AttitudeChanged(guard, Hostile) ]
              Expect.isFalse (Dangers.strikes pages awake []) "not beside the guards who woke"
              Expect.isEmpty (Dangers.attack awake []) "nor as the page closes"
          }

          test "the way is forced only when no guard stands" {
              let fate events = SetPieces.forced (Evolve.fold hall events) 5
              let dead = guards |> List.map (fun id -> LifeChanged(id, Dead))
              Expect.isEmpty (fate []) "calm knights still stand"
              Expect.isEmpty (fate [ dead.Head ]) "one is left"
              Expect.equal (fate dead) [ SetPieceWon(BeatKey "a1", Forced, 5) ] "both dead"

              let awake =
                  List.replicate 4 (AlarmRaised(BeatKey "a1", 4))
                  @ (guards |> List.map (fun id -> AttitudeChanged(id, Hostile)))

              let gone = CharacterMoved(guards.Head, LocationId "cliff-foot")
              Expect.isEmpty (fate awake) "awake and hostile"
              Expect.isEmpty (fate (awake @ [ gone ])) "one fled, one stands"

              Expect.isNonEmpty
                  (fate (awake @ [ gone; AttitudeChanged(guards[1], Indifferent) ]))
                  "one fled, one yielded"
          }

          test "guards who are not there: nobody wakes, the last step waits, and the way is not forced" {
              let pages, _ = play false (List.replicate 3 [ tried mira ])
              let away who = CharacterMoved(who, LocationId "cliff-foot")
              let empty = Evolve.fold (Evolve.ofPages pages) (List.map away guards)
              let settled, events, fight = (SetPieces.play empty 4 [ tried bram ]).Value
              Expect.isFalse (settled.Raised || settled.Woke) "the last step waits"
              Expect.isEmpty events "nothing happens"
              Expect.isEmpty fight "no fight"
              Expect.isEmpty (SetPieces.forced empty 4) "and the way is no more open"

              let one = Evolve.fold (Evolve.ofPages pages) [ away guards.Head ]
              let _, _, fight = (SetPieces.play one 4 [ tried bram ]).Value

              Expect.equal
                  fight
                  [ StartFight([ guards[1] ], false, "The knights wake and attack.") ]
                  "only who is there"
          }

          test "a guard killed elsewhere does not lose the beat: guards are never among its needs" {
              let dead = Evolve.fold hall [ LifeChanged(guards.Head, Dead) ]
              Expect.isSome (StoryArc.facing dead) "still faced"
              Expect.isEmpty (StoryArc.lost dead) "not lost"
          }

          test "a guard whose place in the cast is not filled yet does not open the way" {
              let arc = hall.Arc.Value

              let unmade =
                  { hall with
                      Arc =
                          Some
                              { arc with
                                  Cast =
                                      arc.Cast
                                      |> List.map (fun entry ->
                                          if entry.Kind = CastPerson then { entry with Bound = None } else entry) } }

              Expect.isEmpty (SetPieces.forced unmade 1) "not open"
          }

          test "a met part and an opened way are the story moving" {
              let drift event =
                  let start =
                      { opened with
                          Events = opened.Events @ [ PlaceJudged(hall.PartyLocation, false) ] }

                  StoryArc.drift
                      [ start
                        { blank with Number = 1 }
                        { blank with
                            Number = 2
                            Events = [ event ] } ]

              Expect.equal (drift (PartMet(BeatKey "a1", left, mira, 2))) 0 "a part"
              Expect.equal (drift (SetPieceWon(BeatKey "a1", Solved, 2))) 0 "the way"
              Expect.equal (drift (AlarmRaised(BeatKey "a1", 2))) 2 "an alarm is not"
          }

          test "until the way opens the beat is not the next turn; once it does, it is, while the party is there" {
              let next events = StoryArc.nextTurn (Evolve.fold hall events) |> Option.map _.Key
              let opened = BeatOpened(BeatKey "a1", 1)
              Expect.isNone (next [ opened ]) "shut"
              Expect.equal (next [ SetPieceWon(BeatKey "a1", Forced, 2) ]) (Some(BeatKey "a1")) "forced"
              let away = PartyMoved(LocationId "cliff-foot", hall.Party)
              Expect.isNone (next [ SetPieceWon(BeatKey "a1", Forced, 2); away ]) "and the party left"
          }

          test "a pushed set piece: the story leads there, and goes round it after driftAfter pages elsewhere" {
              let away = PartyMoved(LocationId "cliff-foot", hall.Party)

              let start =
                  { opened with
                      Events = opened.Events @ [ away; PlaceJudged(LocationId "cliff-foot", false) ]
                      Arced = Some [ BeatOpened(BeatKey "a1", 0); BeatPushed(BeatKey "a1", 0) ] }

              let story turns = start :: [ for number in 1..turns -> { blank with Number = number } ]

              let led =
                  StoryArc.leadTo (Evolve.ofPages (story 1)) |> Option.map (fun (beat, place) -> beat.Key, place.Key)

              Expect.equal led (Some(BeatKey "a1", CastKey "s1")) "to its place"
              Expect.isNone (StoryArc.leftBehind (story (StoryArc.driftAfter - 1))) "not yet"

              Expect.equal
                  (StoryArc.leftBehind (story StoryArc.driftAfter) |> Option.map _.Key)
                  (Some(BeatKey "a1"))
                  "left behind"

              let there = Evolve.fold hall [ BeatPushed(BeatKey "a1", 0) ]
              Expect.isNone (StoryArc.leadTo there) "nobody is led to where they stand"
          }

          test "a death lapses the different-members rule in play" {
              let widowed = Evolve.fold hall [ LifeChanged(bram, Dead) ]
              let settled, _, _ = (SetPieces.play widowed 2 [ meets mira [ left; right ] ]).Value
              Expect.equal settled.Met.Length 2 "Mira may fool both"
          } ]

// ---------- Hand-made shapes (section 13) ----------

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

let private cast =
    [ place "k1" "Cliff Foot" (Some(Location(LocationId "cliff-foot"), 0))
      place "k2" "Salt Mill" None ]

let private beatAt key turn needs : Beat =
    { hall.Arc.Value.Beats.Head with
        Key = BeatKey key
        Turn = turn
        Needs = needs |> List.map CastKey
        SetPiece = None }

let private beats =
    [ beatAt "a1" true [ "k2" ]
      beatAt "a2" false [ "k2" ]
      beatAt "a3" false [ "k1" ]
      beatAt "a4" false [] ]

let private choice: ArcDraft.Obstacle =
    { Choice = "a2 chapel"
      Setting = "temple"
      Feature = "king"
      Guard = "warden" }

/// Every shape that the party may have, at the one beat with a place for it.
let private fits (world: World) : SetPieces.Fit list =
    [ for beat in SetPieces.sites cast beats do
          for shape in SetPieces.shapesFor world do
              ({ Beat = beat; Shape = shape }: SetPieces.Fit) ]

let private made world choice = SetPieces.ofDraft world 0 cast beats (fits world) choice

/// The shape with its usual nouns.
let private usual (shape: Shapes.Shape) = Shapes.dress shape shape.Usual (CastKey "s2") "skeleton"

let private textsOf (piece: SetPiece) =
    [ piece.Situation
      yield! piece.Alarm
      for part in piece.Parts do
          yield! [ part.Effect; part.Note; part.Hint.Lesson ]
          yield! part.Hint.Clues ]

/// The set piece after `living` members met its parts in this order: one part a page, or a whole team's on one page, shared
/// out among them.
let private solve (living: int) (piece: SetPiece) (order: PartKey list) =
    let members = [ mira; bram; CharacterId "ysolde" ] |> List.truncate living

    let pages =
        order
        |> List.groupBy (fun key ->
            piece.Teams
            |> List.tryPick (fun team ->
                match team with
                | SamePage keys when List.contains key keys -> Some keys
                | _ -> None)
            |> Option.defaultValue [ key ])
        |> List.map snd

    pages
    |> List.indexed
    |> List.fold
        (fun piece (index, keys) ->
            let verdicts =
                keys
                |> List.mapi (fun turn key -> meets members[turn % living] [ key ])
                |> List.groupBy _.By
                |> List.map (fun (who, verdicts) -> meets who (verdicts |> List.collect _.Meets))

            after (index + 1) piece (SetPieces.settle living piece verdicts))
        piece

let private shapeTests =
    testList
        "shapes"
        [ test "an obstacle stands only at a node beat with one place, one the party has not come to" {
              Expect.equal (SetPieces.sites cast beats |> List.map _.Key) [ BeatKey "a2" ] "only a2"
          }

          test "every shape is whole: sound rules, no gap left, texts of a length, its keys its own" {
              Expect.isGreaterThanOrEqual Shapes.all.Length 3 "three at least"
              Expect.equal (Shapes.all |> List.distinctBy _.Key).Length Shapes.all.Length "one key each"

              for shape in Shapes.all do
                  let piece = usual shape
                  Expect.isEmpty (SetPieces.problems 2 piece) shape.Key

                  for text in
                      textsOf piece @ [ fst (Shapes.guardOf shape shape.Usual); snd (Shapes.guardOf shape shape.Usual) ] do
                      Expect.isFalse (text.Contains '{' || text.Contains '}') $"{shape.Key}: a gap left in '{text}'"

                  for part in piece.Parts do
                      Expect.isFalse
                          (part.Effect.EndsWith '.')
                          $"{shape.Key}: '{part.Effect}' is read inside a question"

                      for line in part.Hint.Lesson :: part.Hint.Clues do
                          Expect.isLessThanOrEqual line.Length Notebook.maxLine $"{shape.Key}: a notebook line"
          }

          test "the listed nouns: small letters, no two of a shape the same, and every hint fits its notebook line" {
              for shape in Shapes.all do
                  let guards = shape.Guards |> List.map _.Noun
                  let nouns = shape.Settings @ shape.Features @ guards
                  Expect.equal (List.distinct nouns) nouns $"{shape.Key}: each once"
                  Expect.contains shape.Settings shape.Usual.Setting $"{shape.Key}: the usual setting"

                  for noun in nouns do
                      Expect.isTrue
                          (noun <> "" && noun |> Seq.forall (fun letter -> System.Char.IsLower letter || letter = ' '))
                          $"{shape.Key}: '{noun}'"

                  let longest = List.maxBy String.length

                  let nouns: Shapes.Nouns =
                      { Setting = longest shape.Settings
                        Feature = longest shape.Features
                        Guard = longest guards }

                  for part in (Shapes.dress shape nouns (CastKey "s2") "skeleton").Parts do
                      for line in part.Hint.Lesson :: part.Hint.Clues do
                          Expect.isLessThanOrEqual line.Length Notebook.maxLine $"{shape.Key}: {line}"
          }

          test "every part has two sound ways or more, one that needs nothing from a pack and one that is no blow" {
              for shape in Shapes.all do
                  for part in shape.Parts do
                      let (PartKey key) = part.Part.Key
                      let name = $"{shape.Key}, {key}"
                      Expect.isGreaterThanOrEqual (part.Ways |> List.distinctBy _.Deed).Length 2 name
                      Expect.exists part.Ways (_.Deed.IsStrike >> not) $"{name}: no blow"
                      // The chapel's lamp takes a flame, which nothing there gives.
                      if name <> "chapel, lamp" then
                          Expect.exists part.Ways _.Needs.IsEmpty $"{name}: bare hands"
          }

          test "every shape offered is solved by a party of one, two or three, in any order of its parts" {
              for living in 1..3 do
                  for shape in Shapes.all |> List.filter (usual >> SetPieces.problems living >> List.isEmpty) do
                      let keys = shape.Parts |> List.map _.Part.Key

                      for order in [ keys; List.rev keys ] do
                          let solved = solve living (usual shape) order
                          Expect.isSome solved.Won $"{shape.Key} with {living}, {order}"
                          Expect.equal solved.Raised 0 "no alarm on the way"
          }

          test "one bad roll never undoes a good page: a part once met holds, and a team carries it" {
              for shape in Shapes.all do
                  let piece = usual shape

                  for part in piece.Parts do
                      let mates = SetPieces.carriable piece [ part.Key ]
                      let page = SetPieces.settle 2 piece [ meets mira [ part.Key ]; aims bram mates ]
                      Expect.contains (page.Met |> List.map fst) part.Key $"{shape.Key}, {part.Key}"
                      Expect.isFalse page.Raised "no alarm"
          }

          test
              "a choice becomes its beat's set piece in its own nouns, with its guard in the cast and never in the needs" {
              let after, guards = Expect.wantOk (made Fixture.world choice) "kept"
              let beat = after |> List.find (fun beat -> beat.Key = BeatKey "a2")
              let piece = beat.SetPiece.Value
              Expect.equal beat.Needs [ CastKey "k2" ] "the needs stand"
              Expect.equal (guards |> List.map _.Name) [ "Drowned Warden" ] "the guard"
              Expect.equal piece.Guards (guards |> List.map _.Key) "guards it"
              Expect.equal piece.Shape (Some "chapel") "its shape is kept"
              Expect.stringStarts piece.Situation "The temple stands" "the setting"
              Expect.equal piece.Parts.Head.Effect "the king's lamp is burning" "the feature"
              Expect.equal (after |> List.filter _.SetPiece.IsSome |> List.length) 1 "one"
          }

          test
              "every written guard is a noun of its own that reads, with a stat block for a party of one of the first level" {
              let alone =
                  { Fixture.world with
                      Party = [ mira ]
                      Characters =
                          Map
                              [ mira,
                                { Fixture.world.Characters[mira] with
                                    Level = 1 } ] }

              for shape in Shapes.all do
                  let nouns = shape.Guards |> List.map _.Noun
                  Expect.isGreaterThanOrEqual nouns.Length 4 shape.Key
                  Expect.contains nouns shape.Usual.Guard $"{shape.Key}: the usual one"

                  Expect.isFalse
                      (shape.Guards |> List.exists (fun guard -> guard.Pronouns = Pronouns.They))
                      $"{shape.Key}: she, he or it, for the verbs"

                  for guard in shape.Guards do
                      Expect.isSome (SetPieces.blockFor alone guard.Kind) $"{shape.Key}: {guard.Noun}"
          }

          test "a faulty choice is refused with a line for the retry" {
              let refused (what: string) (words: string) choice =
                  let problems = Expect.wantError (made Fixture.world choice) what
                  Expect.isTrue (problems |> List.exists _.Contains(words)) $"{what}: %A{problems}"

              refused "another beat" "no choice 'a3 chapel'" { choice with Choice = "a3 chapel" }
              refused "no such shape" "no choice 'a2 nope'" { choice with Choice = "a2 nope" }
              refused "another shape's guard" "the Guard of chapel is one of" { choice with Guard = "wolf" }
              refused "another shape's setting" "the Setting of chapel is one of" { choice with Setting = "forest" }
              refused "a noun of its own" "the Feature of chapel is one of" { choice with Feature = "the Abbot" }

              let named name =
                  { Fixture.world with
                      Characters =
                          Fixture.world.Characters
                          |> Map.map (fun id who -> if id = mira then who else { who with Name = name }) }

              Expect.wantError (made (named "Drowned Warden") choice) "somebody there already"
              |> List.exists _.Contains("is already in the story")
              |> Expect.isTrue
              <| "said so"
          }

          test "a shape used is not offered again, in this story or the next; when all are used, the one longest ago" {
              let keys = Shapes.all |> List.map _.Key
              let offered (world: World) = SetPieces.shapesFor world |> List.map _.Key
              let party = Fixture.world
              Expect.equal (offered party) keys "all to begin with"

              Expect.equal
                  (offered { party with Shapes = [ keys[1] ] })
                  (List.except [ keys[1] ] keys)
                  "an earlier book's"

              Expect.equal (offered { party with Shapes = List.rev keys }) [ List.last keys ] "used longest ago"

              Expect.equal
                  (offered
                      { party with
                          Shapes = keys @ [ keys[0] ] })
                  [ keys[1] ]
                  "by its last use"

              let after, guards = Expect.wantOk (made party choice) "kept"

              let arc =
                  { hall.Arc.Value with
                      Beats = after
                      Cast = cast @ guards }

              Expect.equal
                  (offered (Evolve.fold party [ ArcDrafted arc ]))
                  (List.except [ "chapel" ] keys)
                  "this story's own"
          }

          test "a party of one is never offered a shape that takes two people" {
              let alone = { Fixture.world with Party = [ mira ] }

              let offered = SetPieces.shapesFor alone
              Expect.isNonEmpty offered "it has one"
              Expect.isTrue (offered |> List.forall _.Teams.IsEmpty) "with no team"
          }

          test "the reviser may add routes to a beat with an obstacle and change nothing else of it" {
              let after, guards = Expect.wantOk (made Fixture.world choice) "kept"

              let world =
                  Evolve.fold
                      Fixture.world
                      [ ArcDrafted
                            { hall.Arc.Value with
                                Beats = after
                                Cast = cast @ guards } ]

              let refusal edit = StoryArc.refusal world (Drift 1) edit
              let a2 = BeatKey "a2"
              Expect.isSome (refusal (RewordBeat(a2, "Something else."))) "its words"
              Expect.isSome (refusal (MakeTurn a2)) "its turn"
              Expect.isNone (refusal (AddRoute(a2, { Text = "a rumour"; Via = None }))) "a route"
          } ]

[<Tests>]
let tests =
    testList "set pieces" [ attemptTests; settleTests; propertyTests; problemTests; hintTests; storyTests; shapeTests ]
