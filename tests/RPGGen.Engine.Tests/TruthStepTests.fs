/// #507: a truth the party has earned is told when they ask for it. The question with fake odds, the roll it takes away,
/// the note, and the lore that may not give it away.
module RPGGen.Engine.Tests.TruthStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private secret truth earned told =
    { notebook.Secrets.Head with
        Truth = truth
        EarnedOn = earned
        ToldOn = told }

let private holding secrets = withNotebook { notebook with Secrets = secrets }

/// Each truth's share of YES; the questions put, in order.
let private askWith (actions: PlannedAction list) (world: World) (said: string) (share: string -> float) =
    let questions = System.Collections.Concurrent.ConcurrentQueue<string>()

    let odds _ _ (question: string) _ (_: CancellationToken) =
        questions.Enqueue question
        let yes = share question
        Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "askedforcheck")

    let asked, _ =
        (TruthStep.ask odds world (pages 3) None actions said CancellationToken.None).GetAwaiter().GetResult()

    asked, questions.Count

let private ask = askWith []

let private check skill against = Check("why", SkillCheck skill, Medium, Normal, against |> Option.map ObstacleId)

let private act kind : PlannedAction =
    { Actor = mira
      Intent = "act"
      Kind = kind }

let private die: D20 =
    { Faces = [ 12 ]
      Kept = 12
      Modifier = 0
      Total = 12
      Advantage = Normal }

/// Who gets a roll of code's, and who has closed the matter for today.
let private verdict pressed =
    match pressed with
    | Some(TruthStep.Rolls person) -> Some(person.Id, "rolls")
    | Some(TruthStep.Closed person) -> Some(person.Id, "closed")
    | None -> None

