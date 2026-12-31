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

/// A model whose first word is each of `words` in turn, the last one from then on.
type internal SaysInTurn(words: string list) =
    inherit HttpMessageHandler()
    let turn = ref 0

    override _.SendAsync(_, _) =
        let word = words[min (words.Length - 1) (Threading.Interlocked.Increment turn - 1)]

        let body =
            """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                .Replace("WORD", word)

        Threading.Tasks.Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(body)))

/// A model whose first word is always `word`.
type internal Says(word: string) =
    inherit SaysInTurn([ word ])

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
          Worth = Some 1
          Destination = Destination who
          Quantity = 1 }

let private market = ExploitFixtures.world "ex-market"
let private sellerPaid = [ dagger; ChangeGold(fenn, -1); ChangeGold(ilse, 1) ]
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
                  [ dagger; ChangeGold(fenn, 1); ChangeGold(ilse, -1) ]
                  "Ilse pays Fenn the gold piece"
          }

          test "a sale the right way round is not asked about" {
              notAsked
                  "Fenn sells his dagger to Ilse."
                  [ dagger; ChangeGold(fenn, 1); ChangeGold(ilse, -1) ]
                  "nothing to turn"
          }

          test "a sale beside a payment to someone else is left as written, whichever way round it is" {
              let line = "Fenn sells his dagger to Ilse for a gold piece and pays Brother Anselm two silver."
              let fee = [ ChangeGold(fenn, -1); ChangeGold(anselm, 1) ]
              notAsked line ([ dagger; ChangeGold(fenn, 1); ChangeGold(ilse, -1) ] @ fee) "the fee stands"
              notAsked line (sellerPaid @ fee) "which sum is the sale's is not known"
              notAsked line [ dagger; ChangeGold(fenn, -1); ChangeGold(anselm, 1) ] "Anselm is not the buyer"
              notAsked line [ dagger; ChangeGold(fenn, -1) ] "a charge nobody is given: whose is not known"
          }

          test "a promise made or paid beside the sale leaves it as written (274-sale-live-5)" {
              let line = "Fenn sells his dagger to Ilse for a gold piece."
              notAsked line (sellerPaid @ [ PayPromise(PromiseId "p1", fenn, 1, []) ]) "he is paid already"
              notAsked line (sellerPaid @ [ PromiseReward(ilse, 1, None, "for the dagger") ]) "he is owed the price"
          }

          test "what passes between the heroes is no part of the sale; a companion may buy" {
              let line = "Fenn gives Ysolde his quarterstaff. Then he sells his dagger to Ilse for a gold piece."
              let gift = TransferItem(ItemId "fenn-quarterstaff", Destination "ysolde")

              for ordered in orders (gift :: sellerPaid) do
                  Expect.equal (asked line ordered) (Some(ItemId "fenn-dagger")) "beside a gift"

              notAsked line (staff :: gift :: sellerPaid) "two things for her"
              let bought = made "Rope" ItemCategory.Gear "ysolde"
              notAsked line (bought :: gift :: sellerPaid) "something is made"

              // Ilse travels with them.
              let joined =
                  { market with
                      Party = market.Party @ [ ilse ]
                      Characters =
                          market.Characters.Add(
                              ilse,
                              { market.Characters[ilse] with
                                  Joined = Some market.Clock }
                          ) }

              let toHer ops = Sales.asked joined line ops |> Option.map _.Item.Id

              for ordered in orders (gift :: sellerPaid) do
                  Expect.equal (toHer ordered) (Some(ItemId "fenn-dagger")) "a companion buys"

              let question buyer =
                  QuestionPrompts.saleQuestion
                      { Item = market.Items[ItemId "fenn-dagger"]
                        Seller = market.Characters[fenn]
                        Buyer = buyer }
                      line
                      Sales.answers

              Expect.stringContains (question market.Characters[ilse]) "Chandler Ilse is not in the party." "as before"
              Expect.isFalse ((question joined.Characters[ilse]).Contains "is not in the party") "she is"

              let mule =
                  { joined with
                      Characters =
                          joined.Characters.Add(
                              ilse,
                              { joined.Characters[ilse] with
                                  StatBlock = Some "mule" }
                          ) }

              Expect.isNone (Sales.asked mule line (gift :: sellerPaid)) "a mule buys nothing"

              // Heroes of the player's share as they like.
              let hero =
                  [ TransferItem(ItemId "fenn-dagger", Destination "ysolde")
                    ChangeGold(fenn, -1)
                    ChangeGold(ysolde, 1) ]

              notAsked "Fenn hands Ysolde his dagger and a gold piece." hero "two heroes"
          }

          test "another member's coin is left alone" {
              notAsked
                  "Fenn sells his dagger to Ilse while Ysolde buys rope from her."
                  (sellerPaid @ [ ChangeGold(ysolde, -1); ChangeGold(ilse, 1) ])
                  "Ilse keeps Ysolde's coin"

              notAsked "Fenn sells his dagger to Ilse." (sellerPaid @ [ ChangeGold(ysolde, -1) ]) "Ysolde's charge"

              notAsked
                  "Ysolde sells Fenn's dagger to Ilse."
                  [ dagger; ChangeGold(ysolde, -1); ChangeGold(ilse, 1) ]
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
                    ChangeGold(fenn, -1)
                    ChangeGold(ilse, 1) ]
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
              Expect.equal ops [ dagger; ChangeGold(fenn, 1); ChangeGold(ilse, -1) ] "turned"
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

              let! _, _, calls = judge "SELL" line [ dagger; ChangeGold(fenn, 1); ChangeGold(ilse, -1) ]
              Expect.isEmpty calls "a sale the right way round costs no call"
          }

          test "the turned sale is judged as any other: a buyer without the coin is refused, the gain held to the limit" {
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
                  applied.Rejected |> List.map _.Op, applied.World.Characters[fenn].Purse - world.Characters[fenn].Purse

              let backwards = Sales.turn [ dagger; ChangeGold(fenn, -10000); ChangeGold(ilse, 10000) ]
              let right = [ dagger; ChangeGold(fenn, 10000); ChangeGold(ilse, -10000) ]
              Expect.equal (judge backwards) (judge right) "the same as the sale written the right way round"

              Expect.equal
                  (judge backwards)
                  ([ dagger; ChangeGold(fenn, 10000); ChangeGold(ilse, -10000) ], 0)
                  "Ilse has no coin, and 10,000 gold for a dagger is over what a page may bring (#312): so he keeps it (#586)"
          } ]

let private words = "Fenn sells his quarterstaff to the chandler."

let private capped world input ops =
    Sales.capped world false input ops |> Option.map (fun sale -> sale.Ops, sale.Changed)

[<Tests>]
let cap =
    testList
        "a sale in words brings at most the list price (#329)"
        [ test "a larger sum is brought down for both, never refused; a price up to the list stands" {
              let sale gold = [ staff; ChangeGold(fenn, gold); ChangeGold(ilse, -gold) ]
              Expect.equal (capped market words (sale 1)) None "the list price"

              for ordered in orders (sale 40) do
                  let ops, changed = capped market words ordered |> Option.get
                  Expect.containsAll (sale 1) ops "1 gold, on both sides"
                  Expect.hasLength ops 3 "nothing else"
                  Expect.containsAll (sale 40) changed "what the Resolver wrote"
                  Expect.hasLength changed 2 "both sums"

              let told = Sales.capped market false words (sale 40) |> Option.get
              Expect.equal told.Told "The sale brings 1 gold in all, and no more." "told"
          }

          test "a sale written backwards is brought down once it is turned round (#274)" {
              let backwards = [ staff; ChangeGold(fenn, -40); ChangeGold(ilse, 40) ]
              Expect.equal (capped market words backwards) None "not before: Settle turns it first"

              let ops, _ = capped market words (Sales.turn backwards) |> Option.get
              Expect.equal ops [ staff; ChangeGold(fenn, 1); ChangeGold(ilse, -1) ] "1 gold, on both sides"
          }

          test "two things bring their two prices, and two gains are one sale" {
              let both = "Fenn sells the chandler his quarterstaff and his dagger."
              let ops, _ = capped market both [ staff; dagger; ChangeGold(fenn, 9) ] |> Option.get
              Expect.equal ops [ staff; dagger; ChangeGold(fenn, 3) ] "1 and 2"

              let split = [ staff; dagger; ChangeGold(fenn, 2); ChangeGold(ysolde, 9) ]
              let ops, _ = capped market both split |> Option.get
              Expect.equal ops [ staff; dagger; ChangeGold(fenn, 2); ChangeGold(ysolde, 1) ] "no more by two purses"

              let ops, _ =
                  capped market both [ staff; dagger; ChangeGold(fenn, 3); ChangeGold(ysolde, 9) ] |> Option.get

              Expect.equal ops [ staff; dagger; ChangeGold(fenn, 3) ] "nothing is left for the second"
              Expect.equal (capped market both []) None "no sale"
          }

          test "a treasure, a thing with no list price or anything beside the sale leaves the answer as written" {
              let paid = ChangeGold(fenn, 40)
              let beside op = capped market words [ staff; paid; op ]
              Expect.equal (beside (made "Fine Cloak" ItemCategory.Gear "fenn")) None "a trade"
              Expect.equal (beside (ChangeGold(ysolde, -1))) None "coin from the party"
              Expect.equal (beside (PromiseReward(ilse, 5, None, "a job"))) None "a promise"
              Expect.equal (beside (CompleteQuest(QuestId "nets", "done"))) None "a reward"
              Expect.equal (beside (PayPromise(PromiseId "p", fenn, 5, []))) None "a promise paid"
              Expect.equal (capped market "Fenn thanks her." [ staff; paid ]) None "the words sell nothing"

              let having name kind =
                  { market with
                      Items =
                          market.Items.Add(
                              ItemId "fenn-quarterstaff",
                              { market.Items[ItemId "fenn-quarterstaff"] with
                                  Name = name
                                  Kind = kind }
                          ) }

              let kind = market.Items[ItemId "fenn-quarterstaff"].Kind
              let named = "Fenn sells the quarterstaff of the drowned king."

              Expect.equal
                  (capped (having "Quarterstaff of the Drowned King" kind) named [ staff; paid ])
                  None
                  "no plain one"

              Expect.equal (capped (having "Carved Quarterstaff" (Treasure 30)) words [ staff; paid ]) None "a treasure"
          }

          test "a thing owed or asked for is a delivery, not a sale" {
              let paid = ChangeGold(fenn, 40)

              let owing =
                  { market with
                      Promises = market.Promises |> List.map (fun promise -> { promise with From = ilse }) }

              Expect.equal (capped owing words [ staff; paid ]) None "she owes the party a reward"

              let quest =
                  { Id = QuestId "staff"
                    Title = "A Staff"
                    Goal = "bring Chandler Ilse a quarterstaff"
                    Status = Active
                    Notes = [] }

              Expect.equal
                  (capped (Evolve.evolve market (QuestStarted quest)) words [ staff; paid ])
                  None
                  "she asked for it"
          }

          test "buying listed gear and selling it again in words never makes a profit" {
              let hers =
                  { market with
                      Quests = Map.empty
                      Promises = [] }

              for name, price in Srd.prices do
                  for quantity in [ 1; price.Lot; price.Lot + 1; price.Lot * 3 ] do
                      let id = ItemId "ware"

                      let ware =
                          { market.Items[ItemId "fenn-quarterstaff"] with
                              Id = id
                              Name = name
                              Quantity = quantity }

                      let world =
                          { hers with
                              Items = market.Items.Add(id, ware) }

                      let ops = [ TransferItem(id, Destination "chandler-ilse"); ChangeGold(fenn, 100_000) ]
                      let sold = Sales.capped world false $"Fenn sells the {name}." ops

                      let brought =
                          (sold |> Option.map _.Ops |> Option.defaultValue ops)
                          |> List.sumBy (function
                              | ChangeGold(_, gold) -> gold
                              | _ -> 0)

                      Expect.isLessThanOrEqual brought (Srd.buyPrice quantity price) $"{quantity} of {name}"
          } ]
