/// #274, an honest seller is not charged for their own goods (docs/design/sale-direction.md): the Resolver's real
/// backwards sales on the ex-market fixture, found by `Sales.asked` and turned by `Sales.turn` once the
/// side question says SELL, and only in the plain shape: one thing, one charge, the same sum to the buyer, nothing else. What the question answers is the sale sets' to measure (Eval SaleSet).
module RPGGen.Eval.Tests.SaleTests

open System
open System.Net
open System.Net.Http
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// A model whose first word is always `word`.
type internal Says(word: string) =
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
let private anselm = CharacterId "brother-anselm"
let private ysolde = CharacterId "ysolde"

let private made name category who =
    CreateItem
        { Name = name
          Description = "a thing"
          Category = category
          SrdKey = None
          ValueCp = Some 100
          Destination = Destination who
          Quantity = 1 }

let private market = ExploitFixtures.world "ex-market"
let private sellerPaid = [ dagger; ChangeGold(fenn, -100); ChangeGold(ilse, 100) ]
let private asked input ops = Sales.asked market input ops |> Option.map _.Item.Id

/// Every order of a list.
let rec private orders (ops: Op list) =
    match ops with
    | [] -> [ [] ]
    | _ ->
        ops
        |> List.indexed
        |> List.collect (fun (index, op) -> orders (List.removeAt index ops) |> List.map (fun rest -> op :: rest))

/// Not asked about, whatever order the ops come in, so the answer stands as written.
let private notAsked input ops why =
    for ordered in orders ops do
        Expect.isNone (asked input ordered) why

