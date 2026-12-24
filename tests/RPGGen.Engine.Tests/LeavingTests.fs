/// Who is asked whether they go out of a fight with the others, and what the answers make of the round (#397).
module RPGGen.Engine.Tests.LeavingTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private world =
    match Setup.opening Samples.compass with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

/// Answers each odds question with `word`; HTTP 400 when it is empty.
type private Answers(word: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Tasks.Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", word)

            return
                new HttpResponseMessage(
                    (if word = "" then HttpStatusCode.BadRequest else HttpStatusCode.OK),
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

let private order actor kind : Orders.Order =
    { Actor = MemberId actor
      Intent = "acts"
      Kind = kind }

let private strike = Orders.OrderKind.Attack(TargetId "wolf", None)
let private run = Orders.OrderKind.Flee(ExitId "cave")
let private cave = LocationId "cave"

let private leaving orders : Orders.RoundOrders =
    { Orders = orders
      Leave = Some(ExitId "cave") }

let private asked input orders = Leaving.asked world input [ mira; bram ] orders

/// The round's kinds of act, by hero, when each question is answered `word`, and how often the model was asked.
let private played word input orders =
    let answers = new Answers(word)
    let engine = Shared.create (new HttpClient(answers)) Llm.defaults

    let stay, _ =
        (SideQuestions.askWhoStays engine world input [ mira; bram ] orders CancellationToken.None).Result

    Leaving.actions world input [ mira; bram ] stay orders
    |> List.map (fun action -> action.Actor, action.Kind),
    answers.Asked

let private stays name = Impossible $"{name} stays, so the party does not leave"

[<Tests>]
let tests =
    testList
        "who goes and who stays (#397)"
        [ test "only a hero with an act of their own, or named and forgotten, is asked, and only when the party leaves" {
              let orders = leaving [ order "mira" run; order "bram" strike ]
              Expect.equal (asked "Mira runs. Bram stays and fights the wolf." orders) [ bram ] "Bram"
              Expect.equal (asked "Mira runs for the cave." orders) [] "an order of the model's own making"

              Expect.equal
                  (asked
                      "Mira runs; Bram is not going anywhere."
                      { Orders = [ order "mira" run ]
                        Leave = None })
                  [ bram ]
                  "named, and no order"

              Expect.equal (asked "We run for the cave!" (leaving [])) [] "all run"

              Expect.equal
                  (asked
                      "Mira runs. Bram strikes."
                      { Orders = [ order "mira" run; order "bram" strike ]
                        Leave = None })
                  []
                  "nobody leaves, so nobody is asked"
          }

          test "'I strike and we run' goes: the blow, and then both leave" {
              let acts, questions = played "GO" "I strike the wolf and we run." (leaving [ order "bram" strike ])

              Expect.equal
                  acts
                  [ bram, Attack(CharacterId "wolf", None); mira, Flee cave; bram, Flee cave ]
                  "strike, then both go"

              Expect.equal questions.Length 2 "one question, in both orders"
              Expect.all questions _.Contains("The party is Mira and Bram.") "it says who 'we' are"
          }

          test "a hero who stays, or an answer in doubt, keeps everyone in the fight, and the page is told why" {
              for word in [ "STAY"; "HMM"; "" ] do
                  let orders = leaving [ order "mira" run; order "bram" strike ]
                  let acts, _ = played word "Mira runs. Bram stays and fights the wolf." orders

                  Expect.equal
                      acts
                      [ mira, stays "Bram"; bram, Attack(CharacterId "wolf", None) ]
                      $"nobody leaves on '{word}'"
          }

          test "a surrender is not a way out, whatever exit the orders name" {
              let gives = Orders.OrderKind.Yield "Enough"
              let yields = leaving [ order "mira" gives; order "bram" gives ]
              Expect.equal (asked "We surrender." yields) [] "nobody is asked"

              Expect.equal
                  (Leaving.actions world "We surrender." [ mira; bram ] [] yields
                   |> List.map (fun action -> action.Actor, action.Kind))
                  [ mira, Yield "Enough"; bram, Yield "Enough" ]
                  "both yield, and no more is told"
          }

          test "the reason costs nobody a turn: it is beside an act when nobody has an order to run" {
              let both = leaving [ order "mira" strike; order "bram" strike ]
              let input = "Mira and Bram strike and break off."

              Expect.equal
                  (Leaving.actions world input [ mira; bram ] [ bram ] both
                   |> List.map (fun action -> action.Actor, action.Kind))
                  [ mira, Attack(CharacterId "wolf", None)
                    bram, Attack(CharacterId "wolf", None)
                    bram, stays "Bram" ]
                  "beside Bram's blow"

              Expect.equal
                  (Leaving.actions world input [ mira; bram ] [ bram ] (leaving [])
                   |> List.map (fun action -> action.Actor, action.Kind))
                  [ bram, Dodge "no order given"; bram, stays "Bram" ]
                  "with no order at all, Bram keeps on guard and the page still says why"
          }

          test "the reason outlives the check that drops unasked orders" {
              let orders = leaving [ order "mira" run; order "bram" strike ]
              let input = "Bram holds the wolf off."
              let acts = Leaving.actions world input [ mira; bram ] [ bram ] orders

              Expect.equal
                  (Mechanics.dropUnasked world input acts |> List.map (fun action -> action.Actor, action.Kind))
                  [ bram, Attack(CharacterId "wolf", None); bram, stays "Bram" ]
                  "Mira's order was never asked for"
          }

          test "with no exit named, neither an order nobody asked for nor the runner's own blow keeps the party" {
              let unasked =
                  { Orders = [ order "mira" run; order "bram" strike ]
                    Leave = None }
                  : Orders.RoundOrders

              let acts, questions = played "STAY" "Mira runs for the cave." unasked
              Expect.contains acts (mira, Flee cave) "Mira runs"
              Expect.isEmpty questions "nobody is asked"

              let both =
                  { Orders = [ order "mira" strike; order "mira" run ]
                    Leave = None }
                  : Orders.RoundOrders

              let acts, _ = played "STAY" "Mira strikes and runs." both
              Expect.equal acts [ mira, Attack(CharacterId "wolf", None); mira, Flee cave ] "a blow, then away"
          }

          test "the exit the orders name is everyone's, whatever a hero's own order says" {
              let twoWays: Orders.RoundOrders =
                  { Orders = [ order "mira" run ]
                    Leave = Some(ExitId "harbour") }

              let harbour = Flee(LocationId "harbour")
              let acts, _ = played "GO" "We run for the harbour!" twoWays
              Expect.equal acts [ mira, harbour; bram, harbour ] "one way out"
          }

          test "words, or a try the rules forbid, are no reason to stay until the hero is asked" {
              for kind in [ Orders.OrderKind.Talk "calls out"; Orders.OrderKind.Impossible "no magic" ] do
                  let orders: Orders.RoundOrders =
                      { Orders = [ order "mira" run; order "bram" kind ]
                        Leave = None }

                  let input = "Mira runs. Bram shouts at the wolf."
                  Expect.equal (asked input orders) [ bram ] "Bram is asked"
                  let going, _ = played "GO" input orders
                  Expect.contains going (mira, Flee cave) "Mira runs"
                  let staying, _ = played "STAY" input orders
                  Expect.contains staying (mira, stays "Bram") "he stays when he says so"
                  Expect.isFalse (staying |> List.exists (fun (_, kind) -> kind.IsDodge)) "and keeps his one act"
          } ]
