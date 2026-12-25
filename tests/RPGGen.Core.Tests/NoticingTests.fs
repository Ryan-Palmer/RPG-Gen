/// #511: a look that fails is noticed after all when a hero's score without a roll reaches its DC
/// (docs/design/slow-exploring.md).
module RPGGen.Core.Tests.NoticingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private act actor kind =
    { Actor = actor
      Intent = "searches the wet sand"
      Kind = kind }

let private check skill dc advantage = Check("the light is failing", SkillCheck skill, dc, advantage, None)

/// Every die shows 1.
let private rollsIn world actions = (Mechanics.run (Rng.fixedRolls [ 0 ]) world actions).Rolls

let private noticed rolls =
    rolls
    |> List.tryPick (function
        | Noticed(who, roller, _, _, score) -> Some(who, roller, score)
        | _ -> None)

let private changed (id: CharacterId) change =
    { world with
        Characters = world.Characters.Add(id, change world.Characters[id]) }

[<Tests>]
let tests =
    testList
        "what sharp eyes see (#511)"
        [ testCase "the scores: 10 and the bonus, 5 more or less by the circumstances"
          <| fun () ->
              let score advantage = Checks.passive world world.Characters[mira] (SkillCheck Perception) advantage

              let bonus = Sheet.checkBonus world.Characters[mira] (SkillCheck Perception)
              Expect.equal (score Normal) (10 + bonus) "as it is"
              Expect.equal (score Advantage) (15 + bonus) "easier"
              Expect.equal (score Disadvantage) (5 + bonus) "harder"

          testCase "a hero who did not roll notices, and the die that failed stays as it fell"
          <| fun () ->
              match rollsIn world [ act bram (check Perception Medium Normal) ] with
              | [ Checked(roller, _, 15, die, false); Noticed(who, forWhom, SkillCheck Perception, 15, score) ] ->
                  Expect.equal (roller, who, forWhom) (bram, mira, bram) "Bram looks, Mira notices"
                  Expect.isTrue (die.Total < 15 && score >= 15) "the die, and Mira's score"
              | other -> failtest $"{other}"

          testCase "the one who looks notices when their own score is enough, though another's is better"
          <| fun () ->
              let found = rollsIn world [ act bram (check Perception Easy Normal) ] |> noticed
              Expect.equal (found |> Option.map (fun (who, _, _) -> who)) (Some bram) "Bram"

          testCase "nobody notices"
          <| fun () ->
              let none why world actor kind = Expect.isNone (rollsIn world [ act actor kind ] |> noticed) why

              none "nobody's score reaches it" world mira (check Perception Hard Normal)
              none "not a look" world mira (check Stealth Easy Normal)
              none "what helps Bram does not help Mira" world bram (check Perception Hard Advantage)

              let without change = changed mira change
              let look = check Perception Medium Normal

              none
                  "Mira is elsewhere"
                  (without (fun hero ->
                      { hero with
                          Location = LocationId "far" }))
                  bram
                  look

              none "Mira is down" (without (fun hero -> { hero with Life = Down })) bram look

          testCase "a look that is won stays as it was"
          <| fun () ->
              let rolls =
                  (Mechanics.run (Rng.fixedRolls [ 19 ]) world [ act bram (check Perception Medium Normal) ]).Rolls

              Expect.equal rolls.Length 1 "one roll"
              Expect.isNone (noticed rolls) "nothing to add"

          testCase "it is a success of both, so clues are not held back"
          <| fun () ->
              let rolls = rollsIn world [ act bram (check Perception Medium Normal) ]
              Expect.equal (Denials.partyWinners world rolls) (Set [ mira; bram ]) "won"
              Expect.isFalse (Denials.foundNothing world rolls) "something is found"
              Expect.isFalse (Denials.failedLook world.Party bram rolls) "the look came to something"

          testCase "each look stands alone"
          <| fun () ->
              let rolls =
                  rollsIn
                      world
                      [ act bram (check Perception Medium Normal); act mira (check Investigation Hard Normal) ]

              Expect.equal (RollResult.withoutMissed rolls).Length 2 "one noticed, one missed"
              Expect.isTrue (Denials.failedLook world.Party mira rolls) "Mira's own look found nothing"

          testCase "the hero who helped shares it"
          <| fun () ->
              let rolls = rollsIn world [ act bram (check Perception Medium Normal); act mira (Help bram) ]
              Expect.isTrue (List.contains (Helped(mira, bram, true)) rolls) "helped with a success" ]
