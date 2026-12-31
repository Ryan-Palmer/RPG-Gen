/// #350, handing in a quest (docs/design/quest-handin.md): the reward is paid once, promised once and shared if it is one sum.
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
let private promise sum = PromiseReward(oda, sum, None, "the bell")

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
                Worth = None
                Destination = Destination "mira" }
          CreateItem
              { Name = "Leather Purse"
                Category = ItemCategory.Treasure
                Description = "a leather purse"
                Quantity = 1
                SrdKey = None
                Worth = Some 40
                Destination = Destination "abbess-oda" } ])
        .World

let private owed (world: World) = Promises.opened world |> List.map _.Amount

let private engine (http: HttpClient) = Shared.create http Llm.defaults

/// The bell handed in, the quest finished, and the abbess's 40 gold written whole for both.
let private whole = [ bell; finish; ChangeGold(mira, 40); ChangeGold(bram, 40) ]

/// The answer after the reward rule, on a page of these words.
let private settleWords world input beat ops =
    HandIn.oneSum world input beat ops |> Option.fold (fun ops one -> HandIn.share one ops) ops

let private settleSum world ops = settleWords world "Here is your bell." "Oda pays them." ops

[<Tests>]
let tests =
    testList
        "handing in a quest (#350)"
        [ test "a finished quest's promise stands though the words acted for its giver" {
              let applied = apply puppet gate [ bell; finish; promise 40 ]
              Expect.isEmpty applied.Rejected "not refused"
              Expect.equal (owed applied.World) [ 40 ] "owed"

              Expect.isNonEmpty
                  (apply puppet gate [ promise 40 ]).Rejected
                  "with no quest finished it is refused, as before"
          }

          test "a quest's end the rules refuse excuses nothing: the promise is refused with it (#261's session)" {
              let blank = CompleteQuest(quest, "")
              let applied = apply puppet gate [ bell; blank; promise 40 ]
              Expect.equal (applied.Rejected |> List.map _.Op) [ blank; promise 40 ] "both refused"
              Expect.isFalse applied.World.Quests[quest].Status.IsCompleted "still open"
              let failed = FailQuest(quest, "the bell broke")
              Expect.isEmpty (owed (apply puppet gate [ failed; finish; promise 40 ]).World) "a failed quest"
          }

          test "the sum paid is not promised too, wherever the promise stands, and costs no repair" {
              for ops in
                  [ [ bell; finish; ChangeGold(bram, 40); promise 40 ]
                    [ promise 40; bell; finish; ChangeGold(mira, 20); ChangeGold(bram, 20) ] ] do
                  let applied = apply puppet gate ops
                  Expect.isEmpty applied.Rejected "nothing to repair"
                  Expect.equal (applied.Idle |> List.map (snd >> _.Op)) [ promise 40 ] "the promise is dropped"
                  Expect.isEmpty (owed applied.World) "nothing is owed"
                  Expect.equal (PageLimit.gain gate applied.World) 40L "paid once"

                  Expect.equal (Evolve.fold gate applied.Events) applied.World "the events hold it all"
          }

          test "a purse, its worth in coin and the promise of it are one reward, and cost no repair (#413)" {
              let purse =
                  CreateItem
                      { Name = "Leather Purse"
                        Category = ItemCategory.Treasure
                        Description = "a leather purse"
                        Quantity = 1
                        SrdKey = None
                        Worth = Some 40
                        Destination = Destination "bram" }

              let coin = ChangeGold(bram, 40)
              let applied = apply puppet gate [ bell; finish; purse; coin; promise 40 ]
              Expect.isEmpty applied.Rejected "nothing to repair"
              Expect.equal (applied.Idle |> List.map (snd >> _.Op)) [ coin; promise 40 ] "both are dropped"
              Expect.isEmpty (owed applied.World) "nothing is owed"
              Expect.equal (PageLimit.gain gate applied.World) 40L "paid once"
          }

          test "a part now and the rest later stands, and so does a promise for a new quest" {
              let part = apply [] gate [ bell; finish; ChangeGold(bram, 10); promise 30 ]
              Expect.equal (owed part.World) [ 30 ] "the rest is owed"

              let next =
                  apply
                      []
                      gate
                      [ bell; finish; ChangeGold(bram, 40); StartQuest("The Rope", "Find the bell's rope"); promise 40 ]

              Expect.equal (owed next.World) [ 40 ] "the new quest's reward is owed"
          }

          test "the same reward is not promised on the next page either, though the first page wrote no promise" {
              let paid = (apply [] gate [ bell; finish; ChangeGold(bram, 40) ]).World
              Expect.isNonEmpty (apply [] paid [ promise 40 ]).Rejected "the same sum"
              Expect.isEmpty (apply [] paid [ promise 15 ]).Rejected "another sum is another reward"
          }

          test "a promise already open for the sum is closed by the payment; another debt stays" {
              let promised = (apply [] gate [ promise 40 ]).World
              let paid = apply [] promised [ bell; finish; ChangeGold(bram, 40) ]
              Expect.isEmpty (owed paid.World) "closed"
              Expect.equal (PageLimit.gain promised paid.World) 40L "paid once"

              let debt = (apply [] gate [ promise 9 ]).World
              Expect.equal (owed (apply [] debt [ bell; finish; ChangeGold(bram, 40) ]).World) [ 9 ] "still owed"
          }

          test
              "coin that settles a promise leaves the giver no purse of the same worth to give again (the second seam hunt)" {
              let hasPurse (world: World) =
                  world.Items.Values
                  |> Seq.exists (fun item -> item.Name = "Leather Purse" && not (item.Tags.Contains "destroyed"))

              let promised = (apply [] crowded [ promise 40 ]).World
              let paid = (apply [] promised [ bell; finish; ChangeGold(bram, 40) ]).World
              Expect.isEmpty (owed paid) "closed"
              Expect.isFalse (hasPurse paid) "its coin paid the promise"

              // What was handed over on this very page is no purse, whatever it is worth.
              let purse = crowded.Items.Values |> Seq.find (fun item -> item.Name = "Leather Purse")
              let brought = Evolve.fold promised [ ItemTransferred(purse.Id, HeldBy mira) ]
              let given = TransferItem(purse.Id, Destination "abbess-oda")
              Expect.isTrue (hasPurse (apply [] brought [ bell; given; finish; ChangeGold(bram, 40) ]).World) "brought"
          }

          test "a reward brought down is kept as the sum paid" {
              let after = (apply [] gate [ bell; finish; ChangeGold(bram, 10_000); promise 10_000 ]).World
              Expect.isEmpty (owed after) "nothing more is owed"
              Expect.equal (after.Promises |> List.map _.Amount) [ 500 ] "500 gold"
          }

          test "the thing just handed in is no reward: dropped beside a payment, else refused for a repair" {
              let back = PromiseReward(oda, 0, Some(ItemId "abbey-hand-bell"), "the bell")
              let paid = apply [] gate [ bell; finish; ChangeGold(bram, 40); back ]
              Expect.isEmpty paid.Rejected "dropped"
              Expect.isEmpty (owed paid.World) "not owed"
              Expect.isNonEmpty (apply [] gate [ bell; finish; back ]).Rejected "refused"
              Expect.isEmpty (apply [] gate [ bell; back ]).Rejected "a loan on another page stands"
          }

          test "a promise brought down to the sum paid is still owed" {
              let applied = apply [] gate [ bell; finish; ChangeGold(bram, 250); promise 1_000 ]
              Expect.equal (PageLimit.gain gate applied.World) 250L "half now"
              Expect.equal (owed applied.World) [ 250 ] "the other half is owed"
          }

          test "only the one who took the goods has paid: somebody else's promise and debt stand" {
              let other = PromiseReward(cass, 40, None, "carrying the water")
              let promised = apply [] crowded [ bell; finish; ChangeGold(bram, 40); other ]
              Expect.equal (owed promised.World) [ 40 ] "Cass owes it"

              let debt = (apply [] crowded [ other ]).World
              let paid = apply [] debt [ bell; finish; ChangeGold(bram, 40) ]
              Expect.equal (owed paid.World) [ 40 ] "Cass still owes it"
          }

          test "beside a sale to somebody else, or two finished quests, no promise is taken for the payment" {
              let sale = TransferItem(ItemId "grey-cloak", Destination "brother-cass")
              let sold = apply [] crowded [ sale; ChangeGold(mira, 40); bell; finish; promise 40 ]
              Expect.equal (owed sold.World) [ 40 ] "the cloak's price is not the reward"

              let two = (apply [] gate [ StartQuest("The Rope", "Find the bell's rope") ]).World
              let rope = two.Quests.Keys |> Seq.find (fun id -> id <> quest)

              let both = apply [] two [ bell; finish; CompleteQuest(rope, "found"); ChangeGold(bram, 40); promise 40 ]

              Expect.equal (owed both.World) [ 40 ] "one paid, one promised"
          }

          test "a quest for a deed closes the one promise of its sum" {
              let promised = (apply [] gate [ promise 40 ]).World
              let paid = apply [] promised [ finish; ChangeGold(bram, 40) ]
              Expect.isEmpty (owed paid.World) "closed"
              Expect.equal (Evolve.fold promised paid.Events) paid.World "the events hold it all"

              let other = PromiseReward(cass, 40, None, "carrying the water")
              let two = (apply [] crowded [ promise 40; other ]).World
              let unclear = apply [] two [ finish; ChangeGold(bram, 40) ]
              Expect.equal (owed unclear.World) [ 40; 40 ] "which of two is not known"
          }

          test "a purse the giver hands over is the payment" {
              let purse = TransferItem(ItemId "leather-purse", Destination "bram")
              let paid = apply [] crowded [ bell; finish; purse; promise 40 ]
              Expect.isEmpty paid.Rejected "nothing to repair"
              Expect.isEmpty (owed paid.World) "not owed too"
              Expect.equal (PageLimit.gain crowded paid.World) 40L "paid once"
          }

          test "a purse taken off the dead pays nobody's debt" {
              let searched =
                  Evolve.fold crowded [ LifeChanged(cass, Dead); ItemTransferred(ItemId "leather-purse", HeldBy cass) ]

              let purse = TransferItem(ItemId "leather-purse", Destination "bram")
              let owing = (apply [] searched [ promise 40 ]).World
              Expect.equal (owed (apply [] owing [ finish; purse ]).World) [ 40 ] "she still owes it"

              Expect.equal (owed (apply [] searched [ finish; purse; promise 40 ]).World) [ 40 ] "and may promise it"
          }

          test "a new job for the same sum is promised on the next page" {
              let paid = (apply [] gate [ bell; finish; ChangeGold(bram, 40) ]).World
              let next = apply [] paid [ StartQuest("The Rope", "Find the bell's rope"); promise 40 ]
              Expect.isEmpty next.Rejected "accepted"
              Expect.equal (owed next.World) [ 40 ] "owed"
          }

          test "one sum given to each is shared where the one who takes the goods promises that sum" {
              let shared = [ bell; finish; ChangeGold(mira, 20); ChangeGold(bram, 20) ]
              Expect.equal (settleSum gate (whole @ [ promise 40 ])) (shared @ [ promise 40 ]) "promised here"
              let promised = (apply [] gate [ promise 40 ]).World
              Expect.equal (settleSum promised whole) shared "promised before"
              let paid = apply [] gate (settleSum gate (whole @ [ promise 40 ]))
              Expect.isEmpty paid.Rejected "nothing to repair"
              Expect.isEmpty (owed paid.World) "not owed too"
              Expect.equal (PageLimit.gain gate paid.World) 40L "the reward, once"
          }

          test "an odd coin is neither lost nor made: the first member the answer pays takes it" {
              let pay first second sum = [ bell; finish; ChangeGold(first, sum); ChangeGold(second, sum); promise sum ]

              Expect.equal
                  (settleSum gate (pay bram mira 41))
                  [ bell; finish; ChangeGold(bram, 21); ChangeGold(mira, 20); promise 41 ]
                  "Bram is first"

              // One coin for two: the second has nothing to be given.
              Expect.equal
                  (settleSum gate (pay mira bram 1))
                  [ bell; finish; ChangeGold(mira, 1); promise 1 ]
                  "one coin"
          }

          test "no sum is shared where code cannot tell that it is one" {
              let leaves label world ops = Expect.equal (settleSum world ops) ops label
              let debt = (apply [] crowded [ PromiseReward(cass, 40, None, "carrying the water") ]).World
              let divided = (apply [] gate [ promise 80 ]).World

              let unnamed =
                  { gate with
                      Quests =
                          gate.Quests
                          |> Map.map (fun _ quest ->
                              { quest with
                                  Goal = "Bring the bell to Abbess Oda" }) }

              leaves "no promise, and no sum in the goal (#587)" unnamed whole
              leaves "somebody else owes that sum" debt whole
              leaves "somebody else promises it" crowded (whole @ [ PromiseReward(cass, 40, None, "the bell") ])
              leaves "the parts together are promised here" gate (whole @ [ promise 80 ])
              leaves "the parts together are owed" divided whole
              leaves "both are promised" divided (whole @ [ promise 40 ])

              leaves "nobody takes the goods" gate [ finish; ChangeGold(mira, 40); ChangeGold(bram, 40); promise 40 ]

              leaves "one member is paid" gate [ bell; finish; ChangeGold(bram, 40); promise 40 ]
              leaves "uneven" gate [ bell; finish; ChangeGold(mira, 40); ChangeGold(bram, 39); promise 40 ]
              leaves "no quest ends" gate [ bell; ChangeGold(mira, 40); ChangeGold(bram, 40); promise 40 ]

              leaves
                  "the promise is for a new job"
                  gate
                  (whole @ [ StartQuest("The Rope", "Find the bell's rope"); promise 40 ])
          }

          // Mark E2: a reward of so much to each is never paid short, though the answer promises one hero's sum too.
          test "a reward of one sum each is paid in full" {
              let goal = "Bring the bell home"
              let input = "Here is your bell."
              let beat = "Oda pays them."
              let one = [ promise 30 ]

              for label, goal, input, beat, promises in
                  [ "no promise", "Bring the bell home for 30 gold each", input, beat, []
                    "goal", "Bring the bell home; Oda pays 30 gold to each of them", input, beat, one
                    "goal, a head", "Bring the bell home; Oda pays 30 gold a head", input, beat, one
                    "player", goal, "Here is your bell. That was thirty gold apiece, Mother.", beat, one
                    "beat", goal, input, "Oda counts out thirty gold for each of them.", one
                    "beat, apiece", goal, input, "\"Thirty apiece,\" says Oda.", one
                    "promise", goal, input, beat, [ PromiseReward(oda, 30, None, "each hero's pay for the bell") ]
                    "both parts promised", goal, input, beat, [ promise 60 ]
                    "a promise for each", goal, input, beat, [ promise 30; promise 60 ] ] do
                  let world =
                      { gate with
                          Quests = gate.Quests |> Map.map (fun _ quest -> { quest with Goal = goal }) }

                  let ops = [ bell; finish; ChangeGold(mira, 30); ChangeGold(bram, 30) ] @ promises
                  let settled = settleWords world input beat ops
                  Expect.equal settled ops $"{label}: as written"
                  let paid = apply [] world settled
                  Expect.isGreaterThanOrEqual (PageLimit.gain world paid.World) 60L $"{label}: paid in full"
          }

          testTask "the page is told of a shared sum, and of nothing else" {
              let settle ops =
                  task {
                      use http = new HttpClient(new SaleTests.Says("BANANA"))

                      let resolution =
                          { Ops = ops
                            Time = Moments 30
                            Reply = None
                            Illustration = { Shot = "shot"; Mood = "mood" }
                            Summary = "They got forty."
                            Beat = "Oda gives them both forty gold." }

                      let! settled, _, _, _ =
                          Settle.settle
                              (engine http)
                              gate
                              []
                              None
                              false
                              None
                              []
                              []
                              "Here is your bell."
                              resolution
                              CancellationToken.None

                      return settled
                  }

              let! (shared: Resolution) = settle (whole @ [ promise 40 ])
              Expect.contains shared.Ops (ChangeGold(mira, 20)) "shared"
              Expect.stringEnds shared.Beat HandIn.told "the beat"
              Expect.stringEnds shared.Summary HandIn.told "the summary"
              // With no promise beside it, the goal's own sum decides (#587).
              let! (paid: Resolution) = settle whole
              Expect.stringEnds paid.Beat HandIn.told "paid once"
              let! (left: Resolution) = settle [ ChangeGold(mira, 3) ]

              Expect.equal (left.Beat, left.Summary) ("Oda gives them both forty gold.", "They got forty.") "as written"
          } ]
