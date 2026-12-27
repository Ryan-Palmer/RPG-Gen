/// A won look tells the way to an event (#469), played as a turn with scripted models.
module RPGGen.Engine.Tests.WayClueTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

/// No odds for any question, so every check behind the turn leaves the page as it was.
type private NoOdds() =
    inherit HttpMessageHandler()

    override _.SendAsync(_, _) =
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound, Content = new StringContent "no odds"))

/// The opening page of an arc whose events wait at the Drowned Mill, away from the party.
let private opening () =
    let fake = ArcStepTests.fakeWriter [ ArcStepTests.spine ]

    let writer =
        { fake.Writer with
            Detail =
                fun agent prompt ct ->
                    task {
                        let! drafted = fake.Writer.Detail agent prompt ct

                        return
                            drafted
                            |> Result.map (fun detail ->
                                { detail with
                                    Cast =
                                        [ { Name = "Drowned Mill"
                                            Pronouns = None
                                            Kind = ArcDraft.Place
                                            Role = "where it waits"
                                            Wants = ""
                                            Safety = ArcDraft.Dangerous
                                            Hub = ArcDraft.NotHub } ] })
                    }
            Where =
                fun question _ _ ->
                    let line = question.Split '\n' |> Array.find (fun line -> line.EndsWith ": Drowned Mill")

                    Task.FromResult(Ok(Map [ line.Split(':').[0], 1.0 ])) }

    let events, _ =
        ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None
        |> Async.AwaitTask
        |> Async.RunSynchronously
        |> Result.defaultWith (fun error -> failwithf "%A" error)

    { blank 0 with
        Events = setupEvents @ events @ ArcStep.openingPeople (Evolve.fold world events) }

let private look =
    { Actor = world.Party.Head
      Intent = "looks about"
      Kind = Check("to see", SkillCheck Perception, Easy, Normal, None) }

/// One turn that looks about, under the story's `seed`: the page and the Resolver's requests.
let private turn (opening: Page) (seed: uint64) =
    task {
        let engine = Shared.create (new HttpClient(new NoOdds())) Llm.defaults
        let agent name (client: Microsoft.Extensions.AI.IChatClient) = Llm.agent client name "" 0.0f

        let resolver =
            new AskPersonTests.Scripted(
                [ fun () ->
                      Json.serialize (
                          { Beat = "beat"
                            Time = Moments 6
                            Ops = []
                            Reply = None
                            Illustration = { Shot = "shot"; Mood = "mood" }
                            Summary = "summary" }
                          : Resolution
                      ) ]
            )

        let engine =
            { engine with
                Notebook = false
                Interpreter =
                    agent
                        "interpreter"
                        (new AskPersonTests.Scripted([ fun () -> Json.serialize { Actions = [ look ] } ]))
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" (new NarrationTests.StubChat([ "The tide turns." ])) }

        let! page =
            Pipeline.turn
                engine
                { PipelineTests.header with
                    Seed = seed }
                [ opening ]
                "We look about."
                ignore
                CancellationToken.None

        return Expect.wantOk page "played", resolver.Requests
    }

[<Tests>]
let tests =
    testList
        "a won look tells the way to an event (#469)"
        [ testTask "won: found by code, told to both writers and on the page; lost: nothing" {
              let opening = opening ()

              let! turns = [ 1UL .. 12UL ] |> List.map (turn opening) |> Task.WhenAll

              let won, lost =
                  turns
                  |> List.ofArray
                  |> List.partition (fun (page: Page, _: string list) ->
                      page.Rolls
                      |> List.exists (function
                          | Checked(_, _, _, _, success) -> success
                          | _ -> false))

              Expect.isNonEmpty won "a seed wins"
              Expect.isNonEmpty lost "a seed loses"

              let (page: Page), (requests: string list) = won.Head
              let words = Expect.wantSome (WayClue.told page.Events) "found"
              Expect.stringContains words "Drowned Mill" "by its name"
              Expect.stringContains requests.Head "THE PARTY FINDS THIS ON THIS PAGE" "the Resolver is told"
              Expect.stringContains page.Beat words "in the beat"
              Expect.stringContains page.Narration words "added where the storyteller left it out"

              let after = Evolve.ofPages [ opening; page ]
              let mill = after.Locations.Values |> Seq.find (fun place -> place.Name = "Drowned Mill")

              Expect.isTrue
                  ((Chart.ofPages [ opening; page ] after).Places
                   |> List.exists (fun place -> place.Id = mill.Id && place.MaySetOut))
                  "the map has its button"

              Expect.isNone (StoryArc.wayToTell after) "one place: told once"

              let (page: Page), (requests: string list) = lost.Head
              Expect.isNone (WayClue.told page.Events) "nothing on a failed roll"
              Expect.isFalse (requests.Head.Contains "THE PARTY FINDS THIS") "and no note"
          } ]
