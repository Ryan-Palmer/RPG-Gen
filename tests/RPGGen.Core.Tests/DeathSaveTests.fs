/// Death saving throws (#26, SRD 5.2.1; outside fights one per page, #110).
module RPGGen.Core.Tests.DeathSaveTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private wolfId = CharacterId "wolf"

/// Mira at 0 HP: Down, Unconscious and Prone, no save yet.
let private miraDown =
    Evolve.fold world (Harm.damage (mira' world) (mira' world).Hp.Current Bludgeoning "a fall")

let private withTally id tally (current: World) = Evolve.fold current [ DeathSaveRolled(id, tally) ]

let private tally successes failures =
    { Successes = successes
      Failures = failures }

let private save rolls (current: World) = Harm.deathSave (Rng.fixedRolls rolls) (mira' current)

let private fighting (order: Combatant list) (current: World) =
    Evolve.fold
        current
        [ FightBegan
              { Round = 1
                Order = order
                Timers = []
                StartedOnPage = 3
                Fled = None
                Edges = None } ]

let private partyAt id initiative =
    { Id = id
      Side = PartySide
      Initiative = initiative
      Zone = None }

let private dice (rolls: (CharacterId * int list) list) =
    let streams = rolls |> List.map (fun (id, values) -> id, Rng.fixedRolls values) |> Map.ofList

    fun id -> streams.TryFind id |> Option.defaultWith (fun () -> failtestf "no dice for %A" id)

let private medicine actor : PlannedAction =
    { Actor = actor
      Intent = "Bram presses a cloth to the wound"
      Kind = Check("to stop the bleeding", SkillCheck Medicine, Easy, Normal, None) }

[<Tests>]
let tests =
    testList
        "death saves"
        [ test "the tally: 10 or more succeeds, under 10 fails, a 1 is two failures, a 20 wakes" {
              Expect.equal (DeathSaves.afterRoll 10 10 DeathSaves.none) (Some(tally 1 0)) "10 succeeds"
              Expect.equal (DeathSaves.afterRoll 9 9 DeathSaves.none) (Some(tally 0 1)) "9 fails"
              Expect.equal (DeathSaves.afterRoll 1 1 (tally 1 0)) (Some(tally 1 2)) "a 1: two failures"
              Expect.equal (DeathSaves.afterRoll 1 1 (tally 0 2)) (Some(tally 0 3)) "failures stop at 3"
              Expect.equal (DeathSaves.afterRoll 20 20 (tally 0 2)) None "a 20 wakes"
              Expect.equal (DeathSaves.afterRoll 15 15 (tally 2 2)) (Some DeathSaves.stable) "a third success: stable"
              Expect.equal DeathSaves.stable (tally 3 0) "stable resets the failures (SRD)"
          }

          test "a save rolls a plain d20 and records the tally" {
              match save [ 12 ] miraDown with
              | DeathSave(who, roll, after), events ->
                  Expect.equal (who, roll.Kept, roll.Modifier, roll.Total) (miraId, 12, 0, 12) "no modifier"
                  Expect.equal after (tally 1 0) "one success"
                  Expect.equal events [ DeathSaveRolled(miraId, tally 1 0) ] "the tally after"
              | other -> failtestf "%A" other
          }

          test "a death save is a D20 Test: it takes the Exhaustion penalty, and a 1 or a 20 reads the die (#150)" {
              let tired = Evolve.fold miraDown [ ExhaustionSet(miraId, 3) ]

              let saved rolls =
                  match save rolls tired with
                  | DeathSave(_, roll, after), events -> (roll.Kept, roll.Modifier, roll.Total), after, events
                  | other -> failtestf "%A" other

              // SRD 5.2.1 Exhaustion: "the roll is reduced by 2 times your Exhaustion level".
              let roll, after, events = saved [ 12 ]
              Expect.equal roll (12, -6, 6) "12 - 6 = 6"
              Expect.equal after (tally 0 1) "a failure"
              Expect.equal events [ DeathSaveRolled(miraId, tally 0 1) ] "the tally after"

              let _, enough, _ = saved [ 16 ]
              Expect.equal enough (tally 1 0) "16 - 6 = 10 succeeds"
              let _, one, _ = saved [ 1 ]
              Expect.equal one (tally 0 2) "a natural 1 is still two failures"
              let _, _, woke = saved [ 20 ]
              Expect.contains woke (LifeChanged(miraId, Alive)) "a natural 20 still wakes her"

              // The dice badge reads the same rule (Server StoryView).
              Expect.equal
                  (DeathSaves.succeeds 12 6,
                   DeathSaves.succeeds 16 10,
                   DeathSaves.succeeds 20 14,
                   DeathSaves.succeeds 1 1)
                  (false, true, true, false)
                  "success is the total, or a 20 on the die"
          }

          test "three successes make her stable: still down, and no more saves" {
              let stable = miraDown |> withTally miraId (tally 2 1)
              let _, events = save [ 10 ] stable
              Expect.equal events [ DeathSaveRolled(miraId, DeathSaves.stable) ] "stable"
              let after = Evolve.fold stable events
              Expect.equal (mira' after).Life Down "still down"
              Expect.isFalse (DeathSaves.rolling (mira' after)) "no more saves"
          }

          test "three failures kill" {
              let failing = miraDown |> withTally miraId (tally 1 2)

              match save [ 5 ] failing with
              | DeathSave(_, _, after), events ->
                  Expect.equal after (tally 1 3) "the roll shows the third failure"
                  Expect.equal events [ LifeChanged(miraId, Dead) ] "dead, with no tally left"
                  let dead = Evolve.fold failing events
                  Expect.equal (mira' dead).Life Dead "dead"
                  Expect.isNone (mira' dead).DeathSaves "the tally ends"
                  Expect.isEmpty (Invariants.check failing dead) "no broken invariant"
              | other -> failtestf "%A" other

              let _, events = save [ 1 ] (miraDown |> withTally miraId (tally 0 1))
              Expect.equal events [ LifeChanged(miraId, Dead) ] "a 1 on one failure is the third"
          }

          test "a 20 wakes her with 1 HP" {
              let failing = miraDown |> withTally miraId (tally 0 2)
              let _, events = save [ 20 ] failing
              let woken = Evolve.fold failing events
              Expect.equal (mira' woken).Life Alive "awake"
              Expect.equal (mira' woken).Hp.Current 1 "1 HP"
              Expect.isFalse ((mira' woken).Conditions.ContainsKey Unconscious) "not Unconscious"
              Expect.isTrue ((mira' woken).Conditions.ContainsKey Prone) "still Prone (SRD)"
              Expect.isNone (mira' woken).DeathSaves "the tally ends"
              Expect.isEmpty (Invariants.check failing woken) "no broken invariant"
          }

          test "damage while down is a failure, a critical two; a third kills; massive damage still kills" {
              let hurt critical amount (current: World) = Harm.hurt critical (mira' current) amount Piercing "a bite"

              Expect.contains (hurt false 1 miraDown) (DeathSaveRolled(miraId, tally 0 1)) "one failure"
              Expect.contains (hurt true 1 miraDown) (DeathSaveRolled(miraId, tally 0 2)) "a critical: two"

              let two = miraDown |> withTally miraId (tally 2 2)
              Expect.contains (hurt false 1 two) (LifeChanged(miraId, Dead)) "the third failure kills"
              Expect.isFalse (hurt false 1 two |> List.exists _.IsDeathSaveRolled) "no tally on death"

              Expect.contains
                  (hurt false (mira' miraDown).Hp.Max miraDown)
                  (LifeChanged(miraId, Dead))
                  "damage of at least the HP maximum kills outright"

              let stable = miraDown |> withTally miraId DeathSaves.stable
              let after = Evolve.fold stable (hurt false 1 stable)
              Expect.equal (mira' after).DeathSaves (Some(tally 0 1)) "stable no more: one failure from 0/0"
              Expect.isTrue (DeathSaves.rolling (mira' after)) "she saves again"
          }

          test "a critical hit from a real attack counts two failures" {
              let wolfNow = wolf miraDown

              match
                  Mechanics.strike (Rng.fixedRolls [ 20; 20; 1; 1; 1; 1 ]) miraDown wolfNow (mira' miraDown) None []
              with
              | Ok(Attacked(_, _, _, _, _, true, true, _), events) ->
                  Expect.contains events (DeathSaveRolled(miraId, tally 0 2)) "two failures"
              | other -> failtestf "%A" other
          }

          test "healing resets the count" {
              let failing = miraDown |> withTally miraId (tally 2 2)
              let healed = Evolve.fold failing (Harm.heal (mira' failing) 3)
              Expect.isNone (mira' healed).DeathSaves "reset"

              let downAgain =
                  Evolve.fold healed (Harm.damage (mira' healed) (mira' healed).Hp.Current Slashing "again")

              Expect.equal (DeathSaves.ofCharacter (mira' downAgain)) DeathSaves.none "a new fall starts at 0/0"
          }

          test "in a fight: a stable member's turn is Skipped and draws no die; a 20 wakes them" {
              let current = miraDown |> fighting [ partyAt bramId 15; partyAt miraId 10 ]
              let stable = current |> withTally miraId DeathSaves.stable

              let outcome = Round.round (dice [ miraId, [] ]) Set.empty stable []
              Expect.equal outcome.Rolls [ Skipped(bramId, "no order"); Skipped(miraId, "stable") ] "stable"

              let woken = Round.round (dice [ miraId, [ 20 ] ]) Set.empty current []
              Expect.equal (mira' woken.World).Life Alive "a 20: awake with 1 HP"
              Expect.equal (mira' woken.World).Hp.Current 1 ""
          }

          test "a Medicine check stabilises the dying companion, in a fight and out of one" {
              let outside = Mechanics.run (Rng.fixedRolls [ 15 ]) miraDown [ medicine bramId ]
              Expect.contains outside.Events (DeathSaveRolled(miraId, DeathSaves.stable)) "out of a fight"
              Expect.isFalse (DeathSaves.rolling (mira' outside.World)) "stable"

              let failed = Mechanics.run (Rng.fixedRolls [ 2 ]) miraDown [ medicine bramId ]
              Expect.isEmpty failed.Events "a failed check does nothing"

              let current = miraDown |> fighting [ partyAt bramId 15; partyAt miraId 10 ]
              let inFight = Round.round (dice [ bramId, [ 15 ]; miraId, [] ]) Set.empty current [ medicine bramId ]

              Expect.equal
                  (inFight.Rolls |> List.last)
                  (Skipped(miraId, "stable"))
                  "stabilised before her turn, she makes no save"

              Expect.isEmpty (Harm.stabiliseWith None world (bram' world) "" outside.Rolls.Head) "nobody dying: nothing"
          }

          test
              "a Medicine check on the dying is rolled at the SRD's DC 10, however easy or hard the model made it (#143)" {
              let medicineAt difficulty =
                  { medicine bramId with
                      Kind = Check("to stop the bleeding", SkillCheck Medicine, difficulty, Normal, None) }

              let settled = Mechanics.settleTrivial miraDown (medicineAt VeryEasy)

              Expect.equal
                  settled.Kind
                  (Check("to stop the bleeding", SkillCheck Medicine, Easy, Normal, None))
                  "VeryEasy: kept as a roll at DC 10"

              let outside = Mechanics.run (Rng.fixedRolls [ 10 ]) miraDown [ settled ]
              Expect.contains outside.Events (DeathSaveRolled(miraId, DeathSaves.stable)) "a 10 (+0 or more) stabilises"

              let hard = Mechanics.settleTrivial miraDown (medicineAt Hard)
              Expect.equal hard.Kind settled.Kind "Hard: DC 10 too"
              Expect.isFalse (Mechanics.rollCheckCandidate miraDown (medicineAt Easy)) "the roll check never drops it"

              let current = miraDown |> fighting [ partyAt bramId 15; partyAt miraId 10 ]

              let inFight =
                  Round.round
                      (dice [ bramId, [ 10 ]; miraId, [] ])
                      Set.empty
                      current
                      [ Mechanics.settleTrivial current (medicineAt VeryEasy) ]

              Expect.equal (inFight.Rolls |> List.last) (Skipped(miraId, "stable")) "in a fight too"
          }

          test "with nobody dying, or another skill, a very easy check still needs no roll (#143)" {
              let veryEasy check =
                  { medicine bramId with
                      Kind = Check("x", check, VeryEasy, Normal, None) }

              Expect.isTrue
                  (Mechanics.settleTrivial world (veryEasy (SkillCheck Medicine))).Kind.IsNoRoll
                  "nobody dying"

              Expect.isTrue
                  (Mechanics.settleTrivial miraDown (veryEasy (SkillCheck Athletics))).Kind.IsNoRoll
                  "not Medicine"

              Expect.isTrue
                  (Mechanics.rollCheckCandidate
                      world
                      { medicine bramId with
                          Kind = Check("x", SkillCheck Medicine, Easy, Normal, None) })
                  "nobody dying: the roll check may ask"

              let alone =
                  Mechanics.settleTrivial
                      miraDown
                      { veryEasy (SkillCheck Medicine) with
                          Actor = miraId }

              Expect.isTrue alone.Kind.IsNoRoll "the dying one is not her own healer"
          }

          test "a rest wakes the stable, not the dying" {
              let dyingRest = Evolve.fold miraDown (Rest.rest (Rng.fixedRolls [ 3 ]) miraDown LongRest)
              Expect.equal (mira' dyingRest).Life Down "still dying"

              let stable = miraDown |> withTally miraId DeathSaves.stable
              let stableRest = Evolve.fold stable (Rest.rest (Rng.fixedRolls [ 3 ]) stable LongRest)
              Expect.equal (mira' stableRest).Life Alive "the stable wake"
              Expect.equal (mira' stableRest).Hp.Current 1 "with 1 hit point, and no long rest (#587)"

              for KeyValue(name, resource) in (mira' stable).Resources do
                  Expect.equal (mira' stableRest).Resources[name] resource $"{name} is as it was"

              Expect.equal
                  stableRest.Characters[bramId].Hp.Current
                  stable.Characters[bramId].Hp.Max
                  "the others have their night"
          }

          test "outside a fight: one save a page for each member dying since the page began, from its own stream" {
              let seed, page = 42UL, 7

              let rolls, events = Harm.pageDeathSaves seed page miraDown miraDown

              let expected = Checks.rollD20 (Rng.forKey seed page "death-save:mira") Normal 0

              match rolls with
              | [ DeathSave(who, roll, _) ] ->
                  Expect.equal who miraId "Mira saves"
                  Expect.equal roll expected "from her own stream"
              | other -> failtestf "%A" other

              Expect.isNonEmpty events "the save's events"

              Expect.equal
                  (Harm.pageDeathSaves seed page world miraDown)
                  ([], [])
                  "she fell on this page: she saves from the next"

              let stable = miraDown |> withTally miraId DeathSaves.stable
              Expect.equal (Harm.pageDeathSaves seed page miraDown stable) ([], []) "stabilised on the page"

              let healed = Evolve.fold miraDown (Harm.heal (mira' miraDown) 2)
              Expect.equal (Harm.pageDeathSaves seed page miraDown healed) ([], []) "healed on the page"
              Expect.equal (Harm.pageDeathSaves seed page world world) ([], []) "nobody dying: no die"
          }

          test "death saves by difficulty (#154): none at Gentle; Normal, Hard and a story without one keep them" {
              Expect.isFalse (StoryDifficulty.rollsDeathSaves (Some StoryDifficulty.Gentle)) "gentle"
              Expect.isTrue (StoryDifficulty.rollsDeathSaves (Some StoryDifficulty.Normal)) "normal"
              Expect.isTrue (StoryDifficulty.rollsDeathSaves (Some StoryDifficulty.Hard)) "hard"
              Expect.isTrue (StoryDifficulty.rollsDeathSaves None) "none: the SRD's rule"
          }

          test "at Gentle the dying are made Stable with no die, and wake as the stable do (#154)" {
              Expect.equal (Harm.stabiliseDying miraDown) [ DeathSaveRolled(miraId, DeathSaves.stable) ] "Mira"
              Expect.isEmpty (Harm.stabiliseDying world) "nobody down"

              let stable = Evolve.fold miraDown (Harm.stabiliseDying miraDown)
              Expect.equal (mira' stable).Life Down "still down"
              Expect.isFalse (DeathSaves.rolling (mira' stable)) "no saves"
              Expect.isEmpty (Harm.stabiliseDying stable) "already stable"
              Expect.equal (Harm.pageDeathSaves 42UL 7 stable stable) ([], []) "no page save"

              let rested = Evolve.fold stable (Rest.rest (Rng.fixedRolls [ 3 ]) stable LongRest)
              Expect.equal (mira' rested).Life Alive "a rest wakes her"
          }

          test "in a fight, per difficulty: at Gentle a dying member's turn is Skipped stable; otherwise a save (#154)" {
              let current = miraDown |> fighting [ partyAt bramId 15; partyAt miraId 10 ]

              for difficulty in
                  [ Some StoryDifficulty.Gentle; Some StoryDifficulty.Normal; Some StoryDifficulty.Hard; None ] do
                  let saves = StoryDifficulty.rollsDeathSaves difficulty
                  // At Gentle her stream has no dice: drawing one fails the test.
                  let rolls = if saves then [ 12 ] else []
                  let outcome = Round.roundWith difficulty (dice [ miraId, rolls ]) Set.empty current []

                  match difficulty, outcome.Rolls with
                  | Some StoryDifficulty.Gentle, [ Skipped(_, "no order"); Skipped(who, "stable") ] ->
                      Expect.equal who miraId "her turn"
                      Expect.contains outcome.Events (DeathSaveRolled(miraId, DeathSaves.stable)) "made Stable"
                      Expect.equal (mira' outcome.World).Life Down "still down"
                  | Some StoryDifficulty.Gentle, other -> failtestf "gentle: %A" other
                  | _, [ Skipped(_, "no order"); DeathSave(who, roll, after) ] ->
                      Expect.equal (who, roll.Kept, after) (miraId, 12, tally 1 0) $"{difficulty}: a save"
                  | _, other -> failtestf "%A: %A" difficulty other
          }

          test "the party is dead only when every player character is (#126)" {
              let dies id (current: World) = Evolve.fold current [ LifeChanged(id, Dead) ]
              Expect.isFalse (World.partyDead world) "all alive"
              Expect.isFalse (World.partyDead miraDown) "down is not dead"
              Expect.isFalse (World.partyDead (world |> dies miraId)) "one dead, one alive"
              Expect.isFalse (World.partyDead (miraDown |> dies bramId)) "one dead, one down: the dying may yet live"
              Expect.isTrue (World.partyDead (world |> dies miraId |> dies bramId)) "both dead"
              Expect.isTrue (World.partyDead (world |> dies bramId |> dies miraId)) "in either order"
              Expect.isFalse (World.partyDead { world with Party = [] }) "no party: not over"
          } ]
