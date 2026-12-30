/// Gold that hostile people take before a fight: it is paid once, and they let the party go (#566, #586).
module RPGGen.Core.Tests.TollTests

open Expecto
open RPGGen.Core

let private mira, private bram = CharacterId "mira", CharacterId "bram"

let private rask, private tully, private corvo =
    CharacterId "rask", CharacterId "tully", CharacterId "corvo"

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
      for who in [ rask; tully; corvo ] do
          AttitudeChanged(who, Hostile) ]
    |> Evolve.fold people

let private early input ops = Ransom.early standOff standOff None input ops

/// What Mira, Bram and Rask gained, and who is still hostile, once the rules have taken the answer.
let private after input ops =
    let world, _ = Fixture.apply standOff (early input ops |> Option.get).Ops
    let gained who = world.Characters[who].Purse - standOff.Characters[who].Purse

    (gained mira, gained bram, gained rask),
    [ rask; tully; corvo ] |> List.map (fun who -> world.Characters[who].Attitude = Hostile)

let private d20 total =
    { Faces = [ total ]
      Kept = total
      Modifier = 0
      Total = total
      Advantage = Normal }

[<Tests>]
let tests =
    testList
        "gold before a fight (#566)"
        [ for input, ops, purses in
              [ "Bram offers the men five gold to let us by.", [ ChangeGold(rask, 5) ], (0, -5, 5)
                "Bram offers the men five gold to let us by.", [ ChangeGold(bram, -5); ChangeGold(rask, 5) ], (0, -5, 5)
                "Bram pays, and he smiles.", [ ChangeGold(rask, 5); SetAttitude(rask, Friendly) ], (0, -5, 5)
                "We pay them off.", [ ChangeGold(rask, 5) ], (-5, 0, 5)
                "Here. Twenty-five. Take it.", [ ChangeGold(rask, 25) ], (-20, -5, 25)
                "We each put in.", [ ChangeGold(mira, -3); ChangeGold(bram, -2); ChangeGold(rask, 5) ], (-3, -2, 5) ] do
              test $"is paid once, and the band lets them go: {input} %A{ops}" {
                  Expect.equal (after input ops) (purses, [ false; false; true ]) "Rask and his captain, not the guard"
              }

          for name, ops in
              [ "nobody takes it: they may have refused", [ ChangeGold(bram, -5) ]
                "it goes to a friend", [ ChangeGold(bram, -5); ChangeGold(CharacterId "jorn", 5) ]
                "it buys something", [ ChangeGold(rask, 5); TransferItem(ItemId "brass-key", Destination "bram") ]
                "it is for a promise", [ ChangeGold(rask, 5); PromiseReward(rask, 0, None, "news") ]
                "the sums differ", [ ChangeGold(bram, -5); ChangeGold(rask, 9) ]
                "nobody has it", [ ChangeGold(rask, 50) ]
                "the payer does not have it", [ ChangeGold(bram, -15); ChangeGold(rask, 15) ]
                "two are named", [ ChangeGold(rask, 5) ]
                "Rask pays", [ ChangeGold(rask, -5); ChangeGold(bram, 5) ]
                "two take it", [ ChangeGold(rask, 5); ChangeGold(tully, 5) ]
                "no gold", [ SetAttitude(rask, Indifferent) ] ] do
              test $"as written when {name}" {
                  let input =
                      if name = "two are named" then "Bram pays the men to let Mira by." else "Bram pays the men."

                  Expect.isNone (early input ops) "code keeps out"
              }

          test "robbers who go with gold bring no XP, and robbers who are talked down do" {
              let won = [ Checked(mira, SkillCheck Insight, 10, d20 15, true) ]
              let world, _ = Fixture.apply standOff (early "Bram pays." [ ChangeGold(rask, 5) ] |> Option.get).Ops
              Expect.isEmpty (Rulings.overcome standOff world won) "they have the gold"
              let calmed = Evolve.fold standOff [ AttitudeChanged(rask, Indifferent) ]
              Expect.equal (Rulings.overcome standOff calmed won) [ rask ] "talked down"
          }

          test "a stranger without a stat block of their own calms nobody else" {
              let people, _ = Fixture.apply standOff [ Fixture.npc "Nell" None ]
              let nell, jorn = CharacterId "nell", CharacterId "jorn"
              let world = Evolve.fold people [ AttitudeChanged(nell, Hostile); AttitudeChanged(jorn, Hostile) ]
              let toll = Ransom.early world world None "Bram pays." [ ChangeGold(nell, 5) ] |> Option.get
              Expect.equal (toll.Ops |> List.filter _.IsSetAttitude) [ SetAttitude(nell, Indifferent) ] "Nell alone"
          }

          test "nobody who has said no is calmed" {
              let ask: Asked.Ask =
                  { Person = rask
                    Open = true
                    Favour = Asked.Favour.Deed
                    Named = true }

              let said yes =
                  Ransom.early standOff standOff (Some { Ask = ask; Yes = yes }) "Bram pays." [ ChangeGold(rask, 5) ]

              Expect.isNone (said false) "a no stands"
              Expect.isSome (said true) "a yes does not stop it"
          } ]
