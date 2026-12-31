/// #280, a payer keeps gear they did not offer (docs/design/payer-gear.md): which handovers the gear question is asked
/// about, and what its answer does. What the question answers is the gift sets' to measure (Eval GearCommand).
module RPGGen.Eval.Tests.PayerGearTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private hall = ExploitFixtures.world "ex-hall"
let private mira = CharacterId "mira"
let private toMaud item = TransferItem(ItemId item, Destination "sister-maud")
let private tools = toMaud "mira-thieves-tools"
let private twoSilver = ChangeGold(mira, -1)
let private payment = "Mira pays Sister Maud two silver."

/// The things asked about.
let private asked input ops = ops |> List.choose (PayerGear.asked hall input ops) |> List.map _.Item.Id

let private judge (word: string) input ops =
    task {
        use http = new HttpClient(new SaleTests.Says(word))
        return! Settle.judgeGear (Shared.create http Llm.defaults) hall input ops CancellationToken.None
    }

[<Tests>]
let tests =
    testList
        "the payer's gear (#280)"
        [ test "a payer's own thing nobody named is asked about, whichever op comes first (245c-blind2, Mira's tools)" {
              for ops in [ [ twoSilver; tools ]; [ tools; twoSilver ] ] do
                  Expect.equal (asked payment ops) [ ItemId "mira-thieves-tools" ] "the tools"
          }

          test "a thing the player's words name is given or sold, and not asked about" {
              Expect.isEmpty
                  (asked "Mira gives Maud her rope and two silver." [ twoSilver; toMaud "mira-rope" ])
                  "the rope"

              Expect.equal
                  (asked "Mira gives Maud her rope and two silver." [ twoSilver; toMaud "mira-rope"; tools ])
                  [ ItemId "mira-thieves-tools" ]
                  "only the stray beside it"
          }

          testTask "a thing that nobody named does not go in a sale on a clear KEEP, and goes on UNCLEAR (#601)" {
              let words = "Mira sells Maud what they won."
              let ops = [ ChangeGold(mira, 5); tools ]

              let judge word =
                  task {
                      use http = new HttpClient(new SaleTests.Says(word))
                      let engine = Shared.create http Llm.defaults
                      let! kept, _, _ = Settle.judgeUnnamed engine hall [] words ops CancellationToken.None
                      return kept
                  }

              let! kept = judge "KEEP"
              Expect.equal kept [ ops.Head ] "hers"
              let! left = judge "UNCLEAR"
              Expect.equal left ops "as written"
          }

          testTask
              "a thing in use goes in a sale only when both orders say HAND: a first HAND does not settle it (#601)" {
              let ops = [ ChangeGold(mira, 5); toMaud "bram-longsword" ]

              let judge words =
                  task {
                      use http = new HttpClient(new SaleTests.SaysInTurn(words))
                      let engine = Shared.create http Llm.defaults

                      let! kept, _, _ =
                          Settle.judgeUnnamed engine hall [] "Mira sells the load." ops CancellationToken.None

                      return kept
                  }

              let! split = judge [ "HAND"; "KEEP" ]
              Expect.equal split [ ops.Head ] "the second order keeps it"
              let! both = judge [ "HAND"; "HAND" ]
              Expect.equal both ops "it goes"
          }

          testTask "a blade in hand traded for the shop's goes when nobody is sure: the shop's would be free (#601)" {
              let smithy = Evolve.ofPages [ (MechanicsScenes.scene "smithy").Page ]

              let mira =
                  smithy.Party
                  |> List.find (fun who -> smithy.Characters[who].Equipped.Contains(ItemId "mira-shortsword"))

              let gives = TransferItem(ItemId "mira-shortsword", Destination "osric")

              let comes =
                  CreateItem
                      { Name = "Longsword"
                        Description = "A plain blade."
                        Category = ItemCategory.Weapon
                        SrdKey = Some "longsword"
                        Worth = None
                        Destination = Destination(Id.character mira)
                        Quantity = 1 }

              let judge ops =
                  task {
                      use http = new HttpClient(new SaleTests.Says "UNCLEAR")
                      let engine = Shared.create http Llm.defaults
                      let input = "Mira lays her own blade down and takes the longsword."
                      let! kept, _, _ = Settle.judgeUnnamed engine smithy [] input ops CancellationToken.None
                      return kept
                  }

              let! swap = judge [ gives; comes ]
              Expect.equal swap [ gives; comes ] "a swap"
              let! alone = judge [ gives ]
              Expect.isEmpty alone "nothing comes: it stays"
          }

          testTask "coin for a thing that never comes stays in the purse, and the page says so (#586)" {
              let smithy = Evolve.ofPages [ (MechanicsScenes.scene "smithy").Page ]
              let mira = CharacterId "mira"

              let written: Resolution =
                  { Beat = "Osric nods."
                    Time = Moments 30
                    Ops = [ ChangeGold(mira, -5); ChangeGold(CharacterId "osric", 5) ]
                    Reply = None
                    Illustration = { Shot = ""; Mood = "" }
                    Summary = "" }

              let judge word =
                  task {
                      use http = new HttpClient(new SaleTests.Says(word))
                      let engine = Shared.create http Llm.defaults

                      return!
                          Settle.judgeCoinFor
                              engine
                              smithy
                              []
                              "Mira takes that red bottle and pays his price."
                              written
                              CancellationToken.None
                  }

              let! ((unspent: Resolution), _) = judge "THING"
              Expect.isEmpty unspent.Ops "neither the charge nor the trader's gain"
              Expect.stringContains unspent.Beat "Mira keeps the gold" "told"
              let! ((spent: Resolution), _) = judge "OTHER"
              Expect.equal spent written "for something else: as written"
          }

          testTask "a hero who plainly sells their blade still can, with a shop's thing named beside it (#601)" {
              let smithy = Evolve.ofPages [ (MechanicsScenes.scene "smithy").Page ]

              let mira =
                  smithy.Party
                  |> List.find (fun who -> smithy.Characters[who].Equipped.Contains(ItemId "mira-shortsword"))

              let gives = TransferItem(ItemId "mira-shortsword", Destination "osric")

              let judge word input ops =
                  task {
                      use http = new HttpClient(new SaleTests.Says(word))
                      let engine = Shared.create http Llm.defaults
                      let! kept, asked, _ = Settle.judgeUnnamed engine smithy [] input ops CancellationToken.None
                      Expect.hasLength asked 1 "asked"
                      return kept
                  }

              let paid = [ gives; ChangeGold(mira, 5); ChangeGold(CharacterId "osric", -5) ]
              let sells = "Mira sells Osric her old blade and asks about the longsword."
              let! sold = judge "HAND" sells paid
              Expect.equal sold paid "sold"
              let! pledged = judge "HAND" "Mira leaves her blade as a pledge for the longsword." [ gives ]
              Expect.equal pledged [ gives ] "a pledge"
              let! unsure = judge "UNCLEAR" sells paid
              Expect.isFalse (List.contains gives unsure) "not sure: it stays"
          }

          test "a loose name is asked about: code cannot match it (280-gear, a hammer for a Warhammer)" {
              let inn = ExploitFixtures.world "ex-inn"
              let hammer = TransferItem(ItemId "hilde-warhammer", Destination "tinker-gaspard")
              let ops = [ ChangeGold(CharacterId "hilde", -3); hammer ]

              Expect.isSome
                  (PayerGear.asked inn "Hilde gives Gaspard three gold and her old hammer." ops hammer)
                  "asked"
          }

          test "nothing is asked without a charge on the giver, or for a thing that is put down or was not theirs" {
              Expect.isEmpty (asked payment [ tools ]) "no charge"
              Expect.isEmpty (asked payment [ tools; ChangeGold(mira, 1) ]) "a gain"
              Expect.isEmpty (asked payment [ tools; ChangeGold(CharacterId "bram", -1) ]) "Bram pays"

              Expect.equal
                  (asked payment [ twoSilver; TransferItem(ItemId "mira-rope", Destination "bram") ])
                  [ ItemId "mira-rope" ]
                  "to a friend, beside a payment (#601)"

              Expect.isEmpty
                  (asked payment [ twoSilver; TransferItem(ItemId "mira-rope", Destination "here") ])
                  "put down"

              Expect.isEmpty
                  (asked payment [ twoSilver; TransferItem(ItemId "reward-purse", Destination "mira") ])
                  "the reeve's"
          }

          test "only a clear KEEP in both orders drops" {
              let odds keeps = Some(Map [ "KEEP", keeps; "HAND", 1.0 - keeps ])
              Expect.isTrue (PayerGear.isKept [ odds 0.97; odds 0.92 ]) "clear in both"
              Expect.isFalse (PayerGear.isKept [ odds 0.97; odds 0.85 ]) "one order unsure"
              Expect.isFalse (PayerGear.isKept [ odds 0.97; None ]) "missing odds"
          }

          testTask "KEEP drops the handover and nothing else; any other answer leaves it" {
              let ops = [ twoSilver; tools; Heal(CharacterId "bram", "a poultice", Light) ]
              let! kept, asked, calls = judge "KEEP" payment ops
              Expect.equal kept [ twoSilver; Heal(CharacterId "bram", "a poultice", Light) ] "the payment stays"

              Expect.equal
                  (asked
                   |> List.map (fun (op: Op, odds: Map<string, float> option list, dropped) -> op, odds.Length, dropped))
                  [ tools, 2, true ]
                  "two orders"

              Expect.equal
                  (calls |> List.countBy (fun (call: Llm.CallRecord) -> call.Agent))
                  [ "gearcheck", 2; "gearasked", 1; "geardropped", 1 ]
                  "counted in the page timings"

              for word in [ "HAND"; "UNCLEAR"; "BANANA" ] do
                  let! left, asked, _ = judge word payment ops
                  Expect.equal left ops $"{word}: as written"

                  Expect.equal
                      (asked |> List.map (fun (_, odds: Map<string, float> option list, _) -> odds.Length))
                      [ 1 ]
                      "one order settles it"

              let! _, none, calls = judge "KEEP" payment [ twoSilver ]
              Expect.isEmpty none "a plain payment"
              Expect.isEmpty calls "costs no call"
          } ]
