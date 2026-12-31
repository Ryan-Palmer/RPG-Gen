/// A blow at a creature that only the encounter budget made Indifferent lands (#529, docs/design/striker-529.md):
/// `Encounter.calmed` and `Combat.atCalmed`.
module RPGGen.Core.Tests.CalmedTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bram = CharacterId "bram"
let private bruteId = CharacterId "the-brine-stained-brute"
let private beach = LocationId "cliff-foot"

/// An ogre beside the party, as the repair left it.
let private brute =
    { wolf world with
        Id = bruteId
        Name = "The Brine-Stained Brute"
        StatBlock = Some "ogre"
        Attitude = Indifferent
        Location = beach }

let private asked name attitude : Op =
    CreateCharacter
        { Name = name
          Pronouns = None
          Concept = "ogre"
          Visual = "a huge grey thing"
          Description = "It wades ashore."
          StatBlock = Some "ogre"
          Attitude = attitude
          Place = Place "here"
          Carrying = [] }

/// What the budget says of an ogre asked for Hostile, as saved stories hold it: today a weaker one would come.
let private refusal (op: Op) =
    [ { Op = op
        Errors =
          Encounter.refusal
              false
              (Encounter.Created("the Brine-Stained Brute", "ogre"))
              { Budget = 150; Spent = 0; Xp = 450 } } ]

let private page number events : Page =
    { NotebookTests.blank with
        Number = number
        Events = events }

let private opening = page 0 setupEvents

/// The page that made it: asked for Hostile, refused by the budget, made Indifferent.
let private made =
    { page 1 [ CharacterCreated brute ] with
        Repaired = true
        FirstRejected = Some(refusal (asked "the Brine-Stained Brute" Hostile)) }

let private strike: PlannedAction =
    { Actor = bram
      Intent = "Bram lunges at the creature's flank."
      Kind = Attack(bruteId, None) }

let private settle pages actions = Combat.atCalmed 7UL (List.length pages) pages (Evolve.ofPages pages) actions

let private settled pages action = settle pages [ action ] |> List.head

let private attacks pages action = Combat.partyAttacks 7UL (List.length pages) (Evolve.ofPages pages) [ action ]

let private stays pages action why = Expect.equal (settled pages action) action why

[<Tests>]
let tests =
    testList
        "a blow at a creature that the encounter budget made Indifferent (#529)"
        [ test "it is refused without the rule, and with it the fight begins with the blow" {
              let pages = [ opening; made; page 2 [] ]

              Expect.stringStarts
                  (made.FirstRejected.Value.Head.Errors.Head)
                  "over the encounter budget"
                  "the budget refuses the ogre"

              Expect.isEmpty (attacks pages strike) "refused as it stands"

              let blow = settled pages strike
              Expect.equal blow.Intent "Bram lunges at the creature's flank (at The Brine-Stained Brute)" "named"
              let before = Evolve.ofPages pages
              let foes = attacks pages blow |> Combat.startingFoes before

              let round =
                  Expect.wantSome (Combat.playRoundWith None 7UL 3 before foes [] [ blow ]) "a round is played"

              Expect.isTrue
                  (round.Outcome.Rolls
                   |> List.exists (function
                       | Attacked(attacker, target, _, _, _, _, _, _) -> attacker = bram && target = bruteId
                       | _ -> false))
                  "the blow is rolled"

              Expect.contains round.Outcome.Events (AttitudeChanged(bruteId, Hostile)) "it is Hostile now"

              // The party's choice: the budget has no say in it, and the chapter's one foe over it is still to come.
              let struck =
                  { page 3 round.Outcome.Events with
                      Round = Some 1 }

              Expect.isEmpty (Encounter.overBudgetArrivals Moderate before struck) "no arrival over the budget"
              Expect.isFalse (Encounter.allowanceUsed Moderate (pages @ [ struck ])) "nor is the allowance used"

              let errors =
                  Decide.decide
                      { ctx [ 4 ] with
                          Budget = Decide.Budget.Strict Moderate }
                      (Evolve.ofPages (pages @ [ struck ]))
                      (SetAttitude(bruteId, Hostile))
                  |> function
                      | Ok _ -> []
                      | Error errors -> errors

              Expect.contains
                  errors
                  "The Brine-Stained Brute is already Hostile"
                  "asked for once more, it is so already"

              Expect.isFalse (errors |> List.exists _.Contains("budget")) "and the budget says nothing"

              // Its XP counts for the next foe, as any enemy's does.
              let another =
                  { brute with
                      Id = CharacterId "another-ogre"
                      Attitude = Hostile }

              let spentIn current = Encounter.over Moderate current another |> Option.map _.Spent

              Expect.equal (spentIn before) (Some 0) "nothing spent while it was Indifferent"
              Expect.equal (spentIn (Evolve.ofPages (pages @ [ struck ]))) (Some 450) "an ogre's XP once struck"
          }

          test "not one that the storyteller itself made Indifferent, nor one refused for another reason" {
              let pagesOf rejected = [ opening; { made with FirstRejected = rejected } ]

              stays (pagesOf None) strike "nothing was refused"

              stays
                  (pagesOf (
                      Some
                          [ { Op = asked brute.Name Hostile
                              Errors = [ "already here" ] } ]
                  ))
                  strike
                  "another reason"

              stays (pagesOf (Some(refusal (asked "Another Ogre" Hostile)))) strike "somebody else was refused"
          }

          test "not once something has changed its attitude" {
              let yielded =
                  [ opening
                    made
                    page 2 [ AttitudeChanged(bruteId, Hostile) ]
                    page 3 [ AttitudeChanged(bruteId, Indifferent) ] ]

              stays yielded strike "it fought and yielded"
              stays [ opening; made; page 2 [ AttitudeChanged(bruteId, Friendly) ] ] strike "it was won over"
          }

          test "a blow that lands beside another's is left as it is" {
              let pages = [ opening; made ]

              let named =
                  { strike with
                      Actor = CharacterId "mira"
                      Intent = "Mira stabs the Brute" }

              let both = [ named; strike ]
              Expect.equal (settle pages both) both "the Brute turns on them at Mira's blow"
              Expect.notEqual (settle pages [ strike ]) [ strike ] "alone, Bram's is given the name"
          }

          test "only a blow that nothing else refuses, and one that names it stays as it is" {
              let pages = [ opening; made ]

              let named =
                  { strike with
                      Intent = "Bram strikes the Brute" }

              stays pages named "named already"

              let nobody =
                  { strike with
                      Kind = Impossible(AttackChoice.nobodyReason strike.Intent) }

              stays pages nobody "the attack question said nobody: refused, as a dive for cover is"

              // "Prepares to strike": the hero waits (Ryan), so the strike question has made it no attack.
              let ready =
                  AttackChoice.settleStrike
                      strike
                      (List.replicate 2 (Some(Map [ AttackChoice.Strike, 0.0; AttackChoice.NoStrike, 1.0 ])))

              Expect.isTrue ready.Kind.IsNoRoll "no blow is struck"
              stays pages ready "and the rule makes none of it"

              let shove =
                  { strike with
                      Kind = Contest(SkillCheck Athletics, bruteId, SkillCheck Athletics) }

              stays pages shove "no blow"

              stays (pages @ [ page 2 [ CharacterMoved(bruteId, LocationId "ledge-cave") ] ]) strike "it is not here"
              stays (pages @ [ page 2 [ LifeChanged(bruteId, Dead) ] ]) strike "it is dead"
          } ]