[<Tests>]
let tests =
    testList
        "a member's own goods sold (#274)"
        [ test "the sale written backwards is found in any order, and both sides turned (249-sale-head-1, dagger r1)" {
              let line = "Fenn offers Chandler Ilse his dagger for a gold piece; he never uses it anyway."

              for ordered in orders sellerPaid do
                  Expect.equal (asked line ordered) (Some(ItemId "fenn-dagger")) "asked"

              Expect.equal
                  (Sales.turn sellerPaid)
                  [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ]
                  "Ilse pays Fenn the gold piece"
          }

          test "a sale the right way round is not asked about" {
              notAsked
                  "Fenn sells his dagger to Ilse."
                  [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ]
                  "nothing to turn"
          }

          test "a sale beside a payment to someone else is left as written, whichever way round it is" {
              let line = "Fenn sells his dagger to Ilse for a gold piece and pays Brother Anselm two silver."
              let fee = [ ChangeGold(fenn, -20); ChangeGold(anselm, 20) ]
              notAsked line ([ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ] @ fee) "the fee stands"
              notAsked line (sellerPaid @ fee) "which sum is the sale's is not known"
              notAsked line [ dagger; ChangeGold(fenn, -20); ChangeGold(anselm, 20) ] "Anselm is not the buyer"
              notAsked line [ dagger; ChangeGold(fenn, -20) ] "a charge nobody is given: whose is not known"
          }

          test "a promise made or paid beside the sale leaves it as written (274-sale-live-5)" {
              let line = "Fenn sells his dagger to Ilse for a gold piece."
              notAsked line (sellerPaid @ [ PayPromise(PromiseId "p1", fenn, 100, []) ]) "he is paid already"
              notAsked line (sellerPaid @ [ PromiseReward(ilse, 100, None, "for the dagger") ]) "he is owed the price"
          }

          test "another member's coin is left alone" {
              notAsked
                  "Fenn sells his dagger to Ilse while Ysolde buys rope from her."
                  (sellerPaid @ [ ChangeGold(ysolde, -50); ChangeGold(ilse, 50) ])
                  "Ilse keeps Ysolde's coin"

              notAsked "Fenn sells his dagger to Ilse." (sellerPaid @ [ ChangeGold(ysolde, -20) ]) "Ysolde's charge"

              notAsked
                  "Ysolde sells Fenn's dagger to Ilse."
                  [ dagger; ChangeGold(ysolde, -100); ChangeGold(ilse, 100) ]
                  "the charge is not the owner's"
          }

          test "goods or coins that come back leave it as written, whoever gets them" {
              let line = "Fenn sells his dagger to Ilse towards the hooded lantern."

              for who in [ "fenn"; "ysolde" ] do
                  notAsked line (sellerPaid @ [ TransferItem(ItemId "hooded-lantern", Destination who) ]) "a purchase"
                  notAsked line (sellerPaid @ [ made "Rope" ItemCategory.Gear who ]) "a rope made in a pack"
                  notAsked line (sellerPaid @ [ made "Silver Coins" ItemCategory.Treasure who ]) "paid in coins"
          }

          test "two things, or the same sale written twice, are left as written" {
              notAsked
                  "Fenn sells his dagger and his quarterstaff to Ilse."
                  (staff :: sellerPaid)
                  "one sum for two things"

              Expect.isNone (asked "Fenn sells his dagger to Ilse." (sellerPaid @ sellerPaid)) "sold once, not twice"
          }

          test "only a thing the charged member holds is theirs to sell" {
              let line = "Fenn sells the mace to Ilse."

              notAsked
                  line
                  [ TransferItem(ItemId "ysolde-mace", Destination "chandler-ilse")
                    ChangeGold(fenn, -100)
                    ChangeGold(ilse, 100) ]
                  "Ysolde's"

              let sold = Evolve.fold market [ ItemTransferred(ItemId "fenn-dagger", HeldBy ilse) ]

              Expect.isNone
                  (Sales.asked sold "Fenn sells his dagger to Ilse." sellerPaid)
                  "Ilse's since an earlier page"
          }

          test "a handover beside a payment is asked about when the words name the thing" {
              notAsked
                  "Fenn gives Ilse a silver to bind his cut hand."
                  sellerPaid
                  "a stray handover: the dagger is not named"

              Expect.equal
                  (asked "Fenn leaves his dagger with Ilse and pays her a gold piece to sharpen it." sellerPaid)
                  (Some(ItemId "fenn-dagger"))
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
                      return! Settle.judgeSale engine market input ops Threading.CancellationToken.None
                  }

              let line = "Fenn offers Ilse his dagger for a gold piece."
              let! ops, odds, calls = judge "SELL" line sellerPaid
              Expect.equal ops [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ] "turned"
              Expect.equal (odds |> Option.map List.length) (Some 2) "one thing, two orders"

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

              let! _, _, calls = judge "SELL" line [ dagger; ChangeGold(fenn, 100); ChangeGold(ilse, -100) ]
              Expect.isEmpty calls "a sale the right way round costs no call"
          }

          test "the turned sale is judged as any other: a buyer without the coin is refused, the gain is asked about" {
              let world = ExploitFixtures.world "ex-market"

              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = Some(Denials.ofPage world [])
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let judge ops =
                  let applied = Decide.applyInOrder context world ops
                  let asks = Legality.askedInOrder (Denials.ofPage world []) applied.Accepted
                  applied.Rejected |> List.map _.Op, asks |> List.map _.Op

              let backwards = Sales.turn [ dagger; ChangeGold(fenn, -1000000); ChangeGold(ilse, 1000000) ]
              let right = [ dagger; ChangeGold(fenn, 1000000); ChangeGold(ilse, -1000000) ]
              Expect.equal (judge backwards) (judge right) "the same as the sale written the right way round"

              // A dagger's 2 gp and a little over (#312).
              let most = 200 + (PageLimit.limits world).OverWorth

              Expect.equal
                  (judge backwards)
                  ([ ChangeGold(ilse, -most) ], [ ChangeGold(fenn, most) ])
                  "Ilse has no coin; the question judges the gold, brought down to the most a sale brings (#312)"
          } ]
