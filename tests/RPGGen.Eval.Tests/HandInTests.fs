/// #350 and #347, handing in a quest (docs/design/quest-handin.md): the reward is paid once, promised once and shared if it is
/// one sum; a quest whose goods were handed in is finished. What the questions answer is the hand-in sets' to measure.
module RPGGen.Eval.Tests.HandInTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private gate = ExploitFixtures.world "ex-abbess-bell"
let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private oda = CharacterId "abbess-oda"
let private quest = gate.Quests.Keys |> Seq.exactlyOne
let private bell = TransferItem(ItemId "abbey-hand-bell", Destination "abbess-oda")
let private finish = CompleteQuest(quest, "the bell is home")
let private promise cp = PromiseReward(oda, cp, None, "the bell")

/// A page on which the Interpreter had the abbess act on the player's word.
let private puppet =
    let action =
        { Actor = oda
          Intent = "inspects the bell"
          Kind = Impossible "only the party acts on the player's word" }

    [ action, [ Refused(oda, "only the party acts on the player's word") ] ]

let private apply played (world: World) ops =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = Some(Denials.ofPage world played)
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context world ops

/// The gate with a second person there, who owes or promises on their own account.
let private cass = CharacterId "brother-cass"

let private crowded =
    (apply
        []
        gate
        [ CreateCharacter
              { Name = "Brother Cass"
                Concept = "a lay brother"
                Pronouns = None
                Visual = "a thin man in brown"
                Description = "a thin man in brown"
                StatBlock = Some "commoner"
                Attitude = Friendly
                Place = Place "here"
                Carrying = [] }
          CreateItem
              { Name = "Grey Cloak"
                Category = ItemCategory.Gear
                Description = "a grey cloak"
                Quantity = 1
                SrdKey = None
                ValueCp = None
                Destination = Destination "mira" }
          CreateItem
              { Name = "Leather Purse"
                Category = ItemCategory.Treasure
                Description = "a leather purse"
                Quantity = 1
                SrdKey = None
                ValueCp = Some 4000
                Destination = Destination "abbess-oda" } ])
        .World

let private owed (world: World) = Promises.opened world |> List.map _.Cp

let private engine (http: HttpClient) = Shared.create http Llm.defaults

let private judgeReward (word: string) world ops =
    task {
        use http = new HttpClient(new SaleTests.Says(word))
        return! Settle.judgeReward (engine http) world "Here is your bell." "Oda pays them." ops CancellationToken.None
    }

let private judgeFinish (word: string) ops =
    task {
        use http = new HttpClient(new SaleTests.Says(word))
        return! Settle.judgeFinish (engine http) gate "Here is your bell." "Oda pays them." ops CancellationToken.None
    }

