/// The part question (#560, docs/design/place-in-place.md) on a settled answer, with a fake server: when it is asked, and what
/// its answer does.
module RPGGen.Engine.Tests.PartOfTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The first word of every part question; it keeps the questions asked.
type private Server(word: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body
            let content = word

            let reply =
                Json.serialize
                    {| id = "blow"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |}
                             logprobs =
                              {| content =
                                  [ {| token = content
                                       logprob = 0.0
                                       top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

let private make name enters =
    CreateLocation
        { Name = name
          Description = "Barrels stacked in the fog."
          Visual = "barrels"
          ConnectTo = Some(Place "here")
          WayThere = "around the side"
          WayBack = "back"
          PartyEntersNow = enters }

let private lore = AddLore "The tide is late."

let private settle word ops =
    task {
        let server = new Server(word)
        let engine = Shared.create (new HttpClient(server)) Llm.defaults

        let answer =
            { Beat = "They look about."
              Reply = None
              Time = Moments 30
              Ops = ops
              Illustration = { Shot = "shot"; Mood = "mood" }
              Summary = "summary" }

        let! settled, _, _, calls =
            Settle.settle engine world [] None false None [] [] "They look about." answer CancellationToken.None

        let count agent = calls |> List.filter (fun (call: Llm.CallRecord) -> call.Agent = agent) |> List.length

        let questions = server.Asked |> List.filter _.Contains("What is Barrel Stack?") |> List.length

        return settled.Ops, questions, count "partasked", count "partdropped"
    }

[<Tests>]
let tests =
    let stack = make "Barrel Stack" false

    testList
        "the part question (#560)"
        [ testTask "a part of the place, or a thing, is not made, and the rest of the answer stands" {
              for word in [ PartOf.same; PartOf.thing ] do
                  let! ops, questions, asked, dropped = settle word [ stack; lore ]
                  Expect.equal ops [ lore ] word
                  Expect.equal (questions, asked, dropped) (2, 1, 1) $"{word}: both orders, counted once"
          }

          testTask "a place of its own is made, and one order settles it" {
              let! ops, questions, asked, dropped = settle PartOf.other [ stack; lore ]
              Expect.equal ops [ stack; lore ] "as it was"
              Expect.equal (questions, asked, dropped) (1, 1, 0) "one order"
          }

          testTask "a place that the party goes into is not asked about" {
              let entered = make "Barrel Stack" true
              let! ops, questions, asked, _ = settle PartOf.same [ entered ]
              Expect.equal ops [ entered ] "as it was"
              Expect.equal (questions, asked) (0, 0) "not asked"
          } ]
