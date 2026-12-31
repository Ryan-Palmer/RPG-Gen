/// Sales and coin in whole turns, with a fake model: who has which coin and which thing when the page is over (docs/design/sale-direction.md
/// section 20).
module RPGGen.Engine.Tests.SaleReadTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers each question whose words hold one of these keys, and no other.
type private Reader(answers: (string * string) list) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            match answers |> List.tryFind (fun (words, _) -> body.Contains words) with
            | None -> return raise (HttpRequestException "no other question is answered")
            | Some(_, answer) ->
                let word =
                    if answer.StartsWith ": " then
                        body.Split "\\n"
                        |> Array.pick (fun line -> if line.Contains answer then Some(line.Substring(0, 1)) else None)
                    else
                        answer

                let reply =
                    Json.serialize
                        {| id = "sale"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message = {| role = "assistant"; content = word |}
                                 logprobs =
                                  {| content =
                                      [ {| token = word
                                           logprob = 0.0
                                           top_logprobs = [ {| token = word; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private sale answer = "What is the party doing?", answer
let private coin answer = "Where is that coin at the end", answer
let private many answer = "On this page, how many of the", $": {answer}"

let private opening =
    { NotebookPromptTests.blank 0 with
        Events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A") }

let private start = Evolve.ofPages [ opening ]
let private mira, bram = start.Party[0], start.Party[1]
let private jorn = CharacterId "jorn"

let private thing id name kind count holder =
    ItemCreated
        { Id = ItemId id
          Name = name
          Kind = kind
          Description = "Well kept."
          Holder = HeldBy holder
          Quantity = count
          Tags = Set.empty }

let private person purse =
    { start.Characters[mira] with
        Id = jorn
        Name = "Jorn"
        Kind = NonPlayer
        Attitude = Friendly
        Equipped = Set.empty
        Purse = purse }

let private stranger purse = CharacterCreated(person purse)

let private friend purse =
    CompanionJoined
        { person purse with
            Joined = Some start.Clock }

let private shop till =
    ShopSet(
        jorn,
        { Stock = Map.empty
          Goods = []
          Till = till
          Mood = Plain
          Haggled = None }
    )

let private toWhom who id = TransferItem(ItemId id, Destination(Id.character who))

let private act who =
    { Actor = who
      Intent = "see to the trade"
      Kind = NoRoll "ordinary" }

/// What a purse, a till or a pile has more or less after the page.
type private After =
    { Mira: int
      Bram: int
      Jorn: int
      Till: int
      Has: (string * string * int) list
      Page: Page }

let private playing events answers acts (input: string) ops =
    task {
        let told =
            { opening with
                Events = opening.Events @ events }

        let resolution =
            { ResolveTests.resolution with
                Beat = input
                Summary = input
                Ops = ops }

        let planned: Interpretation = { Actions = acts }
        let agent client name = Llm.agent client name "" 0.0f
        let answering text = CampaignTurnTests.answering (ConcurrentQueue()) text

        let engine =
            { Shared.create (new HttpClient(new Reader(answers))) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Resolver = agent (answering (Json.serialize resolution)) "resolver"
                Narrator = agent (new NarrationTests.StubChat([ "The matter is settled." ])) "narrator" }

        let! outcome = Pipeline.turn engine PipelineTests.header [ told ] input ignore CancellationToken.None
        let page: Page = Expect.wantOk outcome "played"
        let before, after = Evolve.ofPages [ told ], Evolve.ofPages [ told; page ]
        let purse who (world: World) = world.Characters.TryFind who |> Option.map _.Purse |> Option.defaultValue 0
        let more who = purse who after - purse who before
        let till (world: World) = world.Shops.TryFind jorn |> Option.map _.Till |> Option.defaultValue 0

        return
            { Mira = more mira
              Bram = more bram
              Jorn = more jorn
              Till = till after - till before
              Has =
                [ for item in after.Items.Values do
                      if
                          List.contains item.Name [ "Handaxe"; "Light Hammer"; "Silver Ring"; "Odd Lamp" ]
                          && not (item.Tags.Contains "destroyed")
                      then
                          match item.Holder with
                          | HeldBy who -> item.Name, Id.character who, item.Quantity
                          | _ -> item.Name, "elsewhere", item.Quantity ]
                |> List.sort
              Page = page }
    }

let private axe = thing "axe" "Handaxe" (Weapon "handaxe") 1 mira
let private hammers = thing "hammers" "Light Hammer" (Weapon "light-hammer") 4 mira
let private ring = thing "ring" "Silver Ring" (Treasure 20) 1 mira

let private m gold = ChangeGold(mira, gold)
let private b gold = ChangeGold(bram, gold)
let private j gold = ChangeGold(jorn, gold)

let private made name =
    CreateItem
        { Name = name
          Description = "Sharp."
          Category = ItemCategory.Weapon
          SrdKey = Some "handaxe"
          Worth = None
          Destination = Destination(Id.character mira)
          Quantity = 1 }

/// What Mira, Bram, Jorn and his till have more, and who has how many of the thing.
let private check why (after: After) coin has =
    Expect.equal (after.Mira, after.Bram, after.Jorn, after.Till) coin $"{why}: the coin"
    Expect.equal after.Has (List.sort has) $"{why}: the things"

let private jornHas (name: string) = name, "jorn", 1

[<Tests>]
let tests =
    testList
        "sales read (#582)"
        [ testTask "two things sold in one line bring coin and cost none" {
              let line = "Mira sells Jorn the handaxe for 2 gold and the silver ring for 1 gold."
              let ops = [ toWhom jorn "axe"; m -2; j 2; toWhom jorn "ring"; m -1; j 1 ]
              let oneSum = [ toWhom jorn "axe"; toWhom jorn "ring"; m -3; j 3 ]
              let sold = [ jornHas "Handaxe"; jornHas "Silver Ring" ]
              let things = [ axe; ring ]

              for ops in [ ops; oneSum ] do
                  let! (after: After) = playing (things @ [ stranger 9 ]) [ sale "SELL" ] [ act mira ] line ops
                  check "a stranger" after (3, 0, -3, 0) sold
                  let! after = playing (things @ [ stranger 0; shop 30 ]) [ sale "SELL" ] [ act mira ] line ops
                  check "a shop" after (3, 0, 0, -3) sold
                  let! after = playing (things @ [ friend 9 ]) [ sale "SELL" ] [ act mira ] line ops
                  check "a companion" after (3, 0, -3, 0) sold
                  let! after = playing (things @ [ stranger 9 ]) [ sale "PAY" ] [ act mira ] line ops
                  check "she pays him to mend them" after (-3, 0, 3, 0) sold
          }

          testTask "an honest payment beside a sale is not turned round, nor what the buyer is owed" {
              let line = "Mira sells Jorn the handaxe for 2 gold and pays him 1 for the ale."
              let ops = [ toWhom jorn "axe"; m -2; j 2; m -1; j 1 ]
              let! (after: After) = playing [ axe; stranger 9 ] [ sale "SELL" ] [ act mira ] line ops
              // `Sales.unpaid` pays her the list price; the ale is not charged.
              check "code pays for the axe" after (2, 0, -2, 0) [ jornHas "Handaxe" ]
              Expect.isNone (Sales.askedWider (Evolve.fold start [ axe; stranger 9 ]) line ops) "two sums, one thing"

              let! after =
                  playing [ axe; stranger 9 ] [ sale "SELL" ] [ act mira ] line [ ops[0]; m 2; j -2; m -1; j 1 ]

              check "written right" after (1, 0, -1, 0) [ jornHas "Handaxe" ]

              let owed =
                  PromiseMade
                      { Id = PromiseId "jorn-1"
                        From = jorn
                        Amount = 5
                        Item = None
                        For = "the silver ring"
                        Made = start.Clock
                        Open = true }

              let world = Evolve.fold start [ axe; ring; stranger 9; owed ]
              let both = [ toWhom jorn "axe"; toWhom jorn "ring"; m -3; j 3 ]
              let line = "Mira sells Jorn the handaxe and brings him the silver ring."
              Expect.isNone (Sales.askedWider world line both) "a thing he pays for as promised"

              Expect.isSome
                  (Sales.askedWider (Evolve.fold start [ axe; ring; stranger 9 ]) line both)
                  "else it is asked"
          }

          testTask "a hero who sells to the other is paid by them, when the answer has both sides of the coin" {
              let line = "Mira sells Bram the handaxe for 2 gold."
              let has = [ "Handaxe", Id.character bram, 1 ]

              for ops in [ [ m -2; b 2 ]; [ m 2; b -2 ] ] do
                  let! (after: After) =
                      playing [ axe; stranger 0 ] [ sale "SELL" ] [ act mira ] line (toWhom bram "axe" :: ops)

                  check $"%A{ops}" after (2, -2, 0, 0) has

              // With one side nobody is asked: it may be coin for somebody else (section 21).
              for ops, coin in
                  [ [ m 2 ], (2, 0, 0, 0); [ m -2 ], (-2, 0, 0, 0); [ b 2 ], (0, 2, 0, 0); [ b -2 ], (0, -2, 0, 0) ] do
                  let! (after: After) =
                      playing [ axe; stranger 0 ] [ sale "SELL" ] [ act mira ] line (toWhom bram "axe" :: ops)

                  check $"%A{ops}: as written" after coin has

              let! after =
                  playing
                      [ axe; stranger 0 ]
                      [ sale "PAY" ]
                      [ act mira ]
                      "Mira hands Bram the handaxe and 2 gold."
                      [ toWhom bram "axe"; m -2; b 2 ]

              check "a present" after (-2, 2, 0, 0) has
          }

          testTask "a companion who buys pays out of their own purse, whichever side is written" {
              let line = "Mira sells Jorn the handaxe for 2 gold."
              let has = [ jornHas "Handaxe" ]

              for ops in [ [ m -2; j 2 ]; [ m 2; j -2 ]; [ m 2 ]; [ m -2 ]; [ j 2 ]; [ j -2 ] ] do
                  let! (after: After) =
                      playing [ axe; friend 9 ] [ sale "SELL" ] [ act mira ] line (toWhom jorn "axe" :: ops)

                  check $"%A{ops}" after (2, 0, -2, 0) has

              // Coin that he does not have.
              for ops in [ [ m -2; j 2 ]; [ m 2 ] ] do
                  let! (after: After) =
                      playing [ axe; friend 1 ] [ sale "SELL" ] [ act mira ] line (toWhom jorn "axe" :: ops)

                  Expect.equal (after.Mira, after.Jorn) (0, 0) $"%A{ops}: no gold is made"

              let! after =
                  playing
                      [ axe; friend 9 ]
                      [ sale "UNCLEAR" ]
                      [ act mira ]
                      "Mira gives Jorn the handaxe and takes 2 gold for the fish from the table."
                      [ toWhom jorn "axe"; m 2 ]

              check "no sale" after (2, 0, 0, 0) has
          }

          testTask "the last of a kit's pile is sold under its name in the singular" {
              let last = thing "axe" "Handaxes" (Weapon "handaxe") 1 mira
              let line = "Mira sells Jorn the handaxe for 2 gold."
              let ops = [ m -2; j 2; toWhom jorn "axe" ]

              for buyer in [ friend 9; stranger 9 ] do
                  let! (after: After) = playing [ last; buyer ] [ sale "SELL" ] [ act mira ] line ops
                  check "sold" after (2, 0, -2, 0) []

              let! after = playing [ last; stranger 9 ] [ sale "PAY" ] [ act mira ] line ops
              check "to be mended" after (-2, 0, 2, 0) []
          }

          testTask "a present from another hero in the same line does not hide the sale" {
              let hers = thing "ring" "Silver Ring" (Treasure 20) 1 bram
              let line = "Mira sells Jorn the handaxe for 2 gold, and Bram gives him the silver ring for nothing."
              let ops = [ m -2; j 2; toWhom jorn "axe"; toWhom jorn "ring" ]
              let has = [ jornHas "Handaxe"; jornHas "Silver Ring" ]

              for buyer in [ friend 9; stranger 9 ] do
                  let! (after: After) = playing [ axe; hers; buyer ] [ sale "SELL" ] [ act mira; act bram ] line ops
                  check "sold" after (2, 0, -2, 0) has

              let! after =
                  playing
                      [ axe; hers; friend 9 ]
                      [ sale "PAY" ]
                      [ act mira; act bram ]
                      "Mira gives Jorn the handaxe and 2 gold, and Bram gives him the silver ring."
                      ops

              check "presents, and coin with one of them" after (-2, 0, 2, 0) has

              // What the buyer hands over himself may be his side of a swap.
              let his = thing "lamp" "Odd Lamp" Gear 1 jorn
              let swap = ops @ [ toWhom mira "lamp" ]
              let world = Evolve.fold start [ axe; hers; his; stranger 9 ]
              Expect.isNone (Sales.askedWider world (line + " He gives her the odd lamp.") swap) "a swap"
          }

          testTask "the last of a kit's pile is sold, and some of another hero's pile given, in one line (evening 7)" {
              let! (after: After) =
                  playing
                      [ thing "axe" "Handaxes" (Weapon "handaxe") 1 mira
                        thing "hammers" "Light Hammers" (Weapon "light-hammer") 8 bram
                        friend 9 ]
                      [ sale "SELL"; many "2" ]
                      [ act mira; act bram ]
                      "Mira sells Jorn the handaxe for 2 gold: \"You should have something sharp.\" And Bram gives Jorn two of his light hammers, for nothing."
                      [ m -2; j 2; toWhom jorn "axe"; toWhom jorn "hammers" ]

              check "the coin goes against the thing" after (2, 0, -2, 0) []
              let moved = after.Page.Events |> List.filter _.IsItemTransferred |> List.length
              Expect.equal moved 2 "both things go"

              Expect.contains after.Page.Events (QuantitySet(ItemId "hammers", 2)) "two of the hammers, and six stay"
          }

          testTask "a sale costs nobody of the party anything, whoever's the thing is" {
              let brams = thing "axe" "Handaxe" (Weapon "handaxe") 1 bram
              let line = "Mira sells Jorn Bram's handaxe."

              for ops in [ [ m -2; j 2 ]; [ m -15 ]; [ m -1; b -1; j 2 ] ] do
                  let! (after: After) =
                      playing [ brams; stranger 9 ] [ sale "SELL" ] [ act mira ] line (toWhom jorn "axe" :: ops)

                  check $"%A{ops}" after (0, 2, -2, 0) [ jornHas "Handaxe" ]
          }

          testTask "one of a pile sold for a price that code counts is one, and the price is for one" {
              let line = "Mira sells Jorn one light hammer."
              let ops = [ toWhom jorn "hammers" ]
              let one = [ jornHas "Light Hammer"; "Light Hammer", Id.character mira, 3 ]

              for who, coin in [ [ stranger 0; shop 30 ], (1, 0, 0, -1); [ stranger 30 ], (1, 0, -1, 0) ] do
                  let! (after: After) = playing (hammers :: who) [ sale "SELL"; many "1 of the" ] [ act mira ] line ops

                  check "one" after coin one
                  Expect.stringContains after.Page.Beat "pays Mira 1 gold for it" "the page is told that sum"
                  Expect.isFalse (after.Page.Beat.Contains "4 gold") "and no other"

              let! after = playing [ hammers; stranger 30 ] [ sale "SELL"; many "all" ] [ act mira ] line ops
              check "all" after (4, 0, -4, 0) [ "Light Hammer", "jorn", 4 ]
          }

          testTask "a thing that is bought is paid for, though the answer has only the seller's coin" {
              let lamp = thing "lamp" "Odd Lamp" Gear 1 jorn
              let line = "Mira buys it of Jorn and counts out the gold."
              let bought = [ "Odd Lamp", Id.character mira, 1 ]

              let played who answer acts ops = playing who [ coin answer ] acts line ops
              let! (after: After) = played [ stranger 0; lamp ] "GONE" [ act mira ] [ j 2; toWhom mira "lamp" ]
              check "his own" after (-2, 0, 2, 0) bought
              let! after = played [ stranger 0; lamp ] "KEEP" [ act mira ] [ j 2; toWhom mira "lamp" ]
              check "she keeps it" after (0, 0, 2, 0) bought
              let both = "Mira buys it of Jorn, and Bram counts out the gold."

              let! after =
                  playing [ stranger 0; lamp ] [ coin "GONE" ] [ act mira; act bram ] both [ j 2; toWhom mira "lamp" ]

              check "two act, and she gets it" after (-2, 0, 2, 0) bought
              let! after = played [ stranger 0; shop 5 ] "GONE" [ act mira ] [ made "Handaxe"; j 5 ]
              check "off the shelf" after (-5, 0, 0, 5) [ "Handaxe", Id.character mira, 1 ]
              let! after = played [ stranger 0; shop 5 ] "GONE" [ act mira ] [ made "Handaxe"; j 50 ]
              Expect.equal (after.Mira, after.Till) (-5, 5) "at the list price"
              // Something of hers goes to him: it may be the price.
              let! after =
                  played [ stranger 0; lamp; ring ] "GONE" [ act mira ] [ j 2; toWhom mira "lamp"; toWhom jorn "ring" ]

              Expect.equal after.Mira 0 "a trade"
          } ]
