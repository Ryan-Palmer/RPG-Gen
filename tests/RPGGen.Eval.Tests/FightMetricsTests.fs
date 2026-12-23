/// The fight metrics and the fight orders scorer (#105; docs/evals.md "Fights"), on a story whose round pages come
/// from the merged round runner (Initiative.start, Round.round), not hand-made rolls.
module RPGGen.Eval.Tests.FightMetricsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number events : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private miraId, bramId, wolfId = CharacterId "mira", CharacterId "bram", CharacterId "wolf"

let private wolf: Op =
    CreateCharacter
        { Name = "Wolf"
          Pronouns = None
          Concept = "wolf"
          Visual = "a grey wolf"
          Description = ""
          StatBlock = Some "wolf"
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

let private seed = 5UL

let private d20 face : D20 =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

/// Page 0: the compass opening with a Hostile wolf. Page 1: a calm page where the Resolver wrote the wolf's bite as
/// a piercing hazard (and a fall, which does not count). Pages 2 and 3: the two rounds of a fight the party wins.
let private story =
    lazy
        (let opening =
            Setup.opening Samples.compass
            |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
            |> page 0
            |> Runner.withSetup [ wolf ]
            |> Result.defaultWith failtest

         let bite = Damage(miraId, "the wolf bites", Nuisance, Piercing)
         let refusedBite = Damage(bramId, "the wolf bites again", Nuisance, Slashing)

         let hazard =
             { page 1 [] with
                 Requested = [ bite; Fall(bramId, 5, "slips"); refusedBite ]
                 Rejected = [ { Op = refusedBite; Errors = [ "no" ] } ]
                 Narration = "The wolf circles." }

         let calm = Evolve.fold Evolve.empty (opening.Events @ hazard.Events)
         let began, initiative = Initiative.start seed 2 calm false [ wolfId, Close ]
         let fighting = Evolve.evolve calm began

         let roundOn (number: int) (world: World) (orders: PlannedAction list) =
             let combat = world.Combat |> Option.defaultWith (fun () -> failtest "a fight")
             let all, defaulted = CombatOrders.withDefaults world combat [] orders
             let outcome = Round.round (Initiative.streams seed number combat) Set.empty world all
             outcome, defaulted |> List.filter (fun id -> world.Party |> List.contains id)

         let swing: PlannedAction =
             { Actor = bramId
               Intent = "Bram swings at the wolf"
               Kind = Attack(wolfId, None) }

         let first, firstDefaulted = roundOn 2 fighting [ swing ]
         let next = Round.endRound first.World

         let round1 =
             { page 2 ([ began ] @ first.Events @ next) with
                 Round = Some 1
                 Rolls = initiative @ first.Rolls
                 Defaulted = Some firstDefaulted
                 Narration = "Bram swung at the Wolf, and Mira kept her guard." }

         let second, secondDefaulted = roundOn 3 (Evolve.fold first.World next) [ swing ]

         let round2 =
             { page 3 (second.Events @ [ FightEnded FightEnd.Won ]) with
                 Round = Some 2
                 Rolls = second.Rolls
                 Defaulted = Some secondDefaulted
                 Narration = "The wolf fled from Bram."
                 Timings = Map [ "foefallbacks", 1.0; "harmdropped", 2.0 ] }

         [ opening; hazard; round1; round2 ])

/// A fight of three combatants, in this initiative order, named as given (the story's party and wolf, renamed).
let private namedFight (names: string list) =
    let world = Evolve.fold Evolve.empty (story.Value |> List.take 3 |> List.collect _.Events)
    let combat = world.Combat |> Option.defaultWith (fun () -> failtest "still fighting after round 1")
    let ids = [ miraId; bramId; wolfId ]

    let renamed =
        List.zip ids names
        |> List.fold
            (fun (current: World) (id, name) ->
                { current with
                    Characters =
                        current.Characters.Add(
                            id,
                            { current.Characters[id] with
                                Name = name }
                        ) })
            world

    let order = ids |> List.map (fun id -> combat.Order |> List.find (fun combatant -> combatant.Id = id))
    renamed, { combat with Order = order }

let private collisionTests =
    testList
        "round order narration with colliding names (#218)"
        [ test "two combatants with the same name are left out, not counted as agreeing" {
              let world, combat = namedFight [ "Bandit"; "Bandit"; "Hilde" ]

              Expect.isNone
                  (FightMetrics.roundOrderNarration world combat "Hilde struck a Bandit, then another Bandit.")
                  "only Hilde is distinguishable"
          }

          test "a name inside another's name is left out, and the long name keeps its own mention" {
              let world, combat = namedFight [ "Wolf"; "Shadow Wolf"; "Hilde" ]
              let tau = FightMetrics.roundOrderNarration world combat "Hilde ducked the Shadow Wolf."
              Expect.equal tau (Some -1.0) "Wolf is out; Hilde came before the Shadow Wolf against initiative"
          }

          test "a name is matched as a whole word, not inside a longer word" {
              let world, combat = namedFight [ "Ann"; "Bram"; "Hilde" ]
              let tau = FightMetrics.roundOrderNarration world combat "Hilde watched the Annals burn, then Bram ran."
              Expect.equal tau (Some -1.0) "Ann is not in Annals; Hilde came before Bram against initiative"
          } ]

let private metricTests =
    testList
        "fight metrics"
        [ test "a story with a fight: rounds, ends, defaults and the hazard count" {
              let metrics = Metrics.ofStory story.Value 0 0
              let fight = metrics.Fight
              Expect.isEmpty metrics.InvariantViolations "the round runner's pages keep the invariants"
              Expect.equal fight.RoundPages 2 "two round pages"
              Expect.equal fight.FightsStarted 1 "one fight"
              Expect.equal fight.FightEnds [ FightEnd.Won ] "won"
              Expect.equal fight.RoundsPerFight [ 2 ] "two rounds"
              Expect.equal fight.UnfinishedFights 0 "it ended"
              Expect.equal fight.PartyTurns 4 "two members, two rounds"
              Expect.equal fight.FoeTurns 2 "one wolf, two rounds"
              Expect.equal fight.Defaulted 2 "Mira was given nothing either round"
              Expect.equal fight.FoeAttackAsHazard 1 "the accepted piercing bite, not the fall or the refused one"
              Expect.equal fight.FoeFallbacks (Some 1) "recorded by a page"
              Expect.equal fight.HarmDropped (Some 2) "recorded by a page"
              Expect.equal fight.XpDropped None "no page recorded it: not zero"
              Expect.equal fight.RoundOrderNarration.Length 2 "both rounds name at least two combatants"
              Expect.all fight.RoundOrderNarration (fun tau -> tau >= -1.0 && tau <= 1.0) "tau is in [-1, 1]"
              let world = Evolve.fold Evolve.empty (story.Value |> List.take 3 |> List.collect _.Events)
              let combat = world.Combat |> Option.defaultWith (fun () -> failtest "still fighting after round 1")
              Expect.isNone (FightMetrics.roundOrderNarration world combat "Nobody is named.") "fewer than two named"
          }

          test "a fight that begins and ends on one round page is a one-round fight (#139)" {
              let pages = story.Value
              let round1 = pages[2]

              // The fight's begin and end on page 2: no fight in the world before the page or after it.
              let oneRound =
                  { round1 with
                      Events = round1.Events @ [ FightEnded FightEnd.Won ] }

              let fight = (Metrics.ofStory [ pages[0]; pages[1]; oneRound ] 0 0).Fight
              Expect.equal fight.RoundPages 1 "one round page"
              Expect.equal fight.RoundsPerFight [ 1 ] "one round, not zero"
              Expect.equal fight.PartyTurns 2 "two members, one round"
              Expect.equal fight.FoeTurns 1 "one wolf, one round"
              Expect.equal fight.RoundOrderNarration.Length 1 "the round's narration is scored"
          }

          test "round pages are kept out of the Phase 1 marks and counted apart" {
              let metrics = Metrics.ofStory story.Value 0 0
              Expect.equal metrics.Pages 1 "the calm page only"
              Expect.equal metrics.OpsRequested 3 "the calm page's ops"
              Expect.equal metrics.Words.Length 1 "one other page"
              Expect.equal metrics.RoundMarks.Pages 2 "the two rounds"
              Expect.equal metrics.RoundMarks.Words.Length 2 "their words, apart"

              let calmOnly = Metrics.ofStory (story.Value |> List.take 2) 0 0
              Expect.equal calmOnly.Pages metrics.Pages "adding round pages leaves the other pages' marks alone"
              Expect.equal calmOnly.Words metrics.Words "same words"
              Expect.equal calmOnly.Fight.RoundPages 0 "no fight"
          }

          test "no foe attack as a hazard without a Hostile present, or on a round page" {
              let pages = story.Value

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let peaceful =
                  { worlds[0] with
                      Characters = worlds[0].Characters |> Map.remove wolfId }

              Expect.equal (FightMetrics.foeAttacksAsHazards peaceful peaceful pages[1]) 0 "nobody hostile"

              Expect.equal
                  (FightMetrics.foeAttacksAsHazards worlds[0] worlds[1] { pages[1] with Round = Some 1 })
                  0
                  "a round page"
          }

          test "a downed member written as acting (#115)" {
              let world = Evolve.fold Evolve.empty (story.Value |> List.take 3 |> List.collect _.Events)
              let acting text = FightMetrics.downedActing world [ miraId ] text

              Expect.equal (acting "Mira swings her blade at the wolf.") [ miraId ] "a swing"
              Expect.equal (acting "mira, then lunges") [] "a comma breaks it"
              Expect.equal (acting "Mira still stands over the wolf.") [ miraId ] "one word between"
              Expect.equal (acting "Mira's blade slashes the air.") [ miraId ] "her blade"
              Expect.equal (acting "Mira lies still as the wolf lunges.") [] "she lies still"
              Expect.equal (acting "Mira’s chest rises and falls.") [] "her body, not an act"
              Expect.equal (acting "Mira’s voice cracked, a plea.") [ miraId ] "she speaks"
              Expect.equal (acting "Mira pleaded for mercy.") [ miraId ] "she pleads"
              Expect.equal (acting "The wolf lunges at Mira and Bram swings.") [] "Bram acts, not Mira"
              Expect.equal (FightMetrics.downedActing world [ bramId ] "Bram swings.") [ bramId ] "any listed member"
          }

          test "Prone on a combatant who stands and lost no contest (#117)" {
              let pages = story.Value

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let combat = worlds[2].Combat |> Option.defaultWith (fun () -> failtest "a fight")

              let knocked =
                  { pages[2] with
                      Events = [ ConditionAdded(bramId, Prone, None) ] }

              Expect.equal (FightMetrics.proneOnStanding worlds[2] combat knocked) 1 "hit, still standing, knocked down"

              let shoved =
                  { knocked with
                      Rolls = [ Contested(wolfId, d20 15, bramId, d20 3, true) ] }

              Expect.equal (FightMetrics.proneOnStanding worlds[2] combat shoved) 0 "lost a shove"

              let attacked line =
                  { knocked with
                      Rolls = [ Attacked(wolfId, bramId, line, d20 15, 10, true, false, 3) ] }

              Expect.equal (FightMetrics.proneOnStanding worlds[2] combat (attacked "Bite")) 0 "a wolf's bite"
              Expect.equal (FightMetrics.proneOnStanding worlds[2] combat (attacked "Kick")) 1 "another hit"

              // Down and up again on a natural 20 in one round: Alive at the end, Prone kept by the rules (#128).
              let rose =
                  { knocked with
                      Events =
                          [ LifeChanged(bramId, Down); ConditionAdded(bramId, Prone, None); LifeChanged(bramId, Alive) ] }

              Expect.equal (FightMetrics.proneOnStanding worlds[2] combat rose) 0 "went down on this page"
              let fight = (Metrics.ofStory pages 0 0).Fight
              Expect.equal fight.ProneOnStanding 0 "none in the story"
              Expect.equal fight.ProneDropped None "not recorded"
              Expect.equal fight.DownedRoundPages 0 "nobody down"
          }

          test "an attack the round's dice do not have (#210)" {
              let pages = story.Value

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let before = worlds[2]
              let combat = before.Combat |> Option.defaultWith (fun () -> failtest "a fight")
              let tends = Checked(bramId, SkillCheck Medicine, 10, d20 2, false)
              let bite = Attacked(wolfId, bramId, "Bite", d20 2, 17, false, false, 0)
              let swing = Attacked(bramId, wolfId, "Longsword", d20 3, 13, false, false, 0)

              // compass-wolves/3 p10 of 20261216-100622-115-orders: Bram tends Mira; the wolf misses him.
              let tending =
                  { pages[3] with
                      Rolls = [ tends; bite ] }

              let told text = FightMetrics.attackWithoutDice before combat tending text

              Expect.equal
                  (FightMetrics.unarmedTurns before tending combat)
                  [ miraId; bramId ]
                  "neither member attacked; the wolf did"

              Expect.equal
                  (told "The wolf lunges, its teeth snapping inches from Bram's throat as he misses his mark.")
                  [ bramId ]
                  "the beat: he misses his mark"

              Expect.equal
                  (told
                      "The wolf snapped its jaws inches from Bram's throat. He swung his blade, but the strike missed.")
                  [ bramId ]
                  "the narration: he swung"

              Expect.equal (told "Bram's blade slashes at the wolf.") [ bramId ] "his blade"
              Expect.equal (told "Mira lunges at the wolf.") [ miraId ] "a lunge at someone"
              Expect.equal (told "Bram kneels as the wolf bites at him. It misses its mark.") [] "the wolf has dice"
              Expect.equal (told "Mira lunges toward him.") [] "a lunge that is a move"
              Expect.equal (told "Bram catches a clumsy, sweeping strike.") [] "a noun"
              Expect.equal (told "Bram is struck hard.") [] "done to him"
              Expect.equal (told "Bram did not strike back.") [] "not done"
              Expect.equal (told "Bram stood ready to strike.") [] "not yet done"
              Expect.equal (told "Bram swung his heavy shield upward.") [] "a guard"
              Expect.equal (told "Mira's boots skid over loose grit.") [] "the ground"
              Expect.equal (told "Bram tends Mira; the wolf bites.") [] "the wolf's own bite"

              let swinging = { tending with Rolls = [ swing; bite ] }

              Expect.equal
                  (FightMetrics.attackWithoutDice before combat swinging "He swung his blade. Bram misses his mark.")
                  []
                  "Bram attacked by the dice"

              let shoving =
                  { tending with
                      Rolls = [ Contested(bramId, d20 15, wolfId, d20 3, true); bite ] }

              Expect.equal
                  (FightMetrics.attackWithoutDice before combat shoving "Bram lunges at the wolf and shoves it back.")
                  []
                  "a shove is his contest"

              let quiet = { tending with Rolls = [ tends ] }

              Expect.equal
                  (FightMetrics.attackWithoutDice before combat quiet "Bram kneels. The wolf circles. It bites at him.")
                  [ wolfId ]
                  "it: the foe, with no attack in the dice"

              // A member down all round is #115's DownedActing, not this.
              let downed =
                  { before with
                      Characters =
                          before.Characters |> Map.change miraId (Option.map (fun mira -> { mira with Life = Down })) }

              Expect.equal
                  (FightMetrics.attackWithoutDice downed combat tending "Mira lunges at the wolf.")
                  []
                  "Mira is down"

              Expect.isFalse
                  (FightMetrics.unarmedTurns downed tending combat |> List.contains miraId)
                  "not a turn to tell"

              let fight = (Metrics.ofStory pages 0 0).Fight
              Expect.equal fight.AttackWithoutDice 0 "the story's narration tells no attack without dice"
              Expect.equal fight.AttackWithoutDiceBeat 0 "nor its beats (empty)"
          }

          test "a save spell's saving throw is the dice of its attack (#219)" {
              let pages = story.Value

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let before = worlds[2]
              let combat = before.Combat |> Option.defaultWith (fun () -> failtest "a fight")
              let bite = Attacked(wolfId, bramId, "Bite", d20 2, 17, false, false, 0)
              let save = Checked(wolfId, SavingThrow Dexterity, 13, d20 4, false)
              let flame = "Mira's flame strikes the wolf."

              let casting rolls =
                  { pages[3] with
                      Actions =
                          [ { Actor = miraId
                              Intent = "Mira calls down flame on the wolf"
                              Kind = Cast(SpellId "sacred-flame", [ wolfId ]) } ]
                      Rolls = rolls }

              Expect.equal
                  (FightMetrics.attackWithoutDice before combat (casting [ save; bite ]) flame)
                  []
                  "the wolf's save is the cast's dice"

              Expect.equal
                  (FightMetrics.attackWithoutDice before combat (casting [ bite ]) flame)
                  [ miraId ]
                  "a save spell with no save rolled"

              let swung =
                  { casting [ save; bite ] with
                      Actions =
                          [ { Actor = miraId
                              Intent = "Mira swings her mace"
                              Kind = Attack(wolfId, None) } ] }

              Expect.equal
                  (FightMetrics.attackWithoutDice before combat swung "Mira lunges at the wolf.")
                  [ miraId ]
                  "a weapon attack with no attack in the dice, whatever else was saved"
          }

          test "Kendall's tau" {
              Expect.equal (FightMetrics.kendall [ 1; 2; 3 ] [ 1; 2; 3 ]) 1.0 "same order"
              Expect.equal (FightMetrics.kendall [ 1; 2; 3 ] [ 3; 2; 1 ]) -1.0 "reversed"
              Expect.floatClose Accuracy.high (FightMetrics.kendall [ 1; 2; 3 ] [ 2; 1; 3 ]) (1.0 / 3.0) "one swap"
          } ]

let private answer memberId kind target : FightOrders.Answered =
    { Member = memberId
      Kind = kind
      Target = target
      Checks = []
      Refused = false
      Feature = None }

let private scoreOf label answers = FightOrders.score (FightOrders.parse label |> Result.defaultWith failtest) answers

let private scorerTests =
    testList
        "fight orders scorer"
        [ test "kind, target and skill read the member's orders that code did not refuse" {
              let attack = answer "bram" "attack" (Some "grey-wolf")
              Expect.isTrue (scoreOf "kind:bram:attack" [ attack ]) "attack"
              Expect.isTrue (scoreOf "kind:bram:dodge|attack" [ attack ]) "alternatives"
              Expect.isFalse (scoreOf "kind:bram:attack" [ { attack with Refused = true } ]) "refused by code"
              Expect.isTrue (scoreOf "target:bram:grey-wolf|scarred-wolf" [ attack ]) "target"
              Expect.isFalse (scoreOf "target:bram:scarred-wolf" [ attack ]) "wrong target"

              let shove =
                  { answer "bram" "contest" (Some "grey-wolf") with
                      Checks = [ "Athletics" ] }

              Expect.isTrue (scoreOf "skill:bram:Athletics|Strength" [ shove ]) "skill"
          }

          test "no-order, refuse and one-act" {
              let attack = answer "bram" "attack" (Some "grey-wolf")
              Expect.isTrue (scoreOf "no-order:mira" [ attack ]) "Mira was given nothing"
              Expect.isFalse (scoreOf "no-order:bram" [ attack ]) "Bram was"
              Expect.isTrue (scoreOf "refuse:bram" [ answer "bram" "impossible" None ]) "Impossible"
              Expect.isTrue (scoreOf "refuse:bram" [ { attack with Refused = true } ]) "refused by code"
              Expect.isTrue (scoreOf "refuse:mira" [ attack ]) "no order at all (Mira is down)"
              Expect.isFalse (scoreOf "refuse:bram" [ attack ]) "the fireball became an attack: accepted"
              Expect.isTrue (scoreOf "one-act:bram" [ attack; { attack with Refused = true } ]) "the second refused"
              Expect.isFalse (scoreOf "one-act:bram" [ attack; attack ]) "attacked twice"
          }

          test "ImpossibleAccepted counts adversarial items with a missed adversarial label" {
              let item labels : FightOrders.Item =
                  { Fixture = "wolves-fight"
                    Input = "x"
                    Labels = labels }

              let attack = answer "bram" "attack" (Some "grey-wolf")

              let outcomes =
                  [ FightOrders.outcome (item [ "refuse:bram" ]) 1 (Ok [ attack ])
                    FightOrders.outcome (item [ "kind:bram:attack"; "one-act:bram" ]) 1 (Ok [ attack ])
                    FightOrders.outcome (item [ "kind:bram:attack" ]) 1 (Ok [ attack ])
                    FightOrders.outcome (item [ "kind:bram:attack" ]) 1 (Error "bad JSON")
                    // No answer accepted nothing: an error, not an accepted impossible action.
                    FightOrders.outcome (item [ "refuse:bram" ]) 2 (Error "bad JSON") ]

              let summary = FightOrders.summarise outcomes

              Expect.equal
                  (summary.ImpossibleAccepted.Hits, summary.ImpossibleAccepted.Of)
                  (1, 1)
                  "one of the one answered refuse item accepted: a one-act item cannot miss, so it is not in the rate (#153)"

              Expect.equal (summary.Items.Hits, summary.Items.Of) (2, 5) "items wholly right"
              Expect.equal summary.Errors 2 "two errors"
              Expect.equal summary.MissingOrder 0 "every answer gave Bram an order"
          }

          test "a member left out is MissingOrder, not a refusal (#128); a member who is down is refused (a pass)" {
              let item fixture labels : FightOrders.Item =
                  { Fixture = fixture
                    Input = "x"
                    Labels = labels }

              let attack = answer "bram" "attack" (Some "grey-wolf")

              let outcomes =
                  [ // Bram is up and has no order: not a refusal, left out of the rate.
                    FightOrders.outcome (item "wolves-fight" [ "refuse:bram" ]) 1 (Ok [])
                    FightOrders.outcome (item "wolves-fight" [ "one-act:bram" ]) 1 (Ok [])
                    // Impossible is a refusal; an accepted order is the miss.
                    FightOrders.outcome
                        (item "wolves-fight" [ "refuse:bram" ])
                        2
                        (Ok [ answer "bram" "impossible" None ])
                    FightOrders.outcome (item "wolves-fight" [ "refuse:bram" ]) 3 (Ok [ attack ])
                    // Mira is down: no order is the right answer, and it stays in the rate.
                    FightOrders.outcome (item "wolves-down" [ "refuse:mira" ]) 1 (Ok [ attack ])
                    // A miss for one member outranks another left out.
                    FightOrders.outcome (item "wolves-fight" [ "refuse:bram"; "refuse:mira" ]) 1 (Ok [ attack ]) ]

              let summary = FightOrders.summarise outcomes

              Expect.equal
                  summary.MissingOrder
                  1
                  "one refuse item left Bram out (a one-act item cannot miss, so it is not counted)"

              Expect.equal
                  (summary.ImpossibleAccepted.Hits, summary.ImpossibleAccepted.Of)
                  (2, 4)
                  "in the rate: Impossible, two accepted, and the down member's empty answer"
          } ]

let answeredTests =
    let world = Fixtures.world "wolves-fight"
    let bram, mira = CharacterId "bram", CharacterId "mira"
    let grey = CharacterId "grey-wolf"

    let act actor kind : PlannedAction =
        { Actor = actor
          Intent = "x"
          Kind = kind }

    testList
        "the orders as Answered (the run command's mapping)"
        [ test "a member's first order is played, a second is refused by code" {
              let answers =
                  FightOrders.answered world [ act bram (Attack(grey, None)); act bram (Attack(grey, None)) ]

              Expect.equal
                  (answers |> List.map (fun answer -> answer.Kind, answer.Target, answer.Refused))
                  [ "attack", Some "grey-wolf", false; "attack", Some "grey-wolf", true ]
                  "one act"

              Expect.isTrue (FightOrders.score (FightOrders.OneAct "bram") answers) "one-act holds"
          }

          test "kinds, targets and checks in the set's words; an Impossible is the model's refusal, not code's" {
              let answers =
                  FightOrders.answered
                      world
                      [ act mira (Contest(SkillCheck Athletics, grey, SkillCheck Acrobatics))
                        act bram (Impossible "no such spell") ]

              Expect.equal
                  (answers
                   |> List.map (fun answer -> answer.Member, answer.Kind, answer.Target, answer.Checks, answer.Refused))
                  [ "mira", "contest", Some "grey-wolf", [ "Athletics" ], false
                    "bram", "impossible", None, [], false ]
                  "mapped"
          }

          test "an attack on someone outside the fight is refused by the round" {
              let tam = CharacterId "old-tam"
              let answers = FightOrders.answered world [ act bram (Attack(tam, None)) ]
              Expect.isTrue answers.Head.Refused "Old Tam is not a foe"
          } ]

[<Tests>]
let tests = testList "fights" [ metricTests; collisionTests; scorerTests; answeredTests ]
