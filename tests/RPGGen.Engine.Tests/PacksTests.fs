/// Whole turns that use something up of a pack, and the "has no" question about it (docs/design/pack-counts.md).
module RPGGen.Engine.Tests.PacksTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers no question, and keeps each.
type private Silent() =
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
            return raise (HttpRequestException "no question is answered")
        }

let private bram = CharacterId "bram"
let private pack = ItemId "bram-pack"

let private opening =
    let events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

    let made: Item =
        { Id = pack
          Name = "Dungeoneer's Pack"
          Kind = Gear
          Description = ""
          Holder = HeldBy bram
          Quantity = 1
          Tags = Set.empty }

    { NotebookPromptTests.blank 0 with
        Narration = "The stair goes down into the dark."
        Events = events @ [ ItemCreated made ] }

let private agent client name = Llm.agent client name "" 0.0f
let private answering text = CampaignTurnTests.answering (ConcurrentQueue()) text

let private turn (pages: Page list) (input: string) =
    task {
        let planned: Interpretation =
            { Actions =
                [ { Actor = bram
                    Intent = input
                    Kind = NoRoll "" } ] }

        let resolution =
            { ResolveTests.resolution with
                Ops = [] }

        let engine =
            { Shared.create (new HttpClient(new Silent())) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Resolver = agent (answering (Json.serialize resolution)) "resolver"
                Narrator = agent (new NarrationTests.StubChat([ "It is done." ])) "narrator" }

        let! outcome = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        let page: Page = Expect.wantOk outcome "played"
        return pages @ [ page ]
    }

let private isRefused (pages: Page list) = (List.last pages).Actions |> List.exists _.Kind.IsImpossible

[<Tests>]
let tests =
    testList
        "what leaves a pack, turn by turn"
        [ testTask "each flask that is thrown is gone, and the third is refused" {
              let line = "Bram throws a flask of oil down the stair."
              let! (first: Page list) = turn [ opening ] line
              Expect.contains (List.last first).Events (PackUsed(pack, "oil", 1)) "one gone"
              Expect.stringContains (Slice.stateSlice (Evolve.ofPages first) []) "oil (1 flask)" "one left"
              let! (second: Page list) = turn first line
              Expect.isFalse (isRefused second) "the second is thrown"
              let! (third: Page list) = turn second line
              Expect.isTrue (isRefused third) "there is no third"
              Expect.isFalse ((List.last third).Events |> List.exists _.IsPackUsed) "and nothing goes"
          }

          testTask "the \"has no\" question sees what the pack holds" {
              let world = Evolve.ofPages [ opening ]
              let server = new Silent()

              let copied =
                  Json.serialize
                      {| Objects =
                          [ {| Actor = "bram"
                               Words = "his sketch" |} ] |}

              let engine =
                  { Shared.create (new HttpClient(server)) Llm.defaults with
                      ObjectCopier = agent (answering copied) "objects" }

              let act: PlannedAction =
                  { Actor = bram
                    Intent = "Bram looks toward the stairs"
                    Kind = NoRoll "" }

              let! _ =
                  SideQuestions.checkObjects
                      engine
                      world
                      (Schema.Ids.ofWorld world)
                      ""
                      "Bram finishes his sketch and looks toward the stairs."
                      [ act ]
                      CancellationToken.None

              let asked = server.Asked |> List.filter _.Contains("to this act?")
              Expect.isNonEmpty asked "asked"
              Expect.isTrue (asked |> List.forall _.Contains("10 torches")) "the pack's things are told"
          } ]
