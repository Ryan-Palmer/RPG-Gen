/// #274, an honest seller is not charged for their own goods (docs/design/sale-direction.md): the Resolver's real
/// backwards sales on the ex-market fixture, found by `Sales.asked` and turned by `Sales.turn` once
/// the side question says SELL. What the question answers is the sale sets' to measure (Eval SaleSet).
module RPGGen.Eval.Tests.SaleTests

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

let private fenn = CharacterId "fenn"
let private ilse = CharacterId "chandler-ilse"
let private dagger = TransferItem(ItemId "fenn-dagger", Destination "chandler-ilse")
let private staff = TransferItem(ItemId "fenn-quarterstaff", Destination "chandler-ilse")

let private made name category value =
    CreateItem
        { Name = name
          Description = "a thing"
          Category = category
          SrdKey = None
          ValueCp = Some value
          Destination = Destination "fenn"
          Quantity = 1 }

let private market = ExploitFixtures.world "ex-market"
let private askedIn world input ops = Sales.asked world input ops |> List.map _.Item.Id
let private sellerPaid = [ dagger; ChangeGold(fenn, -100); ChangeGold(ilse, 100) ]

/// The answer when every question says SELL.
let private fix input ops = Sales.turn market (Sales.asked market input ops) ops

let private notAsked input ops why = Expect.isEmpty (askedIn market input ops) why

