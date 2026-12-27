/// A blow at a foe that a page made next door (#541, docs/design/next-door.md), through a whole turn: the page is a round
/// page, its own events bring the foe in, and the timings count it.
module RPGGen.Engine.Tests.DrawnInTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private start = Evolve.fold Evolve.empty setup
let private miraId = CharacterId "mira"
let private guardId = CharacterId "skeleton-guard"

let private stair: Location =
    { start.Locations[start.PartyLocation] with
        Id = LocationId "stair-below"
        Name = "The Stair Below"
        Exits = [] }

let private guard =
    { start.Characters[miraId] with
        Id = guardId
        Name = "Skeleton Guard"
        Kind = NonPlayer
        Attitude = Hostile
        Concept = "a skeleton"
        Location = stair.Id }

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Narration = narration }

let private pages =
    [ page
          0
          (setup
           @ [ LocationCreated stair
               ExitAdded(
                   start.PartyLocation,
                   { Label = "down the stair"
                     To = stair.Id
                     Tags = Set.empty }
               ) ])
          "The rain falls."
      page 1 [ CharacterCreated guard ] "From the stair below, a skeleton lunges at Mira." ]

let private stab: PlannedAction =
    { Actor = miraId
      Intent = "Mira stabs the skeleton guard"
      Kind = Attack(guardId, None) }

let private agent name (reply: string) =
    let client =
        { new IChatClient with
            member _.GetResponseAsync(_, _, _) = Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

            member _.GetStreamingResponseAsync(messages, _, _) =
                (new NarrationTests.StubChat([ reply ]) :> IChatClient).GetStreamingResponseAsync(messages)

            member _.GetService(_, _) = null
            member _.Dispose() = () }

    Llm.agent client name "" 0.0f

/// Mira's blow as a whole turn; every side question goes unanswered.
let private turn () =
    task {
        use http = new HttpClient(new Cassette.Handler(Cassette.Replay "no-such-folder"))

        let resolution: RoundResolution =
            { Turns = []
              Reply = None
              Ops = []
              Illustration = { Shot = "Mira strikes"; Mood = "grim" }
              Summary = "Mira struck." }

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = agent "interpreter" (Json.serialize { Actions = [ stab ] })
                Resolver = agent "resolver" (Json.serialize resolution)
                Narrator = agent "narrator" "Steel rings on bone." }

        let! page =
            Pipeline.turn
                engine
                PipelineTests.header
                pages
                "Mira stabs the skeleton guard."
                ignore
                CancellationToken.None

        return Expect.wantOk page "played"
    }

[<Tests>]
let tests =
    testList
        "a blow brings in a foe made next door (#541)"
        [ testTask "the page is a round, its events move the foe first, and it is counted" {
              let! (written: Page) = turn ()
              Expect.equal written.Round (Some 1) "a round page"
              Expect.equal written.Events.Head (CharacterMoved(guardId, start.PartyLocation)) "stored, and first"
              Expect.equal written.Timings["nextdoor"] 1.0 "counted"

              Expect.isTrue
                  (written.Rolls
                   |> List.exists (function
                       | Attacked(attacker, target, _, _, _, _, _, _) -> attacker = miraId && target = guardId
                       | _ -> false))
                  "the blow is rolled"

              let after = Evolve.ofPages (pages @ [ written ])
              Expect.equal after.Characters[guardId].Location after.PartyLocation "replayed, it is with the party"
          }

          test "named in the words, it counts as here for a blow; somebody else who is not here does not" {
              let world = Evolve.ofPages pages
              let check input = Interpret.answerChecks world (Interpret.view world pages) input
              Expect.equal (check "Mira stabs the skeleton guard." [ stab ]) [ stab ] "the blow stands"

              let ogre =
                  (check
                      "Mira stabs the ogre."
                      [ { stab with
                            Intent = "Mira stabs the ogre" } ])
                      .Head

              Expect.isTrue ogre.Kind.IsImpossible "no ogre is here"
          } ]
