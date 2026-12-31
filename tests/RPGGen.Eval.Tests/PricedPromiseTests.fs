/// A price is not a promise (#287, docs/design/ask-or-pay.md): when the question is asked, and what an answer does. How well
/// it is answered is measured on the saved lines (spikes/ask-price-287).
module RPGGen.Eval.Tests.PricedPromiseTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private market = ExploitFixtures.world "ex-market"
let private fenn = CharacterId "fenn"
let private ilse = CharacterId "chandler-ilse"

let private lore = AddLore "The fog is thick."
let private wage = PromiseReward(ilse, 3, None, "hauling her stock")

let private answer beat ops : Resolution =
    { Beat = beat
      Time = Moments 6
      Ops = ops
      Reply = None
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

/// LM Studio: `word` to the question, and the Resolver's `answers` in turn, the last again and again. Any
/// other question gets no odds. `sent`: the requests to the Resolver.
let private studio (word: string) (answers: Resolution list) (sent: ConcurrentQueue<string>) =
    let odds (word: string) =
        """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
            .Replace("WORD", word)

    { new HttpMessageHandler() with
        override _.SendAsync(request, _) =
            task {
                let! body =
                    match request.Content with
                    | null -> Task.FromResult ""
                    | content -> content.ReadAsStringAsync()

                let reply =
                    if body.Contains "A payment was noted down" then
                        odds word
                    elif body.Contains "\"logprobs\":true" then
                        odds "BANANA"
                    else
                        sent.Enqueue body

                        JsonSerializer.Serialize
                            {| id = "x"
                               ``object`` = "chat.completion"
                               created = 0
                               model = Llm.defaults.Model
                               choices =
                                [ {| index = 0
                                     finish_reason = "stop"
                                     message =
                                      {| role = "assistant"
                                         content = Json.serialize answers[min sent.Count answers.Length - 1] |} |} ] |}

                return
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
            } }

/// The page these answers make, and the requests to the Resolver.
let private play (word: string) (input: string) (answers: Resolution list) : Task<Resolve.Resolved * string list> =
    task {
        let sent = ConcurrentQueue<string>()
        use http = new HttpClient(studio word answers sent)

        let mechanics: Mechanics.Outcome =
            { World = market
              Rolls = []
              Events = []
              Attacked = Set.empty
              Rested = false
              Played = []
              Found = None }

        let! page =
            Resolve.resolveStep
                (Shared.create http Llm.defaults)
                market
                mechanics
                []
                input
                [ { Actor = fenn
                    Intent = "talks to Ilse"
                    Kind = NoRoll "easy" } ]
                (Rng.fixedRolls [ 4 ])
                ignore
                CancellationToken.None

        let (kept: Resolve.Resolved) = Expect.wantOk page "a page"
        return kept, List.ofSeq sent
    }

let private counted (name: string) (page: Resolve.Resolved) =
    page.SettleCalls |> List.filter (fun (call: Llm.CallRecord) -> call.Agent = name) |> List.length

[<Tests>]
let tests =
    testList
        "a price is not a promise (#287)"
        [ test "what a page that only asks a price loses (#490)" {
              let toFenn = Destination(Id.character fenn)
              let lantern = ItemId "hooded-lantern"
              let own = World.itemsHeldBy fenn market |> List.head |> _.Id

              let made =
                  CreateItem
                      { Name = "Spool of Thread"
                        Description = "thread"
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = toFenn
                        Quantity = 1 }

              let kept ops = OnlyAsks.withoutDeal market None ops |> fst

              Expect.equal
                  (kept [ TransferItem(lantern, toFenn); made; ChangeGold(fenn, -2); ChangeGold(ilse, 2); lore ])
                  [ lore ]
                  "a purchase"

              Expect.equal (kept [ made; ChangeGold(ilse, 2) ]) [] "the seller's gain alone"

              Expect.equal
                  (kept [ TransferItem(own, Destination(Id.character ilse)); ChangeGold(fenn, 3); wage ])
                  [ wage ]
                  "a hero's thing sold"

              let toYsolde = TransferItem(own, Destination(Id.character (CharacterId "ysolde")))
              Expect.equal (kept [ toYsolde; ChangeGold(fenn, -2) ]) [] "another hero's thing named for the one on sale"

              let told = OnlyAsks.nothingYet market
              Expect.isSome (told [ lore ]) "nothing moved"
              Expect.isNone (told [ toYsolde ]) "heroes hand things over"
              Expect.isNone (told [ TransferItem(lantern, toFenn) ]) "a gift"
              Expect.isNone (told [ ChangeGold(fenn, 5) ]) "coin"

              let given = TransferItem(own, Destination(Id.character ilse))
              let quest = CompleteQuest(QuestId "the-bell", "It is home.")

              for whole in
                  [ [ TransferItem(lantern, toFenn); lore ]
                    [ ChangeGold(fenn, 5) ]
                    [ wage ]
                    [ given; lore ]
                    [ given; ChangeGold(fenn, 5); quest ]
                    [ ChangeGold(fenn, -2); ChangeGold(CharacterId "ysolde", 2) ] ] do
                  Expect.equal
                      (kept whole)
                      whole
                      "a gift, a reward collected, a promise, a quest's end, coin between heroes"
          }

          test "care that is paid for goes, also where a quest ends (#490)" {
              let anselm = CharacterId "brother-anselm"
              let quest = CompleteQuest(QuestId "the-bell", "It is home.")
              let care payer = TendWound(HealerId(Id.character anselm), fenn, payer, 1)
              let kept ops = OnlyAsks.withoutDeal market None ops |> fst

              Expect.equal
                  (kept [ care fenn; quest; ChangeGold(fenn, 5) ])
                  [ quest; ChangeGold(fenn, 5) ]
                  "the reward stands"

              Expect.equal (kept [ care fenn; lore ]) [ lore ] "alone"

              let dying = Evolve.fold market [ LifeChanged(fenn, Down) ]

              Expect.equal
                  (OnlyAsks.withoutDeal dying None [ care fenn ] |> fst)
                  [ care fenn ]
                  "one who is dying is not haggled over"

              Expect.equal
                  (OnlyAsks.nothingYet market [ quest ])
                  (Some "Nothing is bought yet.")
                  "no word of the reward's coin"
          }

          test "a ware goes back to the one who names its price; a gift stays (#490)" {
              let lantern = TransferItem(ItemId "hooded-lantern", Destination(Id.character fenn))
              let says who words = Some { Who = ReplierId who; Says = words }
              let kept reply = OnlyAsks.withoutDeal market reply [ lantern; lore ] |> fst

              Expect.equal
                  (kept (says (Id.character ilse) "Two gold for the rust and the memory of it."))
                  [ lore ]
                  "priced"

              Expect.equal
                  (kept (says (Id.character ilse) "Take it, child. I have another one."))
                  [ lantern; lore ]
                  "given"

              Expect.equal (kept (says "widow-marta" "She paid two gold for that.")) [ lantern; lore ] "another's word"

              let own = World.itemsHeldBy fenn market |> List.head |> _.Id
              let beside = TransferItem(own, Destination "ysolde")
              let priced = says (Id.character ilse) "Two gold."

              Expect.equal
                  (OnlyAsks.withoutDeal market priced [ lantern; beside; ChangeGold(fenn, 5) ] |> fst)
                  [ beside; ChangeGold(fenn, 5) ]
                  "what else changes hands stands"
          }

          test "the price that the seller names is no coin for the party (hag-05)" {
              let says who words = Some { Who = ReplierId who; Says = words }
              let two = says (Id.character ilse) "Two gold for the lantern, and not a copper less."
              let kept reply ops = OnlyAsks.withoutDeal market reply ops |> fst
              Expect.equal (kept two [ ChangeGold(fenn, 2); lore ]) [ lore ] "her price"
              Expect.equal (kept two [ ChangeGold(fenn, 2); ChangeGold(ilse, -2); lore ]) [ lore ] "from her purse"
              Expect.equal (kept two [ ChangeGold(fenn, 5) ]) [ ChangeGold(fenn, 5) ] "another sum"

              let given = says (Id.character ilse) "Take it, child."
              Expect.equal (kept given [ ChangeGold(fenn, 2) ]) [ ChangeGold(fenn, 2) ] "a gift"
              let marta = says "widow-marta" "Two gold, as I said."
              let paid = [ PayPromise(PromiseId "widow-marta-1", fenn, 2, []); ChangeGold(fenn, 2) ]
              Expect.equal (kept marta paid) paid "a reward"
          }

          test "a haggle is with the one the roll is against, not with somebody who owes a reward (gold-03)" {
              let marta = CharacterId "widow-marta"

              let sways (who: CharacterId option) : PlannedAction =
                  { Actor = CharacterId "ysolde"
                    Intent = "haggles over the lantern"
                    Kind =
                      Check(
                          "haggling",
                          SkillCheck Persuasion,
                          Easy,
                          Normal,
                          who |> Option.map (Id.character >> ObstacleId)
                      ) }

              // "Would she take a bit less?": the reader took Marta, who owes the party twenty gold.
              let reward = Some Asked.Want.Reward
              let mayAsk person actions = OnlyAsks.mayAsk market reward (Some person) actions
              Expect.isTrue (mayAsk marta [ sways (Some ilse) ]) "Ilse owes nothing"
              Expect.equal (OnlyAsks.whom market (Some marta) [ sways (Some ilse) ]) (Some ilse) "she answers"

              for actions in [ []; [ sways None ]; [ sways (Some marta) ] ] do
                  Expect.isFalse (mayAsk marta actions) "a word about the reward"
                  Expect.equal (OnlyAsks.whom market (Some marta) actions) (Some marta) "Marta"

              let two = [ sways (Some ilse); sways (Some marta) ]
              Expect.isFalse (mayAsk ilse two) "one of them owes"
              Expect.equal (OnlyAsks.whom market (Some ilse) two) (Some ilse) "two: as read"
          }

          test "only a promise of coin is asked about" {
              Expect.equal (PricedPromise.promise wage) (Some(ilse, "hauling her stock")) "coin"
              Expect.isNone (PricedPromise.promise (PromiseReward(ilse, 0, Some(ItemId "rope"), "a favour"))) "a thing"
          }
          testTask "a promise for the promiser's own work goes with no repair; any other answer keeps it" {
              let! (page: Resolve.Resolved), (sent: string list) =
                  play "YES" "What does the ride cost?" [ answer "Three gold." [ wage; lore ] ]

              Expect.equal page.Resolution.Ops [ lore ] "no promise"
              Expect.isFalse page.Repaired "and no repair"
              Expect.hasLength sent 1 "one answer"
              Expect.equal (counted "whodropped" page) 1 "counted"

              for word in [ "NO"; "BANANA" ] do
                  let! (page: Resolve.Resolved), (_: string list) =
                      play word "We'll haul your stock." [ answer "Three gold." [ wage ] ]

                  Expect.equal page.Resolution.Ops [ wage ] word
          } ]
