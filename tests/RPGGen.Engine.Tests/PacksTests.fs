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

/// A turn, with its requests: to the Resolver in `asked`, to the storyteller in `narrator`.
let private turnTelling
    (asked: ConcurrentQueue<string>)
    (narrator: NarrationTests.StubChat)
    (pages: Page list)
    (input: string)
    =
    task {
        let planned: Interpretation =
            { Actions =
                [ { Actor = bram
                    Intent = input
                    Kind = NoRoll "" } ] }

        // In a fight.
        let orders: Orders.RoundOrders =
            { Orders =
                [ { Actor = MemberId "bram"
                    Intent = input
                    Kind = Orders.OrderKind.Attack(TargetId "rook", None) } ]
              Leave = None }

        let resolution =
            { ResolveTests.resolution with
                Ops = [] }

        // A round's answer has its turns too.
        let resolved (answer: string) =
            if (Evolve.ofPages pages).Combat.IsSome then """{"Turns":[],""" + answer.Substring 1 else answer

        let engine =
            { Shared.create (new HttpClient(new Silent())) Llm.defaults with
                Interpreter = agent (answering (Json.serialize planned)) "interpreter"
                Orders = agent (answering (Json.serialize orders)) "orders"
                Resolver = agent (CampaignTurnTests.answering asked (resolved (Json.serialize resolution))) "resolver"
                Narrator = agent narrator "narrator" }

        let! outcome = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        let page: Page = Expect.wantOk outcome "played"
        return pages @ [ page ]
    }

let private stub () = new NarrationTests.StubChat([ "It is done." ])
let private turn pages input = turnTelling (ConcurrentQueue()) (stub ()) pages input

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

          testTask "with no torch left they go down in the dark, and both writers are told" {
              let empty =
                  { opening with
                      Events = opening.Events @ [ PackUsed(pack, "torches", 10); TimeAdvanced 90 ] }

              let asked = ConcurrentQueue()
              let narrator = stub ()

              let! (pages: Page list) =
                  turnTelling asked narrator [ empty ] "We light a torch and start down the stair."

              Expect.isFalse (isRefused pages) "they go"
              Expect.isFalse ((List.last pages).Events |> List.exists _.IsPackUsed) "nothing goes"
              let words = "NONE LEFT: the party's torches are used up"
              Expect.isTrue (asked |> Seq.exists _.Contains(words)) "the Resolver"
              Expect.stringContains narrator.Asked words "the storyteller"
              let! (refused: Page list) = turn [ empty ] "Bram lights a torch."
              Expect.isTrue (isRefused refused) "nothing else to do"
          }

          testTask "caltrops go from hand to hand without the pack, and none are given twice" {
              let line = "Bram takes the caltrops out of his pack and hands them to Mira."
              let! (first: Page list) = turn [ opening ] line
              let world = Evolve.ofPages first
              Expect.equal world.Items[pack].Holder (HeldBy bram) "the pack is Bram's"

              Expect.exists
                  (World.itemsHeldBy (CharacterId "mira") world)
                  (fun item -> item.Name = "Caltrops")
                  "Mira has them"

              let! (second: Page list) = turn first line
              Expect.isTrue (isRefused second) "none is left"
          }

          testTask "in a fight too" {
              let line = "Bram throws a flask of oil down the stair."
              let before = Evolve.ofPages [ opening ]

              let _, met, _ =
                  Decide.applyOps
                      (Decide.unchecked (Rng.seeded 1UL))
                      before
                      [ CreateCharacter
                            { Name = "Rook"
                              Pronouns = Some Pronouns.He
                              Concept = "a bandit"
                              Visual = "a thin man in a patched coat"
                              Description = "Angry."
                              StatBlock = Some "bandit"
                              Attitude = Hostile
                              Place = Place "here"
                              Carrying = [] } ]

              let began, _ =
                  Combat.ambush
                      7UL
                      1
                      (Evolve.fold before met)
                      [ StartFight([ CharacterId "rook" ], false, "he sets on them") ]

              let fight events =
                  { opening with
                      Events = opening.Events @ met @ began @ events }

              let! (thrown: Page list) = turn [ fight [] ] line
              Expect.isSome (List.last thrown).Round "a round"
              Expect.contains (List.last thrown).Events (PackUsed(pack, "oil", 1)) "one gone"
              let! (none: Page list) = turn [ fight [ PackUsed(pack, "oil", 2) ] ] line
              Expect.isTrue (isRefused none) "none left"

              let dark = fight [ PackUsed(pack, "torches", 10); TimeAdvanced 90 ]
              let asked, narrator = ConcurrentQueue(), stub ()
              let! (pages: Page list) = turnTelling asked narrator [ dark ] "Bram lights a torch and attacks Rook."
              Expect.isSome (List.last pages).Round "a round"
              Expect.isFalse (isRefused pages) "he strikes"
              let words = "NONE LEFT: the party's torches are used up"
              Expect.isTrue (asked |> Seq.exists _.Contains(words)) "the Resolver"
              Expect.stringContains narrator.Asked words "the storyteller"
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
