/// Gold for hostile people before a fight: all of it moves and they let the party go, or nothing does (#566, #586).
module RPGGen.Core.Tests.TollTests

open Expecto
open RPGGen.Core

let private mira, private bram = CharacterId "mira", CharacterId "bram"
let private rask, private tully = CharacterId "rask", CharacterId "tully"

let private standOff =
    let people, _ =
        Fixture.apply
            Fixture.world
            [ Fixture.npc "Rask" (Some "bandit")
              Fixture.npc "Tully" (Some "bandit-captain")
              Fixture.npc "Corvo" (Some "guard")
              Fixture.npc "Jorn" None ]

    [ GoldChanged(mira, 20 - people.Characters[mira].Purse)
      GoldChanged(bram, 12 - people.Characters[bram].Purse)
      AttitudeChanged(rask, Hostile)
      AttitudeChanged(tully, Hostile)
      AttitudeChanged(CharacterId "corvo", Hostile) ]
    |> Evolve.fold people

let private dice =
    { Faces = [ 12 ]
      Kept = 12
      Modifier = 0
      Total = 12
      Advantage = Normal }

let private roll skill (who: CharacterId) isWon : PlannedAction * RollResult list =
    { Actor = who
      Intent = "sways them"
      Kind = Check("sways them", SkillCheck skill, Medium, Normal, None) },
    [ Checked(who, SkillCheck skill, 15, dice, isWon) ]

let private settle played input ops = Toll.settle standOff standOff played None input ops
let private won = [ roll Persuasion bram true ]
let private lost = [ roll Persuasion bram false ]
let private offer = "Bram offers the men five gold to let us by."

/// Purses of Mira, Bram and Rask, and who is still hostile, once the rules have taken the answer.
let private after (settled: Toll.Settled option) =
    let world, _ = Fixture.apply standOff (settled |> Option.get).Ops
    let gained who = world.Characters[who].Purse - standOff.Characters[who].Purse

    (gained mira, gained bram, gained rask),
    [ rask; tully; CharacterId "corvo" ]
    |> List.map (fun who -> world.Characters[who].Attitude = Hostile)

let private calmed = [ false; false; true ]

[<Tests>]
let tests =
    testList
        "gold before a fight (#566)"
        [ test "the robber's half alone, the hero's half alone, or both: paid once, and the band lets go" {
              for ops in
                  [ [ ChangeGold(rask, 5) ]
                    [ ChangeGold(bram, -5) ]
                    [ ChangeGold(bram, -5); ChangeGold(rask, 5) ]
                    [ ChangeGold(bram, -5); ChangeGold(rask, 5); SetAttitude(rask, Friendly) ] ] do
                  Expect.equal (after (settle won offer ops)) ((0, -5, 5), calmed) $"%A{ops}"
          }

          test "own wordings that pay" {
              for line in
                  [ "Bram pays the toll."
                    "Bram tosses Rask his five gold."
                    "Bram counts the coins into Rask's hand. There. Now go."
                    "Bram bribes them with five gold."
                    "Bram holds out five gold. Will this do?"
                    "Bram throws the gold at their feet." ] do
                  Expect.equal (after (settle [] line [ ChangeGold(rask, 5) ])) ((0, -5, 5), calmed) line
          }

          test "a won offer is taken, though the answer moves no coin; an unwon one is not" {
              Expect.equal (after (settle won offer [])) ((0, -5, 5), calmed) "won"
              Expect.isNone (settle lost offer []) "lost: they refuse, as the page has it"
              Expect.isNone (settle [] offer []) "no roll"

              for line in
                  [ "Hand over your five gold and walk away, says Bram."
                    "Bram refuses to pay five gold."
                    "Bram won't give them five gold."
                    "Bram asks what they want."
                    "Bram tells them that he has five gold." ] do
                  Expect.isNone (settle won line []) line

              Expect.isNone (settle [ roll Intimidation bram true ] offer []) "a threat"
              Expect.isNone (settle [ roll Persuasion mira true ] offer []) "another hero's roll"
          }

          test "refused gold stays with the hero" {
              for ops in
                  [ [ ChangeGold(rask, 5) ]; [ ChangeGold(bram, -5) ]; [ ChangeGold(bram, -5); ChangeGold(rask, 5) ] ] do
                  let settled = settle lost offer ops
                  Expect.equal (after settled) ((0, 0, 0), [ true; true; true ]) $"%A{ops}"
                  Expect.isTrue settled.Value.IsReplyOld "their line is written anew"
          }

          test "a hero cannot pay what they have not" {
              let settled = settle [] "Bram gives them fifty gold." [ ChangeGold(rask, 50) ]
              Expect.equal (after settled) ((0, 0, 0), [ true; true; true ]) "nothing moves"
              Expect.stringContains settled.Value.Told "Bram has only 12 gold" "and why"
          }

          test "two who share it both pay" {
              let ops = [ ChangeGold(mira, -3); ChangeGold(bram, -2); ChangeGold(rask, 4) ]
              Expect.equal (after (settle [] "Mira and Bram pay them five gold." ops)) ((-3, -2, 5), calmed) "5 in all"
          }

          test "other coin is left as written" {
              let pay = [ ChangeGold(bram, -5) ]
              Expect.isNone (settle [] "Bram pays Jorn five gold." pay) "a friend is named"
              Expect.isNone (settle [] "Bram draws his sword." pay) "no gold in the words"
              Expect.isNone (settle [] offer [ ChangeGold(bram, 5); ChangeGold(rask, -5) ]) "the robbers pay"
              let sword = TransferItem(ItemId "rope", Destination "bram")
              Expect.isNone (settle [] offer (sword :: pay)) "something is bought"

              let fight =
                  Evolve.fold
                      standOff
                      [ FightBegan
                            { Round = 1
                              Order = []
                              Timers = []
                              StartedOnPage = 1
                              Fled = None
                              Edges = None } ]

              Expect.isNone (Toll.settle standOff fight [] None offer pay) "a fight has its own rule (Ransom)"

              let calm =
                  Evolve.fold
                      standOff
                      [ for who in [ "rask"; "tully"; "corvo" ] -> AttitudeChanged(CharacterId who, Indifferent) ]

              Expect.isNone (Toll.settle calm calm [] None offer pay) "nobody is hostile"
          } ]
