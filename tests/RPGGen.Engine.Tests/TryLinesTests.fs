/// Code's own lines on a round page (#400): a hero's try and what came of it, and who fell, died, gave up or ran.
module RPGGen.Engine.Tests.TryLinesTests

open System.Net
open System.Net.Http
open System.Text
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private wolf = CharacterId "wolf"

let private world =
    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let built, _, _ =
        Decide.applyOps
            context
            opened
            [ CreateCharacter
                  { Name = "Wolf"
                    Pronouns = None
                    Concept = "wolf"
                    Visual = "wolf"
                    Description = "wolf"
                    StatBlock = Some "wolf"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]

    built

let private d20 face =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

let private act intent kind : PlannedAction =
    { Actor = mira
      Intent = intent
      Kind = kind }

let private check skill = Check("a try", SkillCheck skill, Difficulty.Easy, Normal, None)

/// Mira's turn: one check of `skill`, won or lost.
let private turn intent skill isWon : RoundTurns.Told =
    { Id = TurnId "mira"
      Who = mira
      Orders = [ act intent (check skill) ]
      Rolls = [ Checked(mira, SkillCheck skill, 10, d20 9, isWon) ]
      Said = None }

let private made turn = TryLines.ofTurn world turn |> Option.get

/// The turn's line when the dice settle it.
let private settled events answer turn =
    let made = made turn
    TryLines.known world events answer made |> Option.map (Prompts.tryLine world turn made)

/// Answers every odds question with this word.
type private Always(word: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        let reply =
            """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                .Replace("WORD", word)

        new HttpResponseMessage(
            HttpStatusCode.OK,
            Content = new StringContent(reply, Encoding.UTF8, "application/json")
        )
        |> Tasks.Task.FromResult

let private tellIn (world: World) word (round: RoundTurns.Round) =
    let engine = Shared.create (new HttpClient(new Always(word))) Llm.defaults

    let outcome: RoundOutcome =
        { World = world
          Rolls = []
          Events = []
          Fallbacks = []
          Added = []
          Turns = []
          Taken = round.Turns |> List.map (fun turn -> turn.Who, { Began = world; Events = [] }) |> Map.ofList
          Demanded = []
          Felled = [] }

    (SideQuestions.tellTries engine RulingAnswers.none round outcome CancellationToken.None).Result

let private tell word round = tellIn world word round

let private roundOf turns : RoundTurns.Round =
    { Initiative = []
      Turns = turns
      End = []
      Leaving = None }

[<Tests>]
let tests =
    testList
        "code's lines for a round's tries (#400)"
        [ test "a won try is told as done, with what the dice gave" {
              let edge =
                  EdgeWon
                      { On = wolf
                        Kind = EdgeKind.Open
                        By = mira
                        EndsAfterRound = 4 }

              Expect.equal
                  (turn "Mira tries to blind the wolf with sand" SleightOfHand true |> settled [ edge ] None)
                  (Some "Mira manages to blind the wolf with sand. Wolf is left open to the party's blows.")
                  "no word for trying is left"

              Expect.equal
                  (turn "she tries to hide" Stealth true
                   |> settled
                       [ EdgeWon
                             { On = mira
                               Kind = EdgeKind.Hidden
                               By = mira
                               EndsAfterRound = 4 } ]
                       None)
                  (Some "Mira manages to hide. Mira is out of the foes' sight.")
                  "her name stands for 'she', once"
          }

          test
              "a won try to get out of the way is told as a Dodge, a monk's Patient Defense beside another try is not (#547)" {
              let dodging =
                  FeatureStarted(
                      mira,
                      { Feature = Dodging
                        Ends = None
                        EndsAfterRound = Some 2 }
                  )

              let line answer = turn "Mira rolls away from the wolf" Acrobatics true |> settled [ dodging ] answer

              Expect.stringEnds
                  (line (Some(EdgeAnswer(wolf, Clear))) |> Option.get)
                  "Mira is on guard now, and hard to hit."
                  "told"

              Expect.equal (line (Some(EdgeAnswer(wolf, NoEdge)))) None "the question of won tries is asked"
          }

          test "a lost try says so first, then what did not come about" {
              let lost = turn "Mira shouts at the wolf to back off" Intimidation false

              let line = settled [] (Some(EdgeAnswer(wolf, GiveUp))) lost |> Option.get

              Expect.stringContains line ": Mira shouts at the wolf to back off. " "the act"

              let aims =
                  [ 0..2 ]
                  |> List.map (fun round ->
                      let fight =
                          { Round = round
                            Order = []
                            Timers = []
                            StartedOnPage = 1
                            Fled = None
                            Edges = None }

                      let world = { world with Combat = Some fight }
                      TryLines.known world [] (Some(EdgeAnswer(wolf, GiveUp))) (made lost) |> Option.get)

              Expect.contains aims "Wolf does not give in, and fights on" "what was aimed at"
              Expect.hasLength (List.distinct aims) 3 "another way of saying it each round"
              Expect.isTrue (line.IndexOf ':' < line.IndexOf "shouts") "the result comes first"

              let hidden = turn "Mira slips into the reeds" Stealth false |> settled [] None |> Option.get
              Expect.stringEnds hidden "Mira is still in plain sight." "no answer: the skill says it"
          }

          test "a saving throw, a foe's check and a blow are no tries" {
              let saved =
                  { turn "Mira holds on" Athletics true with
                      Rolls = [ Checked(mira, SavingThrow Dexterity, 10, d20 9, true) ] }

              Expect.isNone (TryLines.ofTurn world saved) "a saving throw"

              let foes =
                  { turn "sniffs" Perception true with
                      Who = wolf
                      Rolls = [ Checked(wolf, SkillCheck Perception, 10, d20 9, true) ] }

              Expect.isNone (TryLines.ofTurn world foes) "the wolf"
          }

          test
              "a won try that the dice gave nothing is asked about: its answer ends the line, and after OTHER the line says no more than that it worked" {
              // The first offer is the breath: the world has no fight, so there is no foe to see.
              let steady = turn "Mira steadies her breathing" Medicine true
              let told, calls = tell "1" (roundOf [ steady ])
              let _, line, events = List.exactlyOne told
              Expect.stringEnds line "Mira has breath and a steady hand again." "the gain"
              Expect.isEmpty events "nothing changes"
              Expect.isTrue (calls |> List.exists (fun call -> call.Agent = "wontrytold")) "counted"

              let told, calls = tell "OTHER" (roundOf [ steady ])
              let _, line, events = List.exactlyOne told

              Expect.equal line "Mira steadies her breathing, and it works." "the act, and nothing of what it gave"

              Expect.isEmpty events "nothing changes"
              Expect.isFalse (calls |> List.exists (fun call -> call.Agent = "wontrytold")) "asked, not told"
          }

          test "somebody else's trying stays theirs (the fresh review's cases)" {
              let won intent =
                  let turn = turn intent Athletics true
                  Prompts.tryLine world turn (made turn) "x"

              for intent in
                  [ "Mira throws the net over the wolf as he tries to rise"
                    "Mira pins the wolf, who kicks and struggles to get free" ] do
                  Expect.stringStarts (won intent) intent intent
                  Expect.isTrue ((won intent).Contains ", and ") "and it worked"

              Expect.stringStarts
                  (won "Mira slips past the wolf and then attempts to hide")
                  "Mira slips past the wolf and then manages to hide. X"
                  "her own"

              for intent, told in
                  [ "press her weight on the door", "Mira manages to press her weight on the door. X."
                    "swing from the chandelier", "Mira manages to swing from the chandelier. X."
                    "she hides", "Mira hides, and it works. X."
                    "Mira's eyes scan the reeds", "Mira's eyes scan the reeds, and succeeds. X."
                    "draw Mira's dagger", "Mira manages to draw Mira's dagger. X." ] do
                  Expect.equal (won intent) told "a bare act"
          }

          test "a foe who no longer fights is not said to fight on" {
              let slain =
                  { world with
                      Characters = world.Characters.Change(wolf, Option.map (fun one -> { one with Life = Dead })) }

              let lost = made (turn "Mira throws sand at the wolf" SleightOfHand false)

              for edge in [ Opening; Hinder; GiveUp ] do
                  let result = TryLines.known slain [] (Some(EdgeAnswer(wolf, edge))) lost |> Option.get
                  Expect.isFalse (result.Contains "Wolf") result
          }

          test "a turn with an act without dice beside its try is not asked about, and changes nothing" {
              let one = turn "Mira draws her dagger" Athletics true

              let both =
                  { one with
                      Rolls = Unrolled mira :: one.Rolls }

              Expect.equal (tell "1" (roundOf [ both ])) ([], []) "the Resolver's"
          }

          test "a foe who is told to give up and refuses: the hero's line says so" {
              let won = turn "Mira shouts at the wolf to back off" Intimidation true

              let edge kind =
                  EdgeWon
                      { On = wolf
                        Kind = kind
                        By = mira
                        EndsAfterRound = 4 }

              let outcome: RoundOutcome =
                  { World = world
                    Rolls = []
                    Events = [ edge EdgeKind.Unbalanced; edge EdgeKind.Steeled ]
                    Fallbacks = []
                    Added = []
                    Turns = []
                    Taken =
                      Map.ofList
                          [ mira,
                            { Began = world
                              Events = [ edge EdgeKind.Unbalanced ] } ]
                    Demanded = [ wolf ]
                    Felled = [] }

              let engine = Shared.create (new HttpClient(new Always("1"))) Llm.defaults

              let told, _ =
                  (SideQuestions.tellTries engine RulingAnswers.none (roundOf [ won ]) outcome CancellationToken.None)
                      .Result

              let _, line, _ = List.exactlyOne told
              Expect.stringContains line "Wolf does not give up, but is shaken" "the answer to her demand"
              Expect.stringContains line "Mira shouts at the wolf to back off, and is convincing. " "not that it obeyed"

              let prayed, _ =
                  (SideQuestions.tellTries
                      engine
                      RulingAnswers.none
                      (roundOf [ turn "Mira commands the wolf to yield" Religion true ])
                      outcome
                      CancellationToken.None)
                      .Result

              let _, line, _ = List.exactlyOne prayed
              Expect.stringStarts line "Mira commands the wolf to yield. Wolf does not give up" "nor by another skill"
          }

          test "a lost try never says that an earlier act's gain is gone" {
              let edge on kind =
                  { On = on
                    Kind = kind
                    By = bram
                    EndsAfterRound = 9 }

              let within edges =
                  { world with
                      Combat =
                          Some
                              { Round = 2
                                Order = []
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = Some edges } }

              let missed world answer skill =
                  TryLines.known world [] answer (made (turn "Mira tries it" skill false)) |> Option.get

              Expect.equal
                  (missed (within [ edge wolf EdgeKind.Open ]) (Some(EdgeAnswer(wolf, Opening))) SleightOfHand)
                  "it changes nothing"
                  "still open"

              Expect.equal
                  (missed (within [ edge wolf EdgeKind.Hindered ]) (Some(EdgeAnswer(wolf, Hinder))) SleightOfHand)
                  "it changes nothing"
                  "still hampered"

              Expect.equal
                  (missed (within [ edge mira EdgeKind.Hidden ]) None Stealth)
                  "it changes nothing"
                  "still out of sight"

              Expect.stringContains
                  (missed (within []) (Some(EdgeAnswer(wolf, Opening))) SleightOfHand)
                  "Wolf"
                  "not open"

              Expect.equal
                  (TryLines.known
                      world
                      [ ConditionRemoved(mira, Prone) ]
                      None
                      (made (turn "Mira struggles to her feet" Athletics false)))
                  (Some "Mira is up, but no more than that")
                  "she stood before the roll"
          }

          test "a won demand is not told as obeyed" {
              let line = turn "Mira orders the wolf to surrender" Intimidation true |> settled [] None
              Expect.isNone line "the dice gave nothing: the question is asked"

              let _, line, _ =
                  tell "OTHER" (roundOf [ turn "Mira orders the wolf to surrender" Intimidation true ])
                  |> fst
                  |> List.exactlyOne

              Expect.equal line "Mira orders the wolf to surrender, and is convincing." "not that it did"

              let bare = turn "attempt to talk the wolf down" Persuasion true

              Expect.equal
                  (Prompts.tryLine world bare (made bare) "")
                  "Mira tries to talk the wolf down, and is convincing."
                  "one word for trying"

              let prayer = turn "Mira commands the wolf to yield" Religion true

              Expect.equal
                  (Prompts.tryLine world prayer { made prayer with IsDemand = true } "")
                  "Mira commands the wolf to yield."
                  "a demand by another skill"
          }

          test "a try is told from its own turn, not from the round's end" {
              let steady = turn "Mira studies the wolf" Perception true

              let later =
                  { world with
                      Characters =
                          world.Characters.Change(
                              wolf,
                              Option.map (fun one ->
                                  { one with
                                      Hp = { one.Hp with Current = 1 } })
                          ) }

              let fighting (world: World) =
                  { world with
                      Combat =
                          Some
                              { Round = 2
                                Order =
                                  [ { Id = wolf
                                      Side = FoeSide
                                      Initiative = 1
                                      Zone = None } ]
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              let outcome: RoundOutcome =
                  { World = fighting later
                    Rolls = []
                    Events = []
                    Fallbacks = []
                    Added = []
                    Turns = []
                    Taken = Map.ofList [ mira, { Began = fighting world; Events = [] } ]
                    Demanded = []
                    Felled = [] }

              let engine = Shared.create (new HttpClient(new Always("1"))) Llm.defaults

              let told, _ =
                  (SideQuestions.tellTries engine RulingAnswers.none (roundOf [ steady ]) outcome CancellationToken.None)
                      .Result

              let _, line, _ = List.exactlyOne told
              Expect.stringEnds line "Mira has a clear view of Wolf, who is unhurt so far." "before the later blow"
          }

          test "a lost try asks nothing" {
              let told, calls = tell "1" (roundOf [ turn "Mira steadies her breathing" Medicine false ])
              let _, line, _ = List.exactlyOne told
              Expect.stringContains line "Mira steadies her breathing" "code's line"
              Expect.isEmpty calls "no call"
          }

          test "the turns that the Resolver must write do not hold code's; the storyteller reads it too" {
              let coded =
                  { turn "Mira looks" Perception true with
                      Said = Some "Mira looks. She sees." }

              let round =
                  roundOf
                      [ coded
                        { coded with
                            Id = TurnId "wolf"
                            Who = wolf
                            Orders = []
                            Rolls = []
                            Said = None } ]

              let text = Prompts.roundTurns world round

              let list = text.Substring(text.IndexOf "TURNS left to tell")
              Expect.isFalse (list.Contains "Mira") "not in the list"
              Expect.stringContains list "- wolf: Wolf does not attack" "the wolf's is"
              Expect.stringContains text "write no line for this: Mira looks. She sees." "known for the summary"

              let all = Prompts.roundTurns world (roundOf [ coded ])
              Expect.stringEnds all "- round-end: nothing more happens" "nothing left"

              Expect.isTrue
                  ((Prompts.roundTurns world (roundOf [ { coded with Said = None } ])).StartsWith
                      "TURNS, in turn order:")
                  "as before"

              Expect.contains (Prompts.roundDice world round) "Mira looks. She sees" "the storyteller"
          }

          test "code's plain line for a turn that the Resolver left out" {
              let foes rolls : RoundTurns.Told =
                  { Id = TurnId "wolf"
                    Who = wolf
                    Orders = []
                    Rolls = rolls
                    Said = None }

              let bite = Attacked(wolf, mira, "Bite", d20 4, 12, false, false, 0)
              let round = roundOf [ foes [ bite ] ]

              Expect.equal
                  (Prompts.plainTurn world round (TurnId "wolf"))
                  "Wolf attacks Mira with Bite and misses"
                  "a miss"

              Expect.equal (Prompts.plainTurn world round RoundTurns.endId) "" "nothing after the turns"

              let down =
                  { world with
                      Characters = world.Characters.Change(wolf, Option.map (fun one -> { one with Life = Down })) }

              Expect.equal
                  (Prompts.plainTurn down (roundOf [ foes [] ]) (TurnId "wolf"))
                  "Wolf lies unconscious"
                  "no act to tell"
          }

          test "one sentence for each who fell, died, gave up or ran; a hero's death has its own" {
              let fighter id side : Combatant =
                  { Id = id
                    Side = side
                    Initiative = 5
                    Zone = None }

              let pup = CharacterId "wolf-2"

              let two =
                  { world with
                      Characters = world.Characters.Add(pup, { world.Characters[wolf] with Id = pup }) }

              let fight =
                  { Round = 1
                    Order =
                      [ fighter mira PartySide; fighter bram PartySide; fighter wolf FoeSide; fighter pup FoeSide ]
                    Timers = []
                    StartedOnPage = 1
                    Fled = None
                    Edges = None }

              let life (id, life) (world: World) =
                  { world with
                      Characters = world.Characters.Change(id, Option.map (fun one -> { one with Life = life })) }

              let after = two |> life (mira, Down) |> life (bram, Dead) |> life (wolf, Dead) |> life (pup, Dead)

              Expect.equal
                  (TryLines.losses two after fight [])
                  [ "Mira has fallen, and lies unconscious."; "One Wolf is dead."; "Another Wolf is dead." ]
                  "in the fight's order"

              Expect.equal
                  (TryLines.losses world world fight [ CombatantLeft(wolf, LeftHow.Fled) ])
                  [ "Wolf has run from the fight and is gone." ]
                  "ran"

              Expect.equal
                  (TryLines.losses world world fight [ CombatantLeft(wolf, LeftHow.Yielded) ])
                  [ "Wolf has given up and fights no more." ]
                  "gave up"

              let calmed =
                  { world with
                      Characters =
                          world.Characters.Change(wolf, Option.map (fun one -> { one with Attitude = Indifferent })) }

              Expect.equal
                  (TryLines.losses world calmed fight [])
                  [ "Wolf has given up and fights no more." ]
                  "no longer Hostile by the page's ops"

              let knockedOut =
                  { calmed with
                      Characters =
                          calmed.Characters.Change(
                              wolf,
                              Option.map (fun one ->
                                  { one with
                                      Conditions = one.Conditions.Add(Unconscious, None) })
                          ) }

              Expect.equal
                  (TryLines.losses world knockedOut fight [])
                  [ "Wolf is knocked out: alive, and lies unconscious." ]
                  "spared (#546)"

              Expect.isEmpty (TryLines.losses knockedOut knockedOut fight []) "told once"

              Expect.equal
                  (TryLines.losses
                      calmed
                      calmed
                      fight
                      [ AttitudeChanged(wolf, Hostile); AttitudeChanged(wolf, Indifferent) ])
                  [ "Wolf has given up and fights no more." ]
                  "no foe before this round, and none after it"

              Expect.isEmpty (TryLines.losses after after fight []) "told once"
          }

          test "a blow that was refused beside a try is not told as struck (#517)" {
              let blow = act "Mira swings her mace at the wolf" (Attack(wolf, None))

              let beside intent isWon extra =
                  let alone = turn intent Acrobatics isWon

                  { alone with
                      Orders = alone.Orders @ [ extra ]
                      Rolls = alone.Rolls @ [ Refused(mira, CombatOrders.OneAction) ] }

              let line turn = Prompts.tryLine world turn (made turn) "Wolf is hampered"

              let won = beside "Mira attempts to stand up and strike the wolf with her mace." true blow

              Expect.equal
                  (line won)
                  "Mira manages to stand up. Wolf is hampered. Mira strikes no blow at Wolf: there is no time for both."
                  "the won half, and the blow refused"

              let lost = line (beside "Mira tries to regain her balance and strike the nearest wolf" false blow)
              Expect.isFalse (lost.Contains "and strike") "nor in a lost try"
              Expect.stringEnds lost "Mira strikes no blow at Wolf: there is no time for both." "told all the same"

              let watch = beside "Mira keeps her eye on the crate and the wolf" true blow
              Expect.stringContains (line watch) "on the crate and the wolf" "words with no blow in them stay"

              // With code's own line, both writers read it; without one, the Narrator still hears of the refusal.
              let struck =
                  { won with
                      Orders =
                          [ blow
                            act "shoves Bram out of the way" (Contest(SkillCheck Athletics, wolf, SkillCheck Athletics)) ]
                      Rolls =
                          [ Attacked(mira, wolf, "mace", d20 15, 12, true, false, 3)
                            Refused(mira, CombatOrders.OneAction) ] }

              Expect.contains
                  (Prompts.roundDice world (roundOf [ struck ]))
                  "Mira has no time left for this, and does not do it: Mira shoves Bram out of the way"
                  "a shove refused beside a blow"
          }

          test "what a refused extra leaves out: harmless acts, the same act twice, and leaving (#517)" {
              let blow = act "Mira strikes the wolf" (Attack(wolf, None))
              let refusal = Refused(mira, CombatOrders.OneAction)

              let undoneOf orders rolls =
                  TryLines.undone
                      { turn "Mira stands up" Acrobatics true with
                          Orders = orders
                          Rolls = rolls @ [ refusal ] }

              let stands = act "Mira stands up" (check Acrobatics)
              let hit = Attacked(mira, wolf, "mace", d20 15, 12, true, false, 3)
              Expect.equal (undoneOf [ stands; blow ] []) [ blow ] "a blow"
              Expect.isEmpty (undoneOf [ stands; act "Mira looks round" (check Perception) ] []) "a glance"
              Expect.isEmpty (undoneOf [ stands; act "Mira draws her dagger" (NoRoll "easy") ] []) "a blade drawn"
              Expect.isEmpty (undoneOf [ blow; blow ] [ hit ]) "written twice"
              let shouts = act "Mira shouts" (NoRoll "\"Ha!\"")
              Expect.isEmpty (undoneOf [ shouts; blow; shouts ] []) "the blow is the act, and not the shout before it"

              Expect.isEmpty
                  (undoneOf
                      [ blow
                        { blow with
                            Intent = "Mira cuts at the wolf" } ]
                      [ hit ])
                  "the foe was struck"

              Expect.isEmpty (undoneOf [ stands; blow; act "leaves" (Flee(LocationId "cave")) ] []) "the party leaves"
              Expect.isEmpty (undoneOf [ stands; blow ] [ Skipped(mira, "unconscious") ]) "she fell before her turn"

              // As the others leave, the shove is played before the words written first.
              let shove = act "Mira shoves the wolf" (Contest(SkillCheck Athletics, wolf, SkillCheck Athletics))
              let shoved = Contested(mira, d20 15, wolf, d20 3, true)
              Expect.isEmpty (undoneOf [ act "Mira shouts" (NoRoll "easy"); shove ] [ shoved ]) "it has its dice"
          }

          test "in a round as play runs it, the blow refused beside a check is in code's line (#517)" {
              let fighting =
                  Evolve.fold
                      world
                      [ FightBegan
                            { Round = 2
                              Order =
                                [ { Id = mira
                                    Side = PartySide
                                    Initiative = 15
                                    Zone = None }
                                  { Id = wolf
                                    Side = FoeSide
                                    Initiative = 10
                                    Zone = Some Near } ]
                              Timers = []
                              StartedOnPage = 3
                              Fled = None
                              Edges = None } ]

              let orders =
                  [ act "Mira attempts to spot an opening and strike the wolf with her mace" (check Perception)
                    act "Mira swings her mace at the wolf" (Attack(wolf, None)) ]

              let play =
                  Combat.playRoundWith None 11UL 5 fighting [] [] orders
                  |> Option.defaultWith (fun () -> failtest "a round is played")

              let round = RoundTurns.ofRound fighting play.Outcome.World play.Orders play.Outcome
              let engine = Shared.create (new HttpClient(new Always("NOTHING"))) Llm.defaults

              let told, _ =
                  (SideQuestions.tellTries engine RulingAnswers.none round play.Outcome CancellationToken.None).Result

              let _, line, _ = told |> List.find (fun (who, _, _) -> who = mira)
              Expect.stringEnds line "Mira strikes no blow at Wolf: there is no time for both." "the refusal"
              Expect.isFalse (line.Contains "strike the wolf") "her try has no blow in it"
          } ]
