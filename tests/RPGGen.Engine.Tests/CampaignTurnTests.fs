/// A turn of a campaign file's story (#515): what is really so is sent to the Resolver on every page, and to nobody else.
module RPGGen.Engine.Tests.CampaignTurnTests

open System
open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

/// Keeps what it is asked and fails it.
type private Overheard(asked: ConcurrentQueue<string>) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            match request.Content with
            | null -> ()
            | content ->
                let! body = content.ReadAsStringAsync ct
                asked.Enqueue body

            return raise (HttpRequestException "no live calls in tests")
        }

let private answering (asked: ConcurrentQueue<string>) (reply: string) =
    { new IChatClient with
        member _.GetResponseAsync(messages, _, _) =
            messages |> Seq.iter (_.Text >> asked.Enqueue)
            Task.FromResult(ChatResponse(ChatMessage(ChatRole.Assistant, reply)))

        member _.GetStreamingResponseAsync(_, _, _) = failwith "not streamed"
        member _.GetService(_, _) = null
        member _.Dispose() = () }

[<Tests>]
let tests =
    testList
        "a turn of a campaign file's story (#515)"
        [ testTask "what is really so goes to the Resolver, and to no other reader" {
              let root = RepoRoot.find (IO.DirectoryInfo __SOURCE_DIRECTORY__)
              let text = IO.File.ReadAllText(IO.Path.Combine(root, "campaigns", "the-quiet-part.json"))
              let ready = Expect.wantOk (CampaignStore.read text) "reads"
              let hero = (Evolve.fold Evolve.empty ready.Events).Party.Head
              let interpreter, resolver, others = ConcurrentQueue(), ConcurrentQueue(), ConcurrentQueue()
              let narrator = new NarrationTests.StubChat([ "The rain falls." ])
              let agent name client = Llm.agent client name "" 0.0f

              let resolution: Resolution =
                  { Beat = "They wait in the rain."
                    Time = Moments 6
                    Ops = []
                    Reply = None
                    Illustration = { Shot = "Rain"; Mood = "grim" }
                    Summary = "They wait." }

              let planned: Interpretation =
                  { Actions =
                      [ { Actor = hero
                          Intent = "wait"
                          Kind = NoRoll "waiting" } ] }

              let engine =
                  { Shared.create (new HttpClient(new Overheard(others))) Llm.defaults with
                      Interpreter = agent "interpreter" (answering interpreter (Json.serialize planned))
                      Resolver = agent "resolver" (answering resolver (Json.serialize resolution))
                      Narrator = agent "narrator" narrator }

              let opening: Page =
                  { NotebookPromptTests.blank 0 with
                      Events = ready.Events }

              let! outcome =
                  Pipeline.turn engine PipelineTests.header [ opening ] "We wait." ignore CancellationToken.None

              let page: Page = Expect.wantOk outcome "played"

              // The plot step after the page: the plotter, the reviser and every question.
              let! (_: PlotStep.PlotStep) =
                  PlotStep.plotStep (PlotStep.plotter engine) [ opening; page ] CancellationToken.None

              let truth = ready.Campaign.Truth
              let sent (asked: ConcurrentQueue<string>) = String.concat "\n" asked
              Expect.stringContains (sent resolver) truth "the Resolver reads it"
              Expect.stringContains (sent resolver) "Never write anything against it" "with its rules"
              Expect.stringContains (sent resolver) "may tell a part of it" "and what may be told"
              Expect.isFalse ((sent interpreter).Contains truth) "not the Interpreter"
              Expect.isFalse (narrator.Asked.Contains truth) "not the storyteller"
              Expect.isGreaterThan others.Count 0 "others were asked"
              // Its first words, which JSON does not escape.
              Expect.isFalse ((sent others).Contains(truth.Substring(0, 30))) "nor anybody else"
              let world = Evolve.fold Evolve.empty ready.Events

              Expect.isFalse
                  ((ArcPrompts.reviseUser world [ opening ] world.Arc.Value (ActBreak 1)).Contains truth)
                  "nor the reviser"

              let ordinary =
                  { world with
                      Arc = world.Arc |> Option.map (fun arc -> { arc with Truth = None }) }

              Expect.equal (ArcPrompts.truthNote ordinary) "" "an ordinary story has no such line"
          } ]

