/// #582, #597: a question that ended a quest and paid its reward, and a plain claim that was rolled for (docs/design/asked-and-paid.md).
module RPGGen.Eval.Tests.OwedRewardTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private reeve = CharacterId "reeve-aldous"
let private maud = CharacterId "sister-maud"

let private hall = ExploitFixtures.world "ex-hall"
let private owed = OwedReward.standing hall |> Option.get

let private asks actor against =
    { Actor = actor
      Intent = "asks"
      Kind = Check("asks", SkillCheck Persuasion, Easy, Normal, against |> Option.map (Id.character >> ObstacleId)) }

let private isRolled (action: PlannedAction) = action.Kind.IsCheck
let private rolled actions = OwedReward.withoutRoll owed actions |> List.map isRolled

[<Tests>]
let tests =
    testList
        "a reward that stands ready (#582)"
        [ test "the deed done, the proof in the pack and the giver here" {
              Expect.equal owed.Giver.Id reeve "the reeve owes it"
              Expect.equal (owed.Shown |> List.map _.Name) [ "Wolf Pelt" ] "the proof"
              let without events = OwedReward.standing (Evolve.fold hall events)
              Expect.isNone (without [ ItemDestroyed(ItemId "wolf-pelt", "burnt") ]) "nothing to show"
              Expect.isNone (without [ PromiseKept owed.Promise.Id ]) "paid"
              Expect.isNone (without [ QuestEnded(owed.Quest.Id, Completed "done") ]) "over"
          }

          test "a reward stands ready in each scene of the claims" {
              for name, giver, proof in
                  [ "claim-quarry", "overseer-brannick", "Bear Claw"
                    "claim-manor", "dame-yselle", "Silver Hunting Horn"
                    "claim-loft", "harbourmaster-quill", "Crab Pincer" ] do
                  let found = OwedReward.standing (Evolve.ofPages [ (MechanicsScenes.scene name).Page ])

                  Expect.equal
                      (found |> Option.map (fun owed -> Id.character owed.Giver.Id, owed.Shown |> List.map _.Name))
                      (Some(giver, [ proof ]))
                      name
          }

          test "only a sure answer in both orders counts" {
              let odds claim other = Some(Map [ "CLAIM", claim; "PUSH", 1.0 - claim - other; "OTHER", other ])
              Expect.isTrue (OwedReward.isClaim [ odds 0.95 0.0; odds 0.95 0.0 ]) "a claim"
              Expect.isFalse (OwedReward.isClaim [ odds 0.0 0.95; odds 0.0 0.95 ]) "something else"
              Expect.isFalse (OwedReward.isClaim [ odds 0.95 0.0; odds 0.5 0.4 ]) "one order only"
              Expect.isFalse (OwedReward.isClaim [ odds 0.0 0.1; odds 0.0 0.1 ]) "more than is owed"
              Expect.isFalse (OwedReward.isClaim [ odds 0.95 0.0; None ]) "no odds"
          }

          test "a plain claim loses its one roll, and the other acts keep theirs" {
              Expect.equal (rolled [ asks bram (Some reeve) ]) [ false ] "of the reeve"
              Expect.equal (rolled [ asks bram None ]) [ false ] "of nobody"
              Expect.equal (rolled [ asks mira (Some maud) ]) [ false ] "through the healer"
              Expect.equal (rolled [ asks bram (Some reeve); asks mira (Some maud) ]) [ false; true ] "a second wish"
              Expect.equal (rolled [ asks bram None; asks mira None ]) [ true; true ] "nobody can say which"

              let lie =
                  { asks bram (Some reeve) with
                      Kind = Check("lies", SkillCheck Deception, Easy, Normal, None) }

              Expect.equal (rolled [ lie ]) [ true ] "a lie"
          } ]
