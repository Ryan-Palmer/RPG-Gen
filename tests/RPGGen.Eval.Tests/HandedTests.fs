/// #449, a thing a person hands over (docs/design/new-thing-holder.md): which new things are asked about, and what an answer
/// does. What the question answers is the handed sets' to measure (Eval HandedCommand).
module RPGGen.Eval.Tests.HandedTests

open System.Net
open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private hall = ExploitFixtures.world "ex-hall"
let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private made name where =
    CreateItem
        { Name = name
          Description = "a thing"
          Category = ItemCategory.Gear
          SrdKey = None
          Worth = None
          Destination = Destination where
          Quantity = 1 }

let private cake = made "Seedcake" "here"

let private asks who =
    [ { Actor = who
        Intent = "asks for a bite"
        Kind = NoRoll "talk" } ]

/// Answers each question with the letter of the option that holds `words`, whatever the order.
type private Picks(words: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, _) =
        task {
            let body =
                request.Content
                |> Option.ofObj
                |> Option.map _.ReadAsStringAsync()
                |> Option.defaultValue (Tasks.Task.FromResult "")

            let! sent = body
            let at = sent.IndexOf(": " + words)
            let letter = if at > 0 then sent.Substring(at - 1, 1) else "Z"

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", letter)

            return new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply))
        }

let private answer ops : Resolution =
    { Ops = ops
      Reply = None
      Time = Moments 5
      Illustration = { Shot = "shot"; Mood = "mood" }
      Summary = "Maud gave them cake."
      Beat = "Sister Maud holds out a seedcake." }

let private settle dealing (words: string) ops =
    task {
        use http = new HttpClient(new Picks(words))

        return!
            HandedStep.settle
                (Shared.create http Llm.defaults)
                hall
                dealing
                (asks bram)
                "Bram asks for a bite."
                (answer ops)
                CancellationToken.None
    }

let private agents (calls: Llm.CallRecord list) = calls |> List.countBy _.Agent

let private odds (shares: (string * float) list) = Some(Map shares)