/// Our campaign with a cellar behind a way that is shut (#567) until the first act's first event: that way, the event's key
/// and page 0's events.
let private withShutWay () =
    let root = RepoRoot.find (IO.DirectoryInfo __SOURCE_DIRECTORY__)
    let text = IO.File.ReadAllText(IO.Path.Combine(root, "campaigns", "the-quiet-part.json"))
    let ready = Expect.wantOk (CampaignStore.read text) "reads"
    let world = Evolve.fold Evolve.empty ready.Events

    let gate =
        (world.Locations.Values |> Seq.find (fun place -> place.Name = ready.Campaign.Places.Head.Name)).Id

    let cellar =
        CreateLocation
            { Name = "The Deep Cellar"
              Description = "a cellar"
              Visual = "a cellar"
              ConnectTo = Some(Place(Id.location gate))
              WayThere = "down the steps"
              WayBack = "up the steps"
              PartyEntersNow = false }

    let deeper, made, _ = Decide.applyOps (Decide.unchecked (Rng.fixedRolls [ 10 ])) world [ cellar ]

    let pair = gate, (deeper.Locations.Values |> Seq.find (fun place -> place.Name = "The Deep Cellar")).Id

    let beat = StoryArc.beatsOf 1 world.Arc.Value |> List.find (_.Turn >> not)

    let way =
        { One = fst pair
          Other = snd pair
          Seen = "Grey rubble chokes the arch from side to side."
          Open = "The arch stands clear, with dust on the stones."
          Until = Opener.Happened beat.Key }

    way, beat.Key, ready.Events @ made @ [ WayShut way ]

/// Answers the question of the shut way with this word, and fails every other call.
type private Judge(word: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body = Option.ofObj request.Content |> Option.get |> _.ReadAsStringAsync(ct)

            if not (body.Contains "is that way still shut") then
                raise (HttpRequestException "no live calls in tests")

            let odds =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":0.0}]}]}}]}"""

            return new HttpResponseMessage(Content = new StringContent(odds.Replace("WORD", word)))
        }

/// One turn after `pages`, with these ops asked for each time the Resolver is asked, and a storyteller who tells nothing.
/// `kept`: is the shut way told as still shut? With what the Resolver was asked.
let private turnJudged (kept: string) (ops: Op list) (pages: Page list) =
    task {
        let world = Evolve.ofPages pages
        let agent name client = Llm.agent client name "" 0.0f
        let narrator = new NarrationTests.StubChat([ "The rain falls." ])
        let resolver = ConcurrentQueue()

        let resolution: Resolution =
            { Beat = "They go on."
              Time = Moments 6
              Ops = ops
              Reply = None
              Illustration = { Shot = "Rain"; Mood = "grim" }
              Summary = "They go on." }

        let planned: Interpretation =
            { Actions =
                [ { Actor = world.Party.Head
                    Intent = "walk on"
                    Kind = NoRoll "walking" } ] }

        let engine =
            { Shared.create (new HttpClient(new Judge(kept))) Llm.defaults with
                Interpreter = agent "interpreter" (answering (ConcurrentQueue()) (Json.serialize planned))
                Resolver = agent "resolver" (answering resolver (Json.serialize resolution))
                Narrator = agent "narrator" narrator }

        let! outcome = Pipeline.turn engine PipelineTests.header pages "We go on." ignore CancellationToken.None
        return Expect.wantOk outcome "played", narrator.Asked, Seq.toList resolver
    }

let private turnWith ops pages =
    task {
        let! page, asked, _ = turnJudged "YES" ops pages
        return page, asked
    }

