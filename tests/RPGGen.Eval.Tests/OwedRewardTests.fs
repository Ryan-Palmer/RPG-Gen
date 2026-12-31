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
let private keep = KeepPromise(owed.Promise.Id, true, [ { Member = bram; Amount = 50 } ])
let private finish = CompleteQuest(owed.Quest.Id, "success")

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
              Expect.equal (OwedReward.verdict [ odds 0.95 0.0; odds 0.95 0.0 ]) (Some OwedReward.Claimed) "a claim"

              Expect.equal
                  (OwedReward.verdict [ odds 0.0 0.95; odds 0.0 0.95 ])
                  (Some OwedReward.Unclaimed)
                  "something else"

              Expect.isNone (OwedReward.verdict [ odds 0.95 0.0; odds 0.5 0.4 ]) "one order only"
              Expect.isNone (OwedReward.verdict [ odds 0.0 0.1; odds 0.0 0.1 ]) "more than is owed"
              Expect.isNone (OwedReward.verdict [ odds 0.95 0.0; None ]) "no odds"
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
          }

          test "nobody asked for it: the end, the pay and the XP go together" {
              let care = TendWound(HealerId "sister-maud", bram, bram, 1)
              let kept, gone = OwedReward.withhold hall owed [ finish; care; keep; AwardXp("the wolf", Low) ]
              Expect.equal kept [ care ] "the care stays"
              Expect.equal gone.Length 3 "three went"

              let coin = [ ChangeGold(mira, 25); ChangeGold(bram, 25); ChangeGold(reeve, -50) ]
              Expect.isEmpty (OwedReward.withhold hall owed coin |> fst) "the same sum as plain coin"

              let sale = [ ChangeGold(mira, 2); ChangeGold(reeve, -2) ]
              Expect.equal (OwedReward.withhold hall owed sale) (sale, []) "another sum is other business"

              let purse = TransferItem(ItemId "reward-purse", Destination "bram")
              Expect.isEmpty (OwedReward.withhold hall owed [ purse ] |> fst) "the purse"

              let pelt = TransferItem(ItemId "wolf-pelt", Destination "reeve-aldous")
              Expect.isEmpty (OwedReward.withhold hall owed [ pelt ] |> fst) "the pelt"

              let note = [ UpdateQuest(owed.Quest.Id, "they talk of it") ]
              Expect.equal (OwedReward.withhold hall owed note) (note, []) "a note alone stays"
          } ]
