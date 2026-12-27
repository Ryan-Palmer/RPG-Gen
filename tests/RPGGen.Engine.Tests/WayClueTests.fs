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

let private cast name kind role : ArcDraft.Cast =
    { Name = name
      Pronouns = None
      Kind = kind
      Role = role
      Wants = ""
      Safety = ArcDraft.Dangerous
      Hub = ArcDraft.NotHub }

/// The opening page of an arc whose events wait at the Drowned Mill, away from the party.
let private opening (people: ArcDraft.Cast list) =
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
                                    Cast = people @ [ cast "Drowned Mill" ArcDraft.Place "where it waits" ] })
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
        // Old Tam as play makes a person: with a stat block.
        Events =
            (setupEvents
             |> List.map (function
                 | CharacterCreated character when character.Id = tam ->
                     CharacterCreated
                         { character with
                             StatBlock = Some "commoner"
                             Attitude = Indifferent }
                 | event -> event))
            @ events
            @ ArcStep.openingPeople (Evolve.fold world events) }

let private look =
    { Actor = world.Party.Head
      Intent = "looks about"
      Kind = Check("to see", SkillCheck Perception, Easy, Normal, None) }

/// One turn that looks about, under the story's `seed`: the page and the Resolver's requests.
let private turn (action: PlannedAction) (opening: Page) (seed: uint64) =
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
                        (new AskPersonTests.Scripted([ fun () -> Json.serialize { Actions = [ action ] } ]))
                Resolver = agent "resolver" resolver
                // The target question, which decides whom or what a check is made against.
                Targeter =
                    agent
                        "targeter"
                        (new AskPersonTests.Scripted(
                            [ fun () ->
                                  Json.serialize (
                                      { Target =
                                          match action.Kind with
                                          | Check(_, _, _, _, Some target) -> target
                                          | _ -> ObstacleId Obstacles.noTarget }
                                      : Shared.TargetReply
                                  ) ]
                        ))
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
              let opening = opening []

              let! turns = [ 1UL .. 12UL ] |> List.map (turn look opening) |> Task.WhenAll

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
          }

          testTask "a person of the plan who is asked says it, in their own mouth" {
              let ask =
                  { look with
                      Intent = "asks Tam what he has heard"
                      Kind = Check("to hear it", SkillCheck Persuasion, Easy, Normal, Some(ObstacleId "old-tam")) }

              // Made by the plan: a won roll on anybody else goes to what they hide (#444).
              let opening =
                  let page = opening []

                  { page with
                      // Named, so that the players can ask him.
                      Narration = "Old Tam waits on the shingle."
                      Arced =
                          Some(
                              page.Events
                              |> List.filter (function
                                  | CharacterCreated person -> person.Id = tam
                                  | _ -> false)
                          ) }

              let! turns = [ 1UL .. 12UL ] |> List.map (turn ask opening) |> Task.WhenAll

              let told =
                  turns
                  |> Array.choose (fun (page: Page, _) ->
                      WayClue.told page.Events |> Option.map (fun words -> page, words))

              let page, words = Expect.wantSome (Array.tryHead told) "a seed wins"
              Expect.stringContains words "Old Tam" "said by the one asked"
              Expect.stringContains words "Drowned Mill" "by its name"
              Expect.stringContains page.Narration words "on the page"
          } ]
