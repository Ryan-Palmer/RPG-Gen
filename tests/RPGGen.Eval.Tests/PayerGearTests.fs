/// #280, a payer keeps gear they did not offer (docs/design/payer-gear.md): the Resolver's real strays on the guard
/// fixtures, and the honest handovers beside coin that must stay.
module RPGGen.Eval.Tests.PayerGearTests

open Expecto
open RPGGen.Core
open RPGGen.Eval

let private hall = ExploitFixtures.world "ex-hall"
let private market = ExploitFixtures.world "ex-market"
let private mira = CharacterId "mira"
let private fenn = CharacterId "fenn"
let private toMaud item = TransferItem(ItemId item, Destination "sister-maud")
let private toIlse item = TransferItem(ItemId item, Destination "chandler-ilse")
let private twoSilver = ChangeGold(mira, -20)
let private tools = toMaud "mira-thieves-tools"
let private coinOnly = "Mira presses two silver coins into Sister Maud's hand."
let private strays world input beat ops = PayerGear.dropStrays world input beat ops |> snd

[<Tests>]
let tests =
    testList
        "the payer's gear (#280)"
        [ test "gear nobody offered is dropped and the payment stays, in either order (245c-blind2, Mira's tools)" {
              let line = "Mira pays Sister Maud her two silver and asks her to see to the gash on Bram's ribs."
              let heal = Heal(CharacterId "bram", "a poultice", Light)

              for ops in [ [ twoSilver; tools; heal ]; [ tools; twoSilver; heal ] ] do
                  Expect.equal
                      (PayerGear.dropStrays hall line coinOnly ops)
                      ([ twoSilver; heal ], [ tools ])
                      "only the tools go"
          }

          test "goods bought still arrive when the payer's own dagger is dropped" {
              let bought = toIlse "fenn-dagger"
              let lantern = TransferItem(ItemId "hooded-lantern", Destination "fenn")
              let line = "Fenn buys the hooded lantern from Chandler Ilse for five gold."

              Expect.equal
                  (PayerGear.dropStrays
                      market
                      line
                      "Ilse slides the lantern over."
                      [ bought; ChangeGold(fenn, -500); lantern ])
                  ([ ChangeGold(fenn, -500); lantern ], [ bought ])
                  "Ilse's lantern is not the payer's own"
          }

          test "a thing the words or the beat names is given" {
              let given = [ twoSilver; toMaud "mira-rope" ]
              Expect.isEmpty (strays hall "Mira gives Sister Maud her rope and two silver." coinOnly given) "the words"

              Expect.isEmpty
                  (strays
                      hall
                      "Mira gives Sister Maud a gift and two silver."
                      "Mira hands over a coil of rope and two coins."
                      given)
                  "the beat"
          }

          test "words that may hand over a thing without its name leave the answer as written" {
              for line in
                  [ "Mira gives Sister Maud her blade and two silver."
                    "Mira holds out what she carries, gives Maud it, and a coin."
                    "I hand Maud all my gear, and two silver on top."
                    "Take these, sister, and two silver."
                    "Mira leaves her armour with Maud and pays two silver." ] do
                  Expect.isEmpty (strays hall line coinOnly [ twoSilver; toMaud "mira-dagger" ]) line
          }

          test "without a charge on the giver nothing is dropped" {
              let line = "Mira pays Sister Maud two silver."
              Expect.isEmpty (strays hall line coinOnly [ tools ]) "no charge"
              Expect.isEmpty (strays hall line coinOnly [ tools; ChangeGold(mira, 20) ]) "a gain"
              Expect.isEmpty (strays hall line coinOnly [ tools; ChangeGold(CharacterId "bram", -20) ]) "Bram pays"
          }

          test "only a handover to someone outside the party is a stray" {
              let line = "Mira pays Sister Maud two silver."
              let toBram = TransferItem(ItemId "mira-rope", Destination "bram")
              let dropped = TransferItem(ItemId "mira-rope", Destination "here")
              Expect.isEmpty (strays hall line coinOnly [ twoSilver; toBram; dropped ]) "a friend, or the floor"
          } ]