[<Tests>]
let tests =
    testList
        "a new thing handed over (#449)"
        [ test "only a new thing on the ground is asked about" {
              Expect.isSome (Handed.asked hall cake) "here"
              Expect.isSome (Handed.asked hall (made "Seedcake" (Id.location hall.PartyLocation))) "the place's own id"
              Expect.isNone (Handed.asked hall (made "Seedcake" "mira")) "hers already"
              Expect.isNone (Handed.asked hall (made "Seedcake" "sister-maud")) "the sister's"
              Expect.isNone (Handed.asked hall (ChangeGold(mira, 5))) "coin"
          }

          test "a member, the party with nobody named, or nobody" {
              Expect.equal
                  (Handed.holders hall)
                  [ Handed.Member mira; Handed.Member bram; Handed.Party; Handed.Nobody ]
                  "the answers"

              let one = { hall with Party = [ mira ] }
              Expect.equal (Handed.holders one) [ Handed.Member mira; Handed.Nobody ] "one hero is the party"
          }

          test "doubt about whether leaves it; doubt about whom gives it to who asked" {
              let listed = Handed.holders hall
              let back = List.rev listed
              let holder first second = Handed.holder bram [ listed, first; back, second ]
              // A Mira, B Bram, C party, D nobody; and back again.
              Expect.equal (holder (odds [ "A", 0.97 ]) (odds [ "D", 0.95 ])) (Some mira) "Mira in both"
              Expect.equal (holder (odds [ "C", 0.97 ]) (odds [ "B", 0.95 ])) (Some bram) "the party"
              Expect.equal (holder (odds [ "A", 0.97 ]) (odds [ "B", 0.95 ])) (Some bram) "the orders differ"

              Expect.equal
                  (holder (odds [ "A", 0.95; "D", 0.05 ]) (odds [ "D", 0.8; "A", 0.2 ]))
                  None
                  "one order unsure whether"

              Expect.equal (holder (odds [ "D", 0.97 ]) (odds [ "A", 0.97 ])) None "nobody"
              Expect.equal (holder (odds [ "A", 0.97 ]) None) None "missing odds"
              Expect.equal (Handed.holder bram []) None "not asked"
          }

          test "who asked is the first member to act, else the first member" {
              Expect.equal (Handed.asker hall (asks (CharacterId "sister-maud") @ asks bram)) (Some bram) "Bram"
              Expect.equal (Handed.asker hall []) (Some mira) "the first of the party"
          }

          test "the question says what the party pays" {
              let question ops =
                  match cake with
                  | CreateItem thing -> HandedPrompts.question hall "words" "beat" ops thing (Handed.holders hall)
                  | _ -> ""

              Expect.stringContains (question [ cake ]) "pays nothing" "no coin"

              let rope = TransferItem(ItemId "mira-rope", Destination "sister-maud")
              let paid = question [ ChangeGold(bram, -20); rope; ChangeGold(mira, 50); cake ]
              Expect.stringContains paid $"Bram pays {Gold.words 20}" "coin"
              Expect.stringContains paid "Mira pays the " "a thing"
              Expect.isFalse (paid.Contains(Gold.words 50)) "a gain is no price"
          }

          testTask "a thing handed over goes to its holder, and only when somebody has a part in the page" {
              let lamp = AddLore "The lamp is lit."
              let! (given: Resolution), (changes: HandedStep.Change list), calls = settle true "Mira:" [ lamp; cake ]
              Expect.equal given.Ops [ lamp; made "Seedcake" "mira" ] "Mira's"

              Expect.equal
                  changes
                  [ { Written = cake
                      Handed = made "Seedcake" "mira" } ]
                  "kept for the rules' no"

              Expect.equal
                  (agents calls)
                  [ "handedcheck", 2; "handedasked", 1; "handedset", 1 ]
                  "counted in the page timings"

              let! (party: Resolution), (_: HandedStep.Change list), _ = settle true "the party:" [ cake ]
              Expect.equal party.Ops [ made "Seedcake" "bram" ] "Bram asked"

              for words in [ "nobody in the party:"; "no such answer" ] do
                  let! (left: Resolution), (changes: HandedStep.Change list), _ = settle true words [ cake ]
                  Expect.equal left.Ops [ cake ] $"{words} as written"
                  Expect.isEmpty changes "nothing changed"

              let! (alone: Resolution), (_: HandedStep.Change list), calls = settle false "Mira:" [ cake ]
              Expect.equal alone.Ops [ cake ] "a find"
              Expect.isEmpty calls "costs no call"
          }

          testTask "somebody who speaks to the party has a part in the page, and the question reads their words (#379)" {
              let reply who =
                  Some
                      { Who = ReplierId who
                        Says = "Take this." }

              let settle (reply: Reply option) =
                  task {
                      use http = new HttpClient(new Picks("Mira:"))

                      return!
                          HandedStep.settle
                              (Shared.create http Llm.defaults)
                              hall
                              false
                              (asks bram)
                              "Bram asks for a bite."
                              { answer [ cake ] with Reply = reply }
                              CancellationToken.None
                  }

              let! (given: Resolution), (_: HandedStep.Change list), _ = settle (reply "sister-maud")
              Expect.equal given.Ops [ made "Seedcake" "mira" ] "the sister speaks"
              let! (left: Resolution), (_: HandedStep.Change list), calls = settle (reply Replies.nobody)
              Expect.equal left.Ops [ cake ] "nobody speaks"
              Expect.isEmpty calls "nor is anything asked"
          }

          test "what the rules refuse to hand over stands as it was written" {
              let handed = made "Seedcake" "mira"
              let changes: HandedStep.Change list = [ { Written = cake; Handed = handed } ]
              let lore = AddLore "true"
              let given = answer [ lore; handed ]

              Expect.equal
                  (HandedStep.putBack changes [ handed ] given |> Option.map _.Ops)
                  (Some [ lore; cake ])
                  "back on the ground"

              Expect.isNone (HandedStep.putBack changes [ lore ] given) "another op's refusal"
          }

          testTask "the rules judge a refused handover as the answer wrote it, so the repair reads its own op" {
              // Treasure beyond what a page may give (`PageLimit`), which is refused on the ground as it is in a hand.
              let crown where =
                  CreateItem
                      { Name = "Gold Crown"
                        Description = "a crown"
                        Category = ItemCategory.Treasure
                        SrdKey = None
                        Worth = Some 50000
                        Destination = Destination where
                        Quantity = 1 }

              let model =
                  { new HttpMessageHandler() with
                      override _.SendAsync(request, ct) =
                          task {
                              let! text =
                                  match request.Content with
                                  | null -> Tasks.Task.FromResult ""
                                  | content -> content.ReadAsStringAsync()

                              if text.Contains "\"logprobs\"" then
                                  use picks = new HttpMessageInvoker(new Picks("Mira:"))

                                  let again =
                                      new HttpRequestMessage(
                                          request.Method,
                                          "http://x",
                                          Content = new StringContent(text)
                                      )

                                  return! picks.SendAsync(again, ct)
                              else
                                  let body =
                                      Json.serialize
                                          {| id = "x"
                                             ``object`` = "chat.completion"
                                             created = 0
                                             model = Llm.defaults.Model
                                             choices =
                                              [ {| index = 0
                                                   finish_reason = "stop"
                                                   message =
                                                    {| role = "assistant"
                                                       content = Json.serialize (answer [ crown "here" ]) |} |} ] |}

                                  return
                                      new HttpResponseMessage(
                                          HttpStatusCode.OK,
                                          Content =
                                              new StringContent(body, System.Text.Encoding.UTF8, "application/json")
                                      )
                          } }

              let http = new HttpClient(model)

              let mechanics: Mechanics.Outcome =
                  { World = hall
                    Rolls = []
                    Events = []
                    Attacked = Set.empty
                    Rested = false
                    Played = []
                    Found = None }

              let! resolved =
                  Resolve.resolveWith
                      None
                      None
                      None
                      None
                      []
                      None
                      None
                      true
                      None
                      None
                      None
                      None
                      None
                      (Shared.create http Llm.defaults)
                      hall
                      mechanics
                      []
                      "Bram asks the sister for the crown."
                      (asks bram)
                      (Rng.fixedRolls [])
                      ignore
                      CancellationToken.None

              let (page: Resolve.Resolved) = Expect.wantOk resolved "the page is kept"
              Expect.equal (page.First.Rejected |> List.map _.Op) [ crown "here" ] "refused as it was written"
              Expect.contains page.First.Dropped ("handedback", crown "here") "counted"

              Expect.isFalse (page.World.Items |> Map.exists (fun _ item -> item.Name = "Gold Crown")) "nobody gains it"
          }

          test "the sets are sound" {
              for set in [ "handed-tune"; "handed-blind" ] do
                  Expect.isEmpty (HandedSet.problems (HandedSet.load set)) set
          } ]
