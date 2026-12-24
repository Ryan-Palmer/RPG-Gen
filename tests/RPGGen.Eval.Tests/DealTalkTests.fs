/// A finished deal is not charged again (#328, question B): which ops the deal question is asked about, and what its answer
/// does. How well it answers is the talk set's to measure (Eval DealsCommand).
module RPGGen.Eval.Tests.DealTalkTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private hall = ExploitFixtures.world "ex-hall"
let private mira = CharacterId "mira"
let private maud = CharacterId "sister-maud"
let private deals = [ maud, "You paid 1 gold, and Mira came away with 10 torches." ]
let private paid = ChangeGold(mira, -100)
let private rope = ItemId "mira-rope"

let private torches toward =
    CreateItem
        { Name = "Torches"
          Description = ""
          Category = ItemCategory.Gear
          SrdKey = None
          ValueCp = None
          Destination = Destination toward
          Quantity = 10 }

let private judge (word: string) deals ops =
    task {
        use http = new HttpClient(new SaleTests.Says(word))
        let engine = Shared.create http Llm.defaults
        return! Settle.judgeDeal engine hall deals "I pay her and take the torches." ops CancellationToken.None
    }

[<Tests>]
let tests =
    testList
        "a finished deal (#328)"
        [ test "coin and goods between the party and the trader are asked about, nothing else" {
              let asked = DealTalk.asked hall deals

              let moving =
                  [ paid
                    ChangeGold(maud, 100)
                    torches "mira"
                    torches "sister-maud"
                    TransferItem(rope, Destination "sister-maud") ]

              let others =
                  [ Heal(CharacterId "bram", "a poultice", Light)
                    torches "here"
                    TransferItem(rope, Destination "bram")
                    TransferItem(rope, Destination "here")
                    ChangeGold(CharacterId "reeve-aldous", -100) ]

              Expect.equal (asked (moving @ others)) moving "what moves"
              Expect.isEmpty (DealTalk.asked hall [] moving) "no deal, no question"
          }

          testTask "ENDED drops what moves and keeps the rest; any other answer leaves the ops" {
              let heal = Heal(CharacterId "bram", "a poultice", Light)
              let ops = [ paid; heal; torches "mira" ]
              let! kept, odds, calls = judge "ENDED" deals ops
              Expect.equal kept [ heal ] "the deal is not made twice"
              Expect.hasLength (Option.defaultValue [] odds) 2 "both orders"

              Expect.equal
                  (calls |> List.countBy (fun (call: Llm.CallRecord) -> call.Agent))
                  [ "dealcheck", 2; "dealasked", 1; "dealdropped", 2 ]
                  "counted in the page timings"

              for word in [ "NEW"; "OTHER"; "BANANA" ] do
                  let! left, _, _ = judge word deals ops
                  Expect.equal left ops $"{word}: as written"

              let! left, _, calls = judge "ENDED" [] ops
              Expect.equal left ops "no deal"
              Expect.isEmpty calls "costs no call"
          }

          test "both mistakes are counted: a deal charged again and a new trade dropped" {
              let outcome want dropped : TalkSet.Outcome =
                  { Id = $"{want}{dropped}"
                    Want = want
                    Repeat = 1
                    Dropped = dropped
                    Odds = [] }

              let outcomes =
                  [ for want in DealTalk.answers do
                        for dropped in [ true; false ] -> outcome want dropped ]

              Expect.equal
                  (TalkSet.mistakes outcomes |> List.map (fun (want, _, wrong) -> want, wrong))
                  [ "NEW", [ "NEWTrue" ]; "ENDED", [ "ENDEDFalse" ]; "OTHER", [ "OTHERTrue" ] ]
                  "each side"
          } ]
