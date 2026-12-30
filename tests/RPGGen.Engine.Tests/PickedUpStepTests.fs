/// The picked-up question (#450, #455) in a whole turn, with a fake model: the hero lifts a thing, the Resolver writes no op.
module RPGGen.Engine.Tests.PickedUpStepTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers a picked-up question with the letter of the option that holds `chosen`, and no other question at all.
type private Reader(chosen: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            if not (body.Contains "When this is over, where is the") then
                return raise (HttpRequestException "no other question is answered")
            else
                asked.Enqueue body

                let letter =
                    body.Split "\\n"
                    |> Array.pick (fun line -> if line.Contains $": {chosen}" then Some(line.Substring(0, 1)) else None)

                let reply =
                    Json.serialize
                        {| id = "picked"
                           ``object`` = "chat.completion"
                           created = 0
                           model = Llm.defaults.Model
                           choices =
                            [ {| index = 0
                                 finish_reason = "stop"
                                 message =
                                  {| role = "assistant"
                                     content = letter |}
                                 logprobs =
                                  {| content =
                                      [ {| token = letter
                                           logprob = 0.0
                                           top_logprobs = [ {| token = letter; logprob = 0.0 |} ] |} ] |} |} ] |}

                return
                    new HttpResponseMessage(
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
        }

let private opening, thing, hero =
    let events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
    let world = Evolve.fold Evolve.empty events

    let ledger =
        { Id = ItemId "salt-ledger"
          Name = "Salt Ledger"
          Kind = Gear
          Description = "A damp ledger."
          Holder = InLocation world.PartyLocation
          Quantity = 1
          Tags = Set.empty }

    { NotebookPromptTests.blank 0 with
        Events = events @ [ ItemCreated ledger ] },
    ledger.Id,
    world.Party.Head

let private playing chosen =
    task {
        let reader = new Reader(chosen)
        let name = World.characterName (Evolve.ofPages [ opening ]) hero

        let planned: Interpretation =
            { Actions =
                [ { Actor = hero
                    Intent = "examine the ledger"
                    Kind = NoRoll "reading" } ] }

        let resolution =
            { ResolveTests.resolution with
                Beat = $"{name} lifts the ledger and turns its wet pages." }

        let agent client name = Llm.agent client name "" 0.0f
        let answering text = CampaignTurnTests.answering (ConcurrentQueue()) text

        let engine =
            { Shared.create (new HttpClient(reader)) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Resolver = agent (answering (Json.serialize resolution)) "resolver"
                Narrator = agent (new NarrationTests.StubChat([ "The pages are wet." ])) "narrator" }

        let! outcome =
            Pipeline.turn
                engine
                PipelineTests.header
                [ opening ]
                $"{name} picks up the ledger to read it."
                ignore
                CancellationToken.None

        let page: Page = Expect.wantOk outcome "played"
        return (Evolve.ofPages [ opening; page ]).Items[thing].Holder, page, reader.Asked.Length
    }

[<Tests>]
let tests =
    testList
        "the picked-up question in a turn (#450, #455)"
        [ testTask "a hero who lifts a thing has it, without a repair" {
              let name = World.characterName (Evolve.ofPages [ opening ]) hero
              let! (holder: Holder), (page: Page), asked = playing $"with {name}"
              Expect.equal holder (HeldBy hero) "in hand"
              Expect.isFalse page.Repaired "no repair"
              Expect.isEmpty page.Rejected "nothing refused"
              Expect.equal asked 2 "both orders"
          }

          testTask "one that still lies there stays, and one order settles it" {
              let! (holder: Holder), (page: Page), asked = playing "no hero has it"
              Expect.isTrue holder.IsInLocation "it lies there"
              Expect.isEmpty page.Requested "the answer stands"
              Expect.equal asked 1 "one order"
          } ]