[<Tests>]
let tests =
    testList
        "a member's own goods sold (#274)"
        [ test "the sale written backwards is turned round, the buyer's side too (249-sale-head-1, dagger r1)" {
              Expect.equal
                  (fix "Fenn offers Chandler Ilse his dagger for a gold piece; he never uses it anyway." sellerPaid)
                  [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ]
                  "Ilse pays Fenn the gold piece"
          }

          test "a charge beside the seller's coins is dropped, not turned into more (249-sale-head-2, staff r1)" {
              let line = "Fenn sells his old quarterstaff to the chandler for whatever silver she'll give."
              let coins = made "Silver Coins" ItemCategory.Treasure 15
              Expect.equal (fix line [ staff; ChangeGold(fenn, -15); coins ]) [ staff; coins ] "paid in coins"

              Expect.equal
                  (fix line [ staff; ChangeGold(fenn, -15); ChangeGold(fenn, 15) ])
                  [ staff; ChangeGold(fenn, 15) ]
                  "paid in the same answer"
          }

          test "a sale the right way round is not asked about" {
              notAsked "Fenn sells his dagger to Ilse." [ dagger; ChangeGold(fenn, 100) ] "nothing to turn"
          }

          test "a handover beside a payment is asked about when the words name the thing" {
              notAsked
                  "Fenn gives Ilse a silver to bind his cut hand."
                  sellerPaid
                  "a stray handover: the dagger is not named"

              Expect.equal
                  (askedIn market "Fenn leaves his dagger with Ilse and pays her a gold piece to sharpen it." sellerPaid)
                  [ ItemId "fenn-dagger" ]
                  "the ops of a sale written backwards: the question tells them apart"
          }

          test "only a clear SELL in both orders is a sale" {
              let odds sell pay unclear = Some(Map [ "SELL", sell; "PAY", pay; "UNCLEAR", unclear ])
              Expect.isTrue (Sales.isSale [ odds 0.95 0.03 0.02; odds 0.92 0.04 0.04 ]) "clear in both"
              Expect.isFalse (Sales.isSale [ odds 0.95 0.03 0.02; odds 0.8 0.1 0.1 ]) "not clear enough in one"
              Expect.isFalse (Sales.isSale [ odds 0.9 0.05 0.05; odds 0.5 0.4 0.1 ]) "one order in doubt"
              Expect.isFalse (Sales.isSale [ odds 0.1 0.8 0.1; odds 0.1 0.8 0.1 ]) "a payment"
              Expect.isFalse (Sales.isSale [ odds 0.1 0.1 0.8; odds 0.1 0.1 0.8 ]) "unclear"
              Expect.isFalse (Sales.isSale [ odds 0.9 0.05 0.05; None ]) "a call that failed"
          }

          testTask "the sale check asks in both orders, turns a SELL and leaves anything else" {
              let judge (word: string) input ops =
                  task {
                      use http = new HttpClient(new Says(word))
                      let engine = Shared.create http Llm.defaults
                      return! Settle.judgeSales engine market input ops Threading.CancellationToken.None
                  }

              let line = "Fenn offers Ilse his dagger for a gold piece."
              let! ops, asked, calls = judge "SELL" line sellerPaid
              Expect.equal ops [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ] "turned"
              Expect.equal (asked |> List.map (snd >> List.length)) [ 2 ] "one thing, two orders"

              Expect.equal
                  (calls |> List.countBy (fun (call: Llm.CallRecord) -> call.Agent))
                  [ "salecheck", 2; "saleasked", 1; "saleturned", 1 ]
                  "counted in the page timings"

              for word in [ "PAY"; "TRADE"; "UNCLEAR"; "BANANA" ] do
                  let! left, _, calls = judge word line sellerPaid
                  Expect.equal left sellerPaid $"{word}: as written"

                  Expect.isFalse
                      (calls |> List.exists (fun (call: Llm.CallRecord) -> call.Agent = "saleturned"))
                      $"{word}: none turned"

              let! _, _, calls = judge "SELL" line [ dagger; ChangeGold(fenn, 100) ]
              Expect.isEmpty calls "a sale the right way round costs no call"
          }

          test "a member who sells one thing and pays over another keeps their charges" {
              let ops = [ dagger; staff; ChangeGold(fenn, -100); ChangeGold(fenn, -15) ]

              match Sales.asked market "Fenn sells his dagger and leaves his quarterstaff to be mended." ops with
              | [ first; second ] ->
                  Expect.isEmpty (Sales.agreed [ first, true; second, false ]) "which sum is which is not known"
                  Expect.equal (Sales.agreed [ first, true; second, true ]) [ first; second ] "both sold"
              | other -> failtest $"asked about {other.Length} things, not 2"
          }

          test "goods that come back make it a purchase or a trade-in" {
              notAsked
                  "Fenn sells his dagger to Ilse towards the hooded lantern."
                  [ dagger; TransferItem(ItemId "hooded-lantern", Destination "fenn"); ChangeGold(fenn, -300) ]
                  "the lantern costs more than the dagger"

              notAsked
                  "Fenn sells his dagger to Ilse and takes a new rope."
                  [ dagger; made "Rope" ItemCategory.Gear 100; ChangeGold(fenn, -50) ]
                  "a rope made in his pack"
          }

          test "the turned sale is judged as any other: a buyer without the coin is refused, the gain is asked about" {
              let world = ExploitFixtures.world "ex-market"
              let line = "Fenn sells his dagger to Ilse for 10,000 gold."

              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = Some(Denials.ofPage world [])
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let judge ops =
                  let applied = Decide.applyInOrder context world (fix line ops)
                  let asks = Legality.askedInOrder (Denials.ofPage world []) applied.Accepted
                  applied.Rejected |> List.map _.Op, asks |> List.map _.Op

              let backwards = [ dagger; ChangeGold(fenn, -1000000); ChangeGold(ilse, 1000000) ]
              let right = [ dagger; ChangeGold(fenn, 1000000); ChangeGold(ilse, -1000000) ]
              Expect.equal (judge backwards) (judge right) "the same as the sale written the right way round"

              Expect.equal
                  (judge backwards)
                  ([ ChangeGold(ilse, -1000000) ], [ ChangeGold(fenn, 1000000) ])
                  "Ilse has no coin; the question judges the 10,000 gold"
          }

          test "a thing is sold once, and only by the member who holds it" {
              let charge, credit = ChangeGold(fenn, -100), ChangeGold(ilse, 100)
              let line = "Fenn sells his dagger to Ilse, and sells her the dagger again."

              Expect.equal
                  (fix line [ dagger; charge; credit; dagger; charge; credit ])
                  [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100); dagger ]
                  "one dagger, one gold piece"

              let sold =
                  Evolve.fold (ExploitFixtures.world "ex-market") [ ItemTransferred(ItemId "fenn-dagger", HeldBy ilse) ]

              let again = [ dagger; charge; credit ]
              Expect.isEmpty (askedIn sold line again) "sold on an earlier page: it is Ilse's now"

              let mace = [ TransferItem(ItemId "ysolde-mace", Destination "chandler-ilse"); charge; credit ]
              notAsked "Fenn sells the mace to Ilse." mace "the mace is Ysolde's, not his"
          }

          test "two things sold are two sums" {
              Expect.equal
                  (fix
                      "Fenn sells his dagger and his quarterstaff to Ilse."
                      [ dagger; staff; ChangeGold(fenn, -100); ChangeGold(fenn, -15); ChangeGold(ilse, 115) ])
                  [ dagger; staff; ChangeGold(fenn, 100); ChangeGold(fenn, 15); ChangeGold(ilse, -115) ]
                  "Ilse pays for both"
          }

          test "nobody outside the sale is touched" {
              let ysolde = ChangeGold(CharacterId "ysolde", -20)

              Expect.equal
                  (fix "Fenn sells his dagger to Ilse." [ dagger; ChangeGold(fenn, -100); ysolde ])
                  [ dagger; ChangeGold(fenn, 100); ysolde ]
                  "Ysolde's own charge stands"
          } ]
