/// Who stays and who comes along by the player's words (#582, docs/design/companions-wait.md), through whole turns with a
/// stand-in model: what is asked, who goes, and what the page says in a fight.
module RPGGen.Engine.Tests.StaysTurnTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private stills = ConcurrentQueue<string>()
let private stillAsked () = List.ofSeq stills

/// Answers the question about a companion with this word, and no other question.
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

            if body.Contains " still at " then
                stills.Enqueue body

            if body.Contains "What do these words say of" then
                asked.Enqueue body

                let reply =
                    """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                        .Replace("WORD", word)

                return
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                    )
            else
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
        }

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private magnus = CharacterId "magnus"
let private mill = LocationId "mill"

let private companion =
    { start.Characters[CharacterId "bram"] with
        Id = magnus
        Name = "Magnus"
        Joined = Some start.Clock }

let private way from toward =
    ExitAdded(
        from,
        { To = toward
          Label = "along the stream"
          Tags = Set.empty }
    )

/// The opening with Magnus in the party and the mill next door, then these events.
let private pages events =
    [ { NotebookPromptTests.blank 0 with
          Events =
              setup
              @ [ LocationCreated
                      { start.Locations[start.PartyLocation] with
                          Id = mill
                          Name = "The Mill"
                          Exits = [] }
                  way start.PartyLocation mill
                  way mill start.PartyLocation
                  CompanionJoined companion ]
          Narration = "The rain falls. The mill is near." }
      { NotebookPromptTests.blank 1 with
          Events = events
          Narration = "Magnus nods." } ]

let private turnWith ops word (pages: Page list) (input: string) =
    task {
        let server = new Server(word)
        use http = new HttpClient(server)

        let round: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration = { Shot = "the mill"; Mood = "calm" }
              Summary = "They fought." }

        let resolution: Resolution =
            { Beat = "They look around."
              Reply = None
              Time = Moments 1
              Ops = ops
              Illustration = { Shot = "the mill"; Mood = "calm" }
              Summary = "They looked around." }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = DrawnInTests.agent "interpreter" """{"Actions":[]}"""
                Orders = DrawnInTests.agent "orders" """{"Orders":[]}"""
                Resolver =
                    DrawnInTests.agent
                        "resolver"
                        (if (Evolve.ofPages pages).Combat.IsSome then
                             Json.serialize round
                         else
                             Json.serialize resolution)
                Narrator = DrawnInTests.agent "narrator" "They look around." }

        let! page = Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None
        let page = Expect.wantOk page "played"
        let after: World = Evolve.ofPages (pages @ [ page ])
        return page, after, server.Asked
    }

let private turn word pages input = turnWith [] word pages input

[<Tests>]
let tests =
    testList
        "a companion stays or comes along by words that code cannot read (#582)"
        [ testTask "told to stay: he is asked about in both orders, and the walk goes without him" {
              let! _, (world: World), asked = turn "STAY" (pages []) "We go to the mill and Magnus guards the door."

              Expect.hasLength asked 2 "both orders"
              Expect.stringContains (List.head asked) "and Magnus is one of them" "he is with them"
              Expect.equal world.PartyLocation mill "they went"
              Expect.isTrue (World.isAway world world.Characters[magnus]) "without him"
          }

          testTask "any other answer leaves all as it was" {
              for word in [ "GO"; "OTHER" ] do
                  let! (_: Page), (world: World), (asked: string list) =
                      turn word (pages []) "We go to the mill and Magnus picks the lock."

                  Expect.hasLength asked 1 "one is enough"
                  Expect.equal world.PartyLocation mill "they went"
                  Expect.isTrue (List.contains magnus world.Party) $"with him: {word}"
          }

          testTask "told to wait before, he comes along on GO alone" {
              let waiting = pages [ WaitSet(magnus, Some start.PartyLocation) ]

              for word, isWith in [ "GO", true; "STAY", false; "OTHER", false ] do
                  let! (_: Page), (world: World), (asked: string list) = turn word waiting "We all go to the mill."
                  Expect.stringContains (List.head asked) "Magnus was told to wait at" "as it stands"
                  Expect.equal world.PartyLocation mill "they went"
                  Expect.equal (List.contains magnus world.Party) isWith word
          }

          testTask "nobody named and nobody waiting: nothing is asked" {
              let! (_: Page), (_: World), (asked: string list) = turn "STAY" (pages []) "We all go to the mill."
              Expect.isEmpty asked "not asked"
          }

          testTask "told to stay on the page after a wait that is over, he stays" {
              let input = "Magnus waits here while Mira looks into the barn."

              let waited =
                  pages [ WaitSet(magnus, Some start.PartyLocation) ]
                  |> List.map (fun page -> if page.Number = 1 then { page with Input = input } else page)

              let! (_: Page), (world: World), (asked: string list) =
                  turn "STAY" waited "We go to the mill and Magnus guards the door."

              Expect.stringContains (List.head asked) "and Magnus is one of them" "he waits no longer"
              Expect.isTrue (World.isAway world world.Characters[magnus]) "but he stays"
          }

          testTask "with him told to wait, the question whether the party has gone names the others (#582)" {
              let! (_: Page), (_: World), (_: string list) =
                  turnWith
                      [ CreateLocation
                            { Name = "Old Well"
                              Description = "a well"
                              Visual = "a well"
                              ConnectTo = Some(Place "cliff-foot")
                              WayThere = "down"
                              WayBack = "up"
                              PartyEntersNow = false } ]
                      "STAY"
                      (pages [])
                      "Magnus, wait here; we go down to the old well."

              let still = stillAsked () |> List.filter _.Contains("is Mira or Bram still at Cliff Foot?")
              Expect.isNonEmpty still "by name"
          }

          testTask "called into a fight, he stays where he is and the page says so" {
              let foe =
                  { companion with
                      Id = CharacterId "rask"
                      Name = "Rask"
                      Kind = NonPlayer
                      Joined = None
                      Attitude = Hostile
                      Location = mill
                      StatBlock = Some "bandit" }

              let one id side zone : Combatant =
                  { Id = id
                    Side = side
                    Initiative = 10
                    Zone = zone }

              let fight =
                  pages
                      [ WaitSet(magnus, Some start.PartyLocation)
                        PartyMoved(mill, [ CharacterId "mira"; CharacterId "bram" ])
                        CharacterCreated foe
                        FightBegan
                            { Round = 1
                              Order =
                                [ one (CharacterId "mira") PartySide None
                                  one (CharacterId "bram") PartySide None
                                  one foe.Id FoeSide (Some Close) ]
                              Timers = []
                              StartedOnPage = 1
                              Fled = None
                              Edges = None } ]

              let! (page: Page), (world: World), (_: string list) = turn "GO" fight "Magnus, come down and help us!"
              let told = "Magnus waits at Cliff Foot and is too far off to come into this fight."
              Expect.isTrue (World.isAway world world.Characters[magnus]) "not there"
              Expect.stringContains page.Narration told "said"
              Expect.stringContains page.Beat told "and in the beat"
          } ]