[<Tests>]
let tests =
    testList
        "earned truths"
        [ test "only a truth that is earned and untold is asked about, in both orders" {
              let world =
                  holding [ secret "open" None None; secret "told" (Some 1) (Some 2); secret "waits" (Some 2) None ]

              let asked, count = ask world "I ask Old Tam what he saw." (fun _ -> 1.0)
              let asked = Expect.wantSome asked "asked for"
              Expect.equal asked.Truth "waits" "the one that waits"
              Expect.equal (asked.People |> List.map _.Id) [ tam ] "Old Tam tells it"
              Expect.equal count 2 "one truth, two orders"
              Expect.equal (ask world "I ask Old Tam for a net." (fun _ -> 0.1)) (None, 1) "a clear no settles it"
          }

          test "whom the dice won over may tell what they hide, and nobody else (#444)" {
              let company = [ world.Characters[tam] ]
              let press = act (check Persuasion (Some "old-tam"))
              let rolled success = Checked(mira, SkillCheck Persuasion, 15, die, success)
              let won actions rolls = Truths.wonOver world [] company actions rolls |> List.map _.Id
              Expect.equal (won [ press ] [ rolled true ]) [ tam ] "won"
              Expect.equal (won [ press ] [ rolled false ]) [] "lost"
              Expect.equal (won [ press ] [ rolled true; rolled false ]) [] "one of two lost"
              Expect.equal (won [ act (check Persuasion None) ] [ rolled true ]) [] "against nobody named"

              Expect.equal
                  (won [ act (check Stealth (Some "old-tam")) ] [ Checked(mira, SkillCheck Stealth, 15, die, true) ])
                  []
                  "no roll for an answer"

              let note won = Prompts.replyNote won [ world.Characters[tam], None ]
              Expect.stringContains (note company) "WON OVER ON THIS PAGE:\n- Old Tam [old-tam]" "the exception"
              Expect.isFalse ((note []).Contains "WON OVER") "else the rule holds"
              Expect.stringStarts (note company) (note []) "the rest is as before"
          }

          testTask "one of the arc's people gets no roll of code's and is not won over (#444)" {
              let old = world.Characters[tam]

              let entry: CastEntry =
                  { Key = CastKey "c1"
                    Kind = CastPerson
                    Name = old.Name
                    Role = "the thief behind it all"
                    Wants = None
                    Bound = None
                    Safe = false
                    Hub = None
                    Pronouns = None }

              // The cast names them, then a page brings them in.
              let ofArc =
                  [ { blank 0 with
                        Arced = Some [ ArcEdited(AddCast entry, FrontStopped 1) ] }
                    { blank 1 with
                        Events = [ CharacterCreated old ] } ]

              let own = [ blank 0; ofArc[1] ]
              let rolls = [ Checked(mira, SkillCheck Persuasion, 5, die, true) ]
              let press = [ act (check Persuasion (Some "old-tam")) ]
              let won pages = Truths.wonOver world pages [ old ] press rolls |> List.map _.Id
              Expect.equal (won own) [ tam ] "a person of the page's own"
              Expect.equal (won ofArc) [] "an arc's person keeps their secret"

              let asked pages =
                  task {
                      let odds _ _ (_: string) _ (_: CancellationToken) =
                          Task.FromResult(Some(Map [ "YES", 1.0; "NO", 0.0 ]), Shared.marker "hidescheck")

                      let! person, calls =
                          TruthStep.goesFor
                              odds
                              world
                              pages
                              None
                              [ act (NoRoll "talk") ]
                              "I ask Old Tam what he hides."
                              CancellationToken.None

                      return verdict person, List.length calls
                  }

              let! (theirs: (CharacterId * string) option * int) = asked own
              Expect.equal (fst theirs) (Some(tam, "rolls")) "a roll for the page's own person"
              let! (arcs: (CharacterId * string) option * int) = asked ofArc
              Expect.equal arcs (None, 0) "no question about the arc's"
          }

          test "words that go for what somebody hides get a roll when none is there (#444)" {
              let goesFor lastActions actions yes =
                  let pages =
                      match List.rev (pages 3) with
                      | last :: earlier -> List.rev ({ last with Actions = lastActions } :: earlier)
                      | [] -> []

                  let odds _ _ (_: string) _ (_: CancellationToken) =
                      Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "hidescheck")

                  let person, calls =
                      (TruthStep.goesFor
                          odds
                          world
                          pages
                          None
                          actions
                          "I ask Old Tam what he hides."
                          CancellationToken.None)
                          .GetAwaiter()
                          .GetResult()

                  verdict person, calls.Length

              let talk = act (NoRoll "talk")
              let press = act (check Insight (Some "old-tam"))
              Expect.equal (goesFor [] [ talk ] 1.0) (Some(tam, "rolls"), 4) "both orders, and two counts"
              Expect.equal (goesFor [] [ talk ] 0.1) (None, 2) "a clear no: one order"
              Expect.equal (goesFor [] [ press ] 1.0) (None, 0) "a roll is there already"
              Expect.equal (goesFor [ press ] [ talk ] 1.0) (None, 0) "they were rolled against on the page before"

              let rolled planned actions =
                  Truths.withRoll world world.Characters[tam] planned actions
                  |> List.map (fun action ->
                      match action.Kind with
                      | Check(_, check, difficulty, _, against) -> Some(check, difficulty, against)
                      | _ -> None)

              let against skill = Some(SkillCheck skill, Medium, Some(ObstacleId "old-tam"))
              Expect.equal (rolled [] [ talk ]) [ against Persuasion ] "Persuasion, unless the plan says otherwise"

              Expect.equal
                  (rolled [ act (Check("why", SkillCheck Intimidation, Easy, Normal, None)) ] [ talk ])
                  [ against Intimidation ]
                  "a threat stays one"

              Expect.equal (rolled [] [ act (check History None) ]).Length 2 "beside another roll"
              Expect.equal (rolled [] []) [] "nobody acts"

              Expect.equal
                  (rolled [] [ act (NoRoll Dangers.ObeyedReason) ])
                  [ None; against Persuasion ]
                  "the answer that ended a danger stays (#492)"
          }

          test "after a lost roll what they hide is closed until the next day, whoever asks (#444)" {
              let rolled success = [ Checked(mira, SkillCheck Insight, 15, die, success) ]
              let press = act (check Insight (Some "old-tam"))

              let after rolls events =
                  [ { blank 0 with Events = setupEvents }
                    { blank 1 with
                        Input = "I ask Old Tam for a net."
                        Actions = [ press ]
                        Rolls = rolls
                        Events = events }
                    blank 2 ]

              let isClosed pages minutes =
                  let world = Evolve.evolve (Evolve.ofPages pages) (TimeAdvanced minutes)
                  not (Truths.lostToday world pages world.Characters[tam]).IsEmpty

              let lost = after (rolled false) []
              Expect.isTrue (isClosed lost 0) "the same day"
              Expect.isFalse (isClosed lost (24 * 60)) "the next day"

              // A night event breaks a rest off before midnight (#338): the rest was had all the same.
              let slept =
                  [ { blank 3 with
                        Events = [ TimeAdvanced 60; LongRestEnded(GameTime(8 * 60)) ] } ]

              let day pages = World.minutes (Evolve.ofPages pages).Clock / 1440
              Expect.equal (day (lost @ slept)) (day lost) "still the same date"
              Expect.isFalse (isClosed (lost @ slept) 0) "but the party has slept"

              let again =
                  { lost[1] with
                      Number = 4
                      Input = "I ask Old Tam for a net again." }

              Expect.isTrue (isClosed (lost @ slept @ [ again ]) 0) "a roll lost after the rest counts"
              Expect.isFalse (isClosed (after (rolled true) []) 0) "a won roll closes nothing"

              let refused =
                  JoinRefused(
                      tam,
                      { Attitude = Indifferent
                        ActsEnded = 0 }
                  )

              Expect.isFalse (isClosed (after (rolled false) [ refused ]) 0) "nor does a no to joining the party"

              // `pressed`: did the line that lost its roll press him about himself? `now` and `before`: do the words, and did
              // that line, go for what he hides?
              let asked (actions: PlannedAction list) pressed now before =
                  let odds agent _ (question: string) _ (_: CancellationToken) =
                      let yes =
                          if agent = "openupcheck" then pressed
                          elif question.Contains "for a net" then before
                          else now

                      Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker agent)

                  (TruthStep.goesFor
                      odds
                      (Evolve.ofPages lost)
                      lost
                      None
                      actions
                      "I ask Old Tam once more."
                      CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()
                  |> fst
                  |> verdict

              let byBram =
                  { press with
                      Actor = CharacterId "bram" }

              let talk = act (NoRoll "talk")
              let closed = Some(tam, "closed")
              Expect.equal (asked [ byBram ] 1.0 1.0 0.1) closed "a planned roll, whoever rolls it"
              Expect.equal (asked [ talk ] 1.0 1.0 0.1) closed "an ask with no roll"

              Expect.equal
                  (asked [ talk ] 0.1 0.1 1.0)
                  None
                  "words that do not go for it are free, whatever came before"

              Expect.equal (asked [ byBram ] 1.0 0.1 0.1) None "the same matter again keeps its roll"
              Expect.equal (asked [ byBram ] 0.1 1.0 1.0) closed "both lines go for it, in other words"

              Expect.equal
                  (asked [ talk ] 0.1 1.0 0.1)
                  (Some(tam, "rolls"))
                  "and the first real ask gets one, whatever was lost before"

              let world = Evolve.ofPages lost
              let kinds actions = Truths.withClosed world world.Characters[tam] actions |> List.map _.Kind.IsNoRoll
              Expect.equal (kinds [ press; act (check Investigation None) ]) [ true; false ] "a search keeps its dice"
          }

          test "nothing waits, or nobody is there to answer: no question" {
              Expect.equal
                  (ask (holding [ secret "open" None None ]) "I ask Old Tam." (fun _ -> 1.0))
                  (None, 0)
                  "none waits"

              let alone =
                  { holding [ secret "waits" (Some 1) None ] with
                      Characters = world.Characters |> Map.remove tam }

              Expect.equal (ask alone "I ask what this is." (fun _ -> 1.0)) (None, 0) "nobody here"
          }

          test "of two truths asked for, one is told: the surest" {
              let world = holding [ secret "first-truth" (Some 1) None; secret "second-truth" (Some 2) None ]

              let asked, _ =
                  ask world "I ask Old Tam." (fun question -> if question.Contains "first-truth" then 0.95 else 0.85)

              Expect.equal (asked |> Option.map _.Truth) (Some "first-truth") "one a page"
          }

          test "no roll is left on the asking; other acts keep theirs" {
              let teller = world.Characters[tam]
              let asked: Truths.Asked = { Truth = "waits"; People = [ teller ] }

              let isTaken kinds = kinds |> List.map act |> Truths.withoutRoll world asked |> List.map _.Kind.IsNoRoll

              let others = [ check Perception None; check Persuasion (Some "someone-else") ]

              for asking in
                  [ check Persuasion None
                    check Intimidation (Some "old-tam")
                    Contest(SkillCheck Insight, tam, SkillCheck Deception) ] do
                  Expect.equal (isTaken (asking :: others)) [ true; false; false ] "only the asking"

              Expect.equal (isTaken [ check Performance None ]) [ false ] "a song for the crowd asks nothing"

              Expect.equal
                  (isTaken [ check Persuasion (Some "old-tam"); check Persuasion (Some "old-tam") ])
                  [ false; false ]
                  "one may be for his ring: both are rolled"
          }

          test "whoever is rolled against for an answer is the one asked, though the words name another" {
              let crew =
                  { world.Characters[tam] with
                      Id = CharacterId "wet-work-crew"
                      Name = "Wet-Work Crew" }

              let here =
                  { holding [ secret "waits" (Some 1) None ] with
                      Characters = world.Characters |> Map.add crew.Id crew }

              let asks kinds =
                  askWith (kinds |> List.map act) here "I ask Old Tam what he saw." (fun _ -> 1.0)
                  |> fst
                  |> Option.map (fun asked -> asked.People |> List.map _.Id)

              Expect.equal (asks [ check Intimidation (Some "wet-work-crew") ]) (Some [ crew.Id ]) "a check"

              Expect.equal
                  (asks [ Contest(SkillCheck Insight, crew.Id, SkillCheck Deception) ])
                  (Some [ crew.Id ])
                  "a contest"

              Expect.equal (asks [ check Athletics (Some "wet-work-crew") ]) (Some [ tam ]) "a chase asks nothing"
              Expect.equal (asks [ check Intimidation None ]) (Some [ tam ]) "nobody rolled against"
          }

          test "the note names the truth and who tells it; none without one" {
              Expect.equal (NotebookPrompts.askedForNote None) "" "no note"

              let note =
                  NotebookPrompts.askedForNote (
                      Some
                          { Truth = "waits-truth"
                            People = [ world.Characters[tam] ] }
                  )

              Expect.stringContains note "THE PARTY ASKS FOR THIS NOW: waits-truth" "the truth"
              Expect.stringContains note "Old Tam [old-tam]" "who tells it"
          }

          test "a fact that copies a waiting truth is left out, by its words or its key; other facts stay" {
              let truth = "The ferryman sank his own boat to hide the stolen bell."
              let copy = SetFact("the-ferry", "The ferryman sank his own boat.")
              let byKey = SetFact("ferryman-sank-his-own-boat", "true")
              let other = SetFact("ferry-times", "Dawn and dusk.")

              Expect.equal
                  (Truths.withoutLore world [ truth ] [ copy; byKey; other ])
                  ([ other ], [ copy; byKey ])
                  "the copies go"
          }

          test "lore that copies a waiting truth is left out; other lore stays" {
              let truth = "The ferryman sank his own boat to hide the stolen bell."
              let copy = AddLore "It is said the ferryman sank his own boat one night."
              let other = AddLore "The ferry runs at dawn and at dusk."
              Expect.equal (Truths.withoutLore world [ truth ] [ copy; other ]) ([ other ], [ copy ]) "the copy goes"
              Expect.equal (Truths.withoutLore world [] [ copy ]) ([ copy ], []) "nothing waits"
          }

          test "whom it has to do with comes with an earned lead in all four places, and with no other (#380)" {
              let opening, _, other = ArcStepTests.placedPages ()

              // The second event, at the far tower, needs a courier.
              let events =
                  opening.Events
                  |> List.map (function
                      | ActDetailed(act, beats, cast) ->
                          let courier =
                              { cast.Head with
                                  Key = CastKey "courier"
                                  Kind = CastPerson
                                  Name = "Kaelen"
                                  Role = "a dying courier with a sealed case"
                                  Wants = None
                                  Bound = None }

                          let needing (beat: Beat) =
                              if beat.Key = other.Key then
                                  { beat with
                                      Needs = beat.Needs @ [ courier.Key ] }
                              else
                                  beat

                          ActDetailed(act, List.map needing beats, cast @ [ courier ])
                      | event -> event)

              let who = "It has to do with Kaelen (a dying courier with a sealed case)."

              let after earnedOn =
                  [ { opening with
                        Events = events
                        Plotted =
                            Some
                                { notebook with
                                    Secrets = [ secret other.Lead earnedOn None ] } }
                    { blank 1 with
                        Input = "We ask."
                        Narration = "A dying courier named Kaelen lies in the far tower." } ]

              let earned, open' = after (Some 0), after None
              let world = Evolve.ofPages earned

              // The Resolver's note.
              let note pages = NotebookPrompts.notebookNote (Evolve.ofPages pages) pages false false false
              Expect.stringContains (note earned) who "the note"
              Expect.isFalse ((note open').Contains "Kaelen") "not before it is earned"

              // The question to a person.
              let questions = System.Collections.Concurrent.ConcurrentQueue<string>()

              let odds _ _ (question: string) _ (_: CancellationToken) =
                  questions.Enqueue question
                  Task.FromResult(Some(Map [ "YES", 1.0; "NO", 0.0 ]), Shared.marker "askedforcheck")

              (TruthStep.ask odds world earned None [] "I ask Old Tam who is there." CancellationToken.None)
                  .GetAwaiter()
                  .GetResult()
              |> ignore

              Expect.isTrue (questions |> Seq.exists _.Contains(who)) "the question"

              // The told check behind the page, and the lore that code writes.
              let model = ArcStepTests.fakeWriter [ ArcStepTests.spine ]
              let plotter = ArcStepTests.plotter ((=) "toldcheck") model
              let result = (PlotStep.plotStep plotter earned CancellationToken.None).GetAwaiter().GetResult()

              Expect.isTrue
                  (model.Asked |> Seq.exists (fun (agent, question) -> agent = "toldcheck" && question.Contains who))
                  "the told check"

              Expect.exists
                  result.Arc
                  (function
                  | LoreAdded lore -> lore.Contains who
                  | _ -> false)
                  "the lore"

              // And the lore that may not give it away unread.
              let resolution =
                  { ReplyTests.resolutionWith None with
                      Ops = [ AddLore "They say a dying courier with a sealed case is hiding." ] }

              let mechanics = Mechanics.run (Rng.seeded 1UL) world []
              Expect.isEmpty (Resolve.dropOwn None world [] mechanics resolution |> fst).Ops "no early lore"
          }

          test "lore written in a fight stands, for no told check runs behind its page" {
              let truth = "The ferryman sank his own boat to hide the stolen bell."
              let here = holding [ secret truth (Some 1) None ]
              let mechanics = Mechanics.run (Rng.seeded 1UL) here []

              let resolution =
                  { ReplyTests.resolutionWith None with
                      Ops = [ AddLore truth ] }

              let fight: Combat =
                  { Round = 1
                    Order = []
                    Timers = []
                    StartedOnPage = 1
                    Fled = None
                    Edges = None }

              let kept fight = (Resolve.dropOwn fight here [] mechanics resolution |> fst).Ops
              Expect.equal (kept (Some fight)) [ AddLore truth ] "in a fight"
              Expect.isEmpty (kept None) "on any other page it waits for a page that tells it"
          }

          test "a long name that two lines share is no copy; a short truth is copied only whole" {
              let named =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun who person ->
                              if who = tam then
                                  { person with
                                      Name = "Tam of the Old Drowned Mill" }
                              else
                                  person) }

              let gives = Copies.givesAway named "The bell was hidden by Tam of the Old Drowned Mill last winter."
              Expect.isFalse (gives "The camp of Tam of the Old Drowned Mill is dry.") "only the name"
              Expect.isTrue (gives "They say the bell was hidden by Tam of the Old Drowned Mill.") "the truth"
              let short = Copies.givesAway named "The mayor lies."
              Expect.isFalse (short "The mayor of the town lies ill.") "the same words, another thing"
              Expect.isTrue (short "Everybody knows the mayor lies.") "whole"
          } ]