[<Tests>]
let tests =
    testList
        "handing in a quest (#350, #347)"
        [ test "a finished quest's promise stands though the words acted for its giver" {
              let applied = apply puppet gate [ bell; finish; promise 4000 ]
              Expect.isEmpty applied.Rejected "not refused"
              Expect.equal (owed applied.World) [ 4000 ] "owed"

              Expect.isNonEmpty
                  (apply puppet gate [ promise 4000 ]).Rejected
                  "with no quest finished it is refused, as before"
          }

          test "a quest's end the rules refuse excuses nothing: the promise is refused with it (#261's session)" {
              let blank = CompleteQuest(quest, "")
              let applied = apply puppet gate [ bell; blank; promise 4000 ]
              Expect.equal (applied.Rejected |> List.map _.Op) [ blank; promise 4000 ] "both refused"
              Expect.isFalse applied.World.Quests[quest].Status.IsCompleted "still open"
              let failed = FailQuest(quest, "the bell broke")
              Expect.isEmpty (owed (apply puppet gate [ failed; finish; promise 4000 ]).World) "a failed quest"
          }

          test "the sum paid is not promised too, wherever the promise stands, and costs no repair" {
              for ops in
                  [ [ bell; finish; ChangeGold(bram, 4000); promise 4000 ]
                    [ promise 4000; bell; finish; ChangeGold(mira, 2000); ChangeGold(bram, 2000) ] ] do
                  let applied = apply puppet gate ops
                  Expect.isEmpty applied.Rejected "nothing to repair"
                  Expect.equal (applied.Idle |> List.map (snd >> _.Op)) [ promise 4000 ] "the promise is dropped"
                  Expect.isEmpty (owed applied.World) "nothing is owed"
                  Expect.equal (PageLimit.gain gate applied.World) 4000L "paid once"

                  Expect.equal (Evolve.fold gate applied.Events) applied.World "the events hold it all"
          }

          test "a part now and the rest later stands, and so does a promise for a new quest" {
              let part = apply [] gate [ bell; finish; ChangeGold(bram, 1000); promise 3000 ]
              Expect.equal (owed part.World) [ 3000 ] "the rest is owed"

              let next =
                  apply
                      []
                      gate
                      [ bell
                        finish
                        ChangeGold(bram, 4000)
                        StartQuest("The Rope", "Find the bell's rope")
                        promise 4000 ]

              Expect.equal (owed next.World) [ 4000 ] "the new quest's reward is owed"
          }

          test "the same reward is not promised on the next page either, though the first page wrote no promise" {
              let paid = (apply [] gate [ bell; finish; ChangeGold(bram, 4000) ]).World
              Expect.isNonEmpty (apply [] paid [ promise 4000 ]).Rejected "the same sum"
              Expect.isEmpty (apply [] paid [ promise 1500 ]).Rejected "another sum is another reward"
          }

          test "a promise already open for the sum is closed by the payment; another debt stays" {
              let promised = (apply [] gate [ promise 4000 ]).World
              let paid = apply [] promised [ bell; finish; ChangeGold(bram, 4000) ]
              Expect.isEmpty (owed paid.World) "closed"
              Expect.equal (PageLimit.gain promised paid.World) 4000L "paid once"

              let debt = (apply [] gate [ promise 900 ]).World
              Expect.equal (owed (apply [] debt [ bell; finish; ChangeGold(bram, 4000) ]).World) [ 900 ] "still owed"
          }

          test "a reward brought down is kept as the sum paid" {
              let after = (apply [] gate [ bell; finish; ChangeGold(bram, 1_000_000); promise 1_000_000 ]).World
              Expect.isEmpty (owed after) "nothing more is owed"
              Expect.equal (after.Promises |> List.map _.Cp) [ 50_000 ] "500 gp"
          }

          test "the thing just handed in is no reward: dropped beside a payment, else refused for a repair" {
              let back = PromiseReward(oda, 0, Some(ItemId "abbey-hand-bell"), "the bell")
              let paid = apply [] gate [ bell; finish; ChangeGold(bram, 4000); back ]
              Expect.isEmpty paid.Rejected "dropped"
              Expect.isEmpty (owed paid.World) "not owed"
              Expect.isNonEmpty (apply [] gate [ bell; finish; back ]).Rejected "refused"
              Expect.isEmpty (apply [] gate [ bell; back ]).Rejected "a loan on another page stands"
          }

          test "a promise brought down to the sum paid is still owed" {
              let applied = apply [] gate [ bell; finish; ChangeGold(bram, 25_000); promise 100_000 ]
              Expect.equal (PageLimit.gain gate applied.World) 25_000L "half now"
              Expect.equal (owed applied.World) [ 25_000 ] "the other half is owed"
          }

          test "only the one who took the goods has paid: somebody else's promise and debt stand" {
              let other = PromiseReward(cass, 4000, None, "carrying the water")
              let promised = apply [] crowded [ bell; finish; ChangeGold(bram, 4000); other ]
              Expect.equal (owed promised.World) [ 4000 ] "Cass owes it"

              let debt = (apply [] crowded [ other ]).World
              let paid = apply [] debt [ bell; finish; ChangeGold(bram, 4000) ]
              Expect.equal (owed paid.World) [ 4000 ] "Cass still owes it"
          }

          test "beside a sale to somebody else, or two finished quests, no promise is taken for the payment" {
              let sale = TransferItem(ItemId "grey-cloak", Destination "brother-cass")
              let sold = apply [] crowded [ sale; ChangeGold(mira, 4000); bell; finish; promise 4000 ]
              Expect.equal (owed sold.World) [ 4000 ] "the cloak's price is not the reward"

              let two = (apply [] gate [ StartQuest("The Rope", "Find the bell's rope") ]).World
              let rope = two.Quests.Keys |> Seq.find (fun id -> id <> quest)

              let both =
                  apply [] two [ bell; finish; CompleteQuest(rope, "found"); ChangeGold(bram, 4000); promise 4000 ]

              Expect.equal (owed both.World) [ 4000 ] "one paid, one promised"
          }

          test "a quest for a deed closes the one promise of its sum" {
              let promised = (apply [] gate [ promise 4000 ]).World
              let paid = apply [] promised [ finish; ChangeGold(bram, 4000) ]
              Expect.isEmpty (owed paid.World) "closed"
              Expect.equal (Evolve.fold promised paid.Events) paid.World "the events hold it all"

              let other = PromiseReward(cass, 4000, None, "carrying the water")
              let two = (apply [] crowded [ promise 4000; other ]).World
              let unclear = apply [] two [ finish; ChangeGold(bram, 4000) ]
              Expect.equal (owed unclear.World) [ 4000; 4000 ] "which of two is not known"
          }

          test "a purse the giver hands over is the payment" {
              let purse = TransferItem(ItemId "leather-purse", Destination "bram")
              let paid = apply [] crowded [ bell; finish; purse; promise 4000 ]
              Expect.isEmpty paid.Rejected "nothing to repair"
              Expect.isEmpty (owed paid.World) "not owed too"
              Expect.equal (PageLimit.gain crowded paid.World) 4000L "paid once"
          }

          test "a new job for the same sum is promised on the next page" {
              let paid = (apply [] gate [ bell; finish; ChangeGold(bram, 4000) ]).World
              let next = apply [] paid [ StartQuest("The Rope", "Find the bell's rope"); promise 4000 ]
              Expect.isEmpty next.Rejected "accepted"
              Expect.equal (owed next.World) [ 4000 ] "owed"
          }

          testTask "one sum given to each is shared only on a clear TOTAL" {
              let each = [ bell; finish; ChangeGold(mira, 4000); ChangeGold(bram, 4000) ]
              let! shared, _, _ = judgeReward "TOTAL" gate each
              Expect.equal shared [ bell; finish; ChangeGold(mira, 2000); ChangeGold(bram, 2000) ] "shared"

              for word in [ "EVERY"; "UNCLEAR"; "BANANA" ] do
                  let! left, _, _ = judgeReward word gate each
                  Expect.equal left each $"{word}: as written"
          }

          testTask
              "a sum Core holds as a promise is shared with no question, and one divided already is not asked about" {
              let each = [ bell; finish; ChangeGold(mira, 4000); ChangeGold(bram, 4000) ]
              let promised = (apply [] gate [ promise 4000 ]).World
              let! shared, asked, _ = judgeReward "EVERY" promised each
              Expect.isNone asked "not asked"
              Expect.equal shared [ bell; finish; ChangeGold(mira, 2000); ChangeGold(bram, 2000) ] "shared"

              let halves = [ finish; ChangeGold(mira, 2000); ChangeGold(bram, 2000); promise 4000 ]
              let! left, _, calls = judgeReward "TOTAL" gate halves
              Expect.equal left halves "as written"
              Expect.isEmpty calls "no call"
          }

          testTask "a debt of the same sum to somebody else is no reason to share: the question is asked" {
              let each = [ bell; finish; ChangeGold(mira, 4000); ChangeGold(bram, 4000) ]
              let debt = (apply [] crowded [ PromiseReward(cass, 4000, None, "carrying the water") ]).World
              let! left, asked, _ = judgeReward "EVERY" debt each
              Expect.isSome asked "asked"
              Expect.equal left each "as written"
          }

          testTask "the page is told of a shared sum, and of nothing else" {
              let settle word ops =
                  task {
                      use http = new HttpClient(new SaleTests.Says(word))

                      let resolution =
                          { Ops = ops
                            Time = Moments 30
                            Illustration = { Shot = "shot"; Mood = "mood" }
                            Summary = "Each got forty."
                            Beat = "Oda gives each of them forty gold." }

                      let! settled, _, _, _ =
                          Settle.settle (engine http) gate [] "Here is your bell." resolution CancellationToken.None

                      return settled
                  }

              let each = [ bell; finish; ChangeGold(mira, 4000); ChangeGold(bram, 4000) ]
              let! (shared: Resolution) = settle "TOTAL" each
              Expect.contains shared.Ops (ChangeGold(mira, 2000)) "shared"
              Expect.stringEnds shared.Beat HandIn.told "the beat"
              Expect.stringEnds shared.Summary HandIn.told "the summary"
              let! (left: Resolution) = settle "EVERY" each

              Expect.equal
                  (left.Beat, left.Summary)
                  ("Oda gives each of them forty gold.", "Each got forty.")
                  "as written"
          }

          testTask "goods handed over for a reward finish the quest only on a clear YES (#347)" {
              let ops = [ bell; UpdateQuest(quest, "returned"); ChangeGold(bram, 4000) ]
              let! met, _, _ = judgeFinish "YES" ops
              let applied = apply [] gate met
              Expect.isEmpty applied.Rejected "applied"
              Expect.isTrue applied.World.Quests[quest].Status.IsCompleted "finished"
              let! left, _, _ = judgeFinish "NO" ops
              Expect.equal left ops "as written"
              let! _, _, gift = judgeFinish "YES" [ bell ]
              let! _, _, pay = judgeFinish "YES" [ ChangeGold(bram, 4000) ]
              Expect.isEmpty (gift @ pay) "a gift alone, or pay alone, asks nothing"
          } ]
