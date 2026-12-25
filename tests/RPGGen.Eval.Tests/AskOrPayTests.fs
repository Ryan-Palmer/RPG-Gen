/// Asking is not buying, and a price is not a promise (#490, #287, docs/design/ask-or-pay.md): when the two questions are
/// asked, and what an answer does. How well they are answered is measured on the saved lines (spikes/ask-price-287).
module RPGGen.Eval.Tests.AskOrPayTests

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
let private charge = ChangeGold(fenn, -1)

let private rope toward =
    CreateItem
        { Name = "Rope"
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination toward
          Quantity = 1 }

let private lore = AddLore "The fog is thick."
let private wage = PromiseReward(ilse, 3, None, "hauling her stock")

let private answer beat ops : Resolution =
    { Beat = beat
      Time = Moments 6
      Ops = ops
      Reply = None
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "summary" }

/// LM Studio: `word` to each of the two questions, and the Resolver's `answers` in turn, the last again and again. Any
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
                    if
                        body.Contains "What do the heroes do in these words?"
                        || body.Contains "A payment was noted down"
                    then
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
              Played = [] }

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
        "ask or pay (#490, #287)"
        [ test "any coin that moves is asked about, but only a payment or a seller's gain is a sale" {
              let care = TendWound(HealerId "brother-anselm", fenn, fenn, 1)

              for ops, sale in
                  [ [ lore; charge ], true
                    [ care ], true
                    [ ChangeGold(ilse, 2) ], true
                    [ ChangeGold(ilse, -1); ChangeGold(fenn, 1); rope "fenn" ], false ] do
                  Expect.isTrue (AskOrPay.movesCoin ops) $"{ops}"
                  Expect.equal (AskOrPay.sells market ops) sale $"{ops}"

              Expect.isFalse (AskOrPay.movesCoin [ lore; rope "fenn"; wage ]) "no coin"
          }
          test "what comes with a charge goes with it; without one, a gift stays" {
              let gone = [ charge; ChangeGold(ilse, 1); rope "fenn" ]
              Expect.equal (AskOrPay.unpaid market (lore :: gone @ [ rope "here" ])) [ lore; rope "here" ] "no sale"
              Expect.equal (AskOrPay.unpaid market [ ChangeGold(ilse, 2); rope "fenn" ]) [] "a seller's gain alone"

              for kept in [ [ rope "fenn" ]; [ ChangeGold(fenn, 50); rope "fenn" ] ] do
                  Expect.equal (AskOrPay.unpaid market kept) kept "a gift, a reward"
          }
          test "only a promise of coin is asked about" {
              Expect.equal (AskOrPay.promise wage) (Some(ilse, "hauling her stock")) "coin"
              Expect.isNone (AskOrPay.promise (PromiseReward(ilse, 0, Some(ItemId "rope"), "a favour"))) "a thing"
          }
          testTask "words that only ask: the Resolver answers again, and the sale is never told" {
              let! (page: Resolve.Resolved), (sent: string list) =
                  play
                      "NOT"
                      "How much for the rope?"
                      [ answer "Sold." [ charge; rope "fenn" ]; answer "She names it." [ lore ] ]

              Expect.equal page.Resolution.Beat "She names it." "the second answer"
              Expect.equal page.Resolution.Ops [ lore ] "its ops"
              Expect.hasLength sent 2 "two answers"
              Expect.stringContains sent[1] "THE PARTY ONLY ASKS" "with the note"

              Expect.equal
                  ([ "payasked"; "onlyasked"; "askagain"; "chargedropped" ] |> List.map (fun name -> counted name page))
                  [ 1; 1; 1; 0 ]
                  "counted"
          }
          testTask "a second answer that still charges loses the charge and the goods" {
              let! (page: Resolve.Resolved), (sent: string list) =
                  play "NOT" "How much for the rope?" [ answer "Sold." [ lore; charge; rope "fenn" ] ]

              Expect.equal page.Resolution.Ops [ lore ] "no sale"
              Expect.hasLength sent 2 "no third answer"
              Expect.equal (counted "chargedropped" page) 1 "counted"
          }
          testTask "a reward read as only asking is answered again, and never taken by code" {
              let reward = ChangeGold(fenn, 5)

              let! (page: Resolve.Resolved), (sent: string list) =
                  play "NOT" "We ask for our reward." [ answer "Here." [ reward ] ]

              Expect.hasLength sent 2 "two answers"
              Expect.equal page.Resolution.Ops [ reward ] "it stands"
              Expect.equal (counted "chargedropped" page) 0 "nothing dropped"
          }
          testTask "words that pay, or that nobody can read, play as written" {
              for word in [ "PAY"; "OTHER"; "BANANA" ] do
                  let! (page: Resolve.Resolved), (sent: string list) =
                      play word "I buy the rope." [ answer "Sold." [ charge; rope "fenn" ] ]

                  Expect.contains page.Resolution.Ops charge word
                  Expect.hasLength sent 1 "one answer"
                  Expect.equal (counted "onlyasked" page) 0 word
          }
          testTask "a repair that charges is read too, and pays nothing when the words only ask" {
              let refused = TransferItem(ItemId "no-such-thing", Destination "fenn")

              let! (page: Resolve.Resolved), (_: string list) =
                  play "NOT" "How much for the rope?" [ answer "A." [ refused ]; answer "B." [ lore; charge ] ]

              Expect.isFalse (page.Resolution.Ops |> List.contains charge) "no charge"
              Expect.equal (counted "chargedropped" page) 1 "dropped, not asked again"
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
