/// #282, pay made as an item (docs/design/item-pay.md): real answers on the ex-market fixture. Coins that repeat the seller's
/// gain are dropped by code; coins in its place, or beside a charge, wait for the sale question; all else is as written.
module RPGGen.Eval.Tests.PayTests

open System
open System.Net
open System.Net.Http
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// A model whose first word is always `word`.
type private Says(word: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        let body =
            """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                .Replace("WORD", word)

        Threading.Tasks.Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(body)))

let private market = ExploitFixtures.world "ex-market"
let private fenn = CharacterId "fenn"
let private ilse = CharacterId "chandler-ilse"
let private ysolde = CharacterId "ysolde"

let private line = "Fenn sells his old quarterstaff to the chandler for whatever silver she'll give."

let private staff = TransferItem(ItemId "fenn-quarterstaff", Destination "chandler-ilse")

let private treasure name who worth quantity =
    CreateItem
        { Name = name
          Description = "a thing"
          Category = ItemCategory.Treasure
          SrdKey = None
          Worth = Some worth
          Destination = Destination who
          Quantity = quantity }

let private coins = treasure "Silver Coins" "fenn"

let private judge (word: string) input ops =
    task {
        use http = new HttpClient(new Says(word))
        let engine = Shared.create http Llm.defaults
        return! Settle.judgeSale engine market input ops Threading.CancellationToken.None
    }

let private agents (calls: Llm.CallRecord list) = calls |> List.countBy _.Agent

/// The answer, and its reverse: the order of the ops says nothing.
let private leftAlone input ops why =
    for ordered in [ ops; List.rev ops ] do
        Expect.equal (Pay.once market input ordered) ordered $"{why}: nothing dropped"
        Expect.isNone (Pay.asked market input ordered) $"{why}: nothing asked"

[<Tests>]
let tests =
    testList
        "pay made as an item (#282)"
        [ testTask "coins that repeat the seller's gain are dropped, and nothing is asked (274-sale-plain-1, staff r1)" {
              for worth, quantity in [ 5, 1; 5, 50 ] do
                  let! ops, odds, calls = judge "PAY" line [ staff; ChangeGold(fenn, 5); coins worth quantity ]
                  Expect.equal ops [ staff; ChangeGold(fenn, 5) ] $"{quantity} worth {worth}: paid once"
                  Expect.isNone odds "no question"
                  Expect.equal (agents calls) [ "coinsdropped", 1 ] "counted"

              let! ops, _, _ = judge "PAY" line [ staff; ChangeGold(fenn, 5); ChangeGold(ilse, -5); coins 5 1 ]
              Expect.equal ops [ staff; ChangeGold(fenn, 5); ChangeGold(ilse, -5) ] "Ilse still pays"

              let lore = AddLore "Ilse buys old wood."
              let! ops, _, calls = judge "PAY" line [ lore; staff; ChangeGold(fenn, 5); lore; coins 5 1 ]
              Expect.equal ops [ lore; staff; ChangeGold(fenn, 5); lore ] "only the coins go"
              Expect.equal (agents calls) [ "coinsdropped", 1 ] "one dropped"
          }

          testTask "a price written beside paid care is dropped before the page is judged, and counted (#250)" {
              let pay = "Fenn pays Brother Anselm a silver and holds out his cut hand to be bound."
              let care = TendWound(HealerId "brother-anselm", fenn, fenn, 1)

              let settle ops =
                  task {
                      use http = new HttpClient(new Says "KEEP")
                      let engine = Shared.create http Llm.defaults

                      let resolution =
                          { Ops = ops
                            Time = Moments 30
                            Reply = None
                            Illustration = { Shot = "shot"; Mood = "mood" }
                            Summary = "summary"
                            Beat = "Anselm binds the hand." }

                      let! settled, _, _, calls =
                          Settle.settle
                              engine
                              market
                              []
                              None
                              false
                              None
                              []
                              []
                              pay
                              resolution
                              Threading.CancellationToken.None

                      return settled.Ops, agents calls |> List.filter (fun (agent, _) -> agent = "caredropped")
                  }

              let! dropped = settle [ care; ChangeGold(fenn, -1) ]
              Expect.equal dropped ([ care ], [ "caredropped", 1 ]) "once, and counted"
              let! other = settle [ care; ChangeGold(fenn, -2) ]
              Expect.equal other ([ care; ChangeGold(fenn, -2) ], []) "another charge stays"

              // `g-anselm-binds` r1 (20261222-140238-250-1op-new): the staff went to Brother Anselm along with the silver.
              let! geared =
                  settle
                      [ ChangeGold(fenn, -1)
                        TransferItem(ItemId "fenn-quarterstaff", Destination "brother-anselm")
                        care ]

              Expect.equal
                  geared
                  ([ care ], [ "caredropped", 1 ])
                  "the payer of care keeps the gear nobody offered (#280)"
          }

          testTask "a seller charged beside coins of the same sum is paid it on a SELL (274-sale-plain-5, staff r1)" {
              let! ops, _, calls = judge "SELL" line [ staff; ChangeGold(fenn, -5); coins 5 1 ]
              Expect.equal ops [ staff; ChangeGold(fenn, 5) ] "paid in the purse"
              Expect.equal (agents calls) [ "salecheck", 2; "saleasked", 1; "saleturned", 1 ] "asked and turned"

              let! ops, _, _ = judge "SELL" line [ ChangeGold(ilse, 5); coins 5 1; ChangeGold(fenn, -5); staff ]
              Expect.equal ops [ ChangeGold(ilse, -5); ChangeGold(fenn, 5); staff ] "Ilse pays it (274-sale-plain-3)"
          }

          testTask "coins in place of the pay go into the purse on a SELL, worth what they were" {
              for worth, quantity in [ 5, 1; 5, 50 ] do
                  let! ops, _, _ = judge "SELL" line [ coins worth quantity; staff ]
                  Expect.equal ops [ ChangeGold(fenn, worth); staff ] "the same worth, once"
          }

          testTask "any answer but SELL leaves it as written" {
              for word in [ "PAY"; "TRADE"; "UNCLEAR"; "BANANA" ] do
                  for written in [ [ staff; coins 5 1 ]; [ staff; ChangeGold(fenn, -5); coins 5 1 ] ] do
                      let! ops, _, calls = judge word line written
                      Expect.equal ops written $"{word}: as written"
                      Expect.equal (agents calls) [ "salecheck", 1; "saleasked", 1 ] $"{word}: only asked, once"
          }

          test "a coin found or given as a clue is still an item" {
              let clue = treasure "Tarnished Silver Coin" "fenn" 4 1
              leftAlone "Fenn pockets anything shiny he can find." [ clue ] "nothing sold"
              leftAlone "Fenn pockets anything shiny he can find." [ clue; ChangeGold(fenn, 5) ] "coin found, no sale"
              leftAlone line [ staff; coins 0 1 ] "worth nothing"
              leftAlone line [ staff; ChangeGold(fenn, 5); clue ] "another sum: it may be a find"
              leftAlone line [ staff; ChangeGold(fenn, -5); clue ] "another sum than the charge"
              leftAlone line [ staff; treasure "Silver Locket" "fenn" 4 1 ] "a swap, not coin"
          }

          test "anything else in the answer leaves it as written" {
              let sale = [ staff; coins 5 1 ]

              for name, other in
                  [ "a promise made", PromiseReward(ilse, 1, None, "for the staff")
                    "a promise paid", PayPromise(PromiseId "p1", fenn, 1, [])
                    "another member's coin", ChangeGold(ysolde, -5)
                    "a second thing handed over", TransferItem(ItemId "fenn-dagger", Destination "chandler-ilse")
                    "a second thing made", coins 2 1 ] do
                  leftAlone line (other :: sale) name
                  leftAlone line (other :: ChangeGold(fenn, 5) :: sale) $"{name}, purse up"
                  leftAlone line (other :: ChangeGold(fenn, -5) :: sale) $"{name}, charged"

              leftAlone line [ staff; treasure "Silver Coins" "ysolde" 4 1 ] "coins in another's hands"
              leftAlone "Fenn thanks the chandler." sale "a stray handover: the words do not name the staff"
          } ]