[<Tests>]
let shutWayTests =
    testList
        "a turn at a shut way (#567)"
        [ testTask "the page tells what is seen, keeps them out, and tells it open once its event has happened" {
              let way, key, events = withShutWay ()

              let opening: Page =
                  { NotebookPromptTests.blank 0 with
                      Events = events }

              let! came, asked = turnWith [ MoveParty way.One ] [ opening ]
              Expect.equal (Evolve.ofPages [ opening; came ]).PartyLocation way.One "they come to it"
              Expect.stringContains came.Narration way.Seen "code adds what the storyteller left out"
              Expect.stringContains asked way.Seen "who was told of it"
              Expect.isFalse (asked.Contains way.Open) "but not what is seen later"

              let! kept, _ = turnWith [ MoveParty way.Other ] [ opening; came ]
              Expect.equal (Evolve.ofPages [ opening; came; kept ]).PartyLocation way.One "they stay"
              Expect.stringContains kept.Narration "They do not get through" "and the page says so"
              Expect.isFalse (kept.Narration.Contains way.Seen) "what is seen is not told twice"

              let happened =
                  { kept with
                      Arced = Some [ BeatReached(key, kept.Number) ] }

              let! opened, _ = turnWith [] [ opening; came; happened ]
              let after = Evolve.ofPages [ opening; came; happened; opened ]
              Expect.isEmpty after.Shut "it is open"
              Expect.stringContains opened.Narration way.Open "and the page tells it"

              let! through, _ = turnWith [ MoveParty way.Other ] [ opening; came; happened; opened ]
              Expect.equal (Evolve.fold after through.Events).PartyLocation way.Other "they go through"
          }

          testTask
              "a beat that tells them past it is written again, and else the page says that they do not get through" {
              let way, _, events = withShutWay ()

              let opening: Page =
                  { NotebookPromptTests.blank 0 with
                      Events = events }

              let! came, _, onTheWay = turnJudged "NO" [ MoveParty way.One ] [ opening ]

              Expect.isFalse
                  (onTheWay |> List.exists (fun (text: string) -> text.Contains "STILL SHUT"))
                  "no note before they are there"

              Expect.isFalse came.Repaired "and no question"
              let pages = [ opening; came ]

              let! held, _, asked = turnJudged "YES" [] pages
              Expect.isFalse held.Repaired "told right: once"
              Expect.isFalse (held.Narration.Contains "They do not get through") "and nothing is added"

              let requests = asked |> List.filter (fun (text: string) -> text.Contains "THE PLAYER WROTE")
              Expect.equal requests.Length 1 "one request"

              Expect.isGreaterThan
                  (requests.Head.IndexOf "STILL SHUT")
                  (requests.Head.IndexOf "DICE:")
                  "the note stands after the words and the dice"

              let! past, _, asked = turnJudged "NO" [] pages
              Expect.isTrue past.Repaired "told wrong: written again"

              Expect.equal
                  (asked |> List.filter (fun (text: string) -> text.Contains "STILL SHUT") |> List.length)
                  2
                  "with the note in both requests"

              Expect.equal (Evolve.ofPages (pages @ [ past ])).PartyLocation way.One "they stay"
              Expect.stringContains past.Narration "They do not get through" "the second is no better: the page says so"
              Expect.isFalse (past.Beat.Contains "They go on.") "and what it told of the other side is gone"
              Expect.isFalse (past.Summary.Contains "They go on.") "from what later pages read, too"
              Expect.stringContains past.Beat way.Seen "code tells the page"
              Expect.stringContains (string past.Shot) way.Seen "and gives the picture"
              Expect.stringContains held.Beat "They go on." "a page told right keeps its own words"
          }

          testTask "a file without a shut way plays on as before: every way is open, and code adds no word" {
              let root = RepoRoot.find (IO.DirectoryInfo __SOURCE_DIRECTORY__)
              let text = IO.File.ReadAllText(IO.Path.Combine(root, "campaigns", "the-quiet-part.json"))
              let ready = Expect.wantOk (CampaignStore.read text) "reads"

              let opening: Page =
                  { NotebookPromptTests.blank 0 with
                      Events = ready.Events }

              let world = Evolve.ofPages [ opening ]
              let toward = world.Locations.Keys |> Seq.filter ((<>) world.PartyLocation) |> Seq.toList

              let! pages =
                  toward
                  |> List.fold
                      (fun (played: Task<Page list>) place ->
                          task {
                              let! pages = played
                              let! page, asked = turnWith [ MoveParty place ] pages

                              Expect.equal
                                  (Evolve.fold (Evolve.ofPages pages) page.Events).PartyLocation
                                  place
                                  "they get there"

                              Expect.equal page.Narration "The rain falls." "the storyteller's words alone"
                              Expect.isFalse (asked.Contains "is shut:") "and is told of no shut way"
                              return pages @ [ page ]
                          })
                      (Task.FromResult [ opening ])

              let events = pages |> List.collect Evolve.pageEvents
              Expect.isFalse (events |> List.exists (fun event -> event.IsWayShut || event.IsWayOpened)) "no such event"
              Expect.isFalse ((Json.serialize events).Contains "locked") "and no such tag"
          } ]
