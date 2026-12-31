/// Whole turns replayed from a recorded cassette: no GPU, same answers every time. If a prompt or schema
/// changes, the requests change and the replay misses (line endings do not count: keys normalise them); re-record with
///   dotnet run --project src/RPGGen.Eval -- play --record tests/RPGGen.Engine.Tests/cassettes/compass
module RPGGen.Engine.Tests.PipelineTests

open System
open System.IO
open System.Net.Http
open System.Threading
open Expecto
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let cassette = Path.Combine(AppContext.BaseDirectory, "cassettes", "compass")

/// Counts the requests that pass through to `inner` (a test's own sink: the one place a count is kept).
type CountingHandler(inner: HttpMessageHandler) =
    inherit DelegatingHandler(inner)
    let mutable requests = 0
    member _.Requests = requests

    override this.SendAsync(request, ct) =
        Interlocked.Increment(&requests) |> ignore
        base.SendAsync(request, ct)

let header: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "replay"
      Title = "replay"
      Seed = 42UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

let playAll () : Threading.Tasks.Task<Page list * Shared.TurnEvent list> =
    task {
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults
        let ct = CancellationToken.None
        // The sink the pipeline emits into.
        let events = ResizeArray<Shared.TurnEvent>()

        let! opening = Pipeline.opening engine Samples.compass events.Add ct
        let first = Expect.wantOk opening "the opening replays"

        // One input at a time, in order: each turn sees the pages before it.
        let! pages =
            TaskSeq.ofList Samples.smokeScript
            |> TaskSeq.foldAsync
                (fun (pages: Page list) input ->
                    task {
                        let! turn = Pipeline.turn engine header pages input events.Add ct
                        return pages @ [ Expect.wantOk turn $"the turn '{input}' replays" ]
                    })
                [ first ]

        return pages, List.ofSeq events
    }

/// What the recording answers to the setting question (#373) of each page, asked of the world after that page.
let settingAnswers (pages: Page list) =
    task {
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Shared.create http Llm.defaults

        return!
            TaskSeq.ofList pages
            |> TaskSeq.mapAsync (fun page ->
                let world = Evolve.ofPages (pages |> List.takeWhile (fun other -> other.Number <= page.Number))

                let place = World.tryLocation world.PartyLocation world
                let shot = (Illustrate.shotOf page world).Shot

                SideQuestions.settingOdds
                    engine
                    QuestionPrompts.settingRule
                    (QuestionPrompts.settingQuestion place shot)
                    CancellationToken.None)
            |> TaskSeq.toListAsync
    }

[<Tests>]
let tests =
    testList
        "pipeline (cassette)"
        [ testTask "nobody is asked whom a blow is at on the recording" {
              // A miss reads as "no odds" and changes nothing, so an asked question would go unseen here.
              let! (pages: Page list), _ = playAll ()

              Expect.equal
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["whomasked"]))
                  0.0
                  "re-record compass once one is asked"
          }

          testTask "no companion question is asked on the recording (#224)" {
              // A miss reads as "no odds" and changes nothing, so an asked question would go unseen here.
              let! (pages: Page list), _ = playAll ()

              Expect.equal
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["companionasked"]))
                  0.0
                  "re-record compass once one is asked"
          }

          testTask "no yes to a price is asked about on the recording (#621)" {
              let! (pages: Page list), _ = playAll ()

              Expect.equal
                  (pages.Tail |> List.sumBy (fun page -> page.Timings["yesasked"]))
                  0.0
                  "re-record compass once one is asked"
          }

          testTask "every turn page carries the picture cast choice (#183: the cast question replays)" {
              // A cassette miss reads as "no odds" (Llm.firstWordOdds), which would leave Cast None silently.
              let! (pages: Page list), _ = playAll ()

              Expect.isTrue
                  (pages |> List.skip 1 |> List.forall _.Cast.IsSome)
                  "Cast is Some on every turn page: re-record compass after a cast prompt change"
          }

          testTask
              "the picture's setting is asked with a recorded answer on every page (#373: the setting questions replay)" {
              // A cassette miss reads as "no odds", which would leave Setting None silently. An unsure model leaves it None too,
              // so each page's own question is asked again: its answer must be on the recording, sure or not.
              let! (pages: Page list), _ = playAll ()
              let! (answers: Map<string, float> option list list) = settingAnswers pages

              Expect.isTrue
                  (answers |> List.forall (fun orders -> not orders.IsEmpty && orders |> List.forall _.IsSome))
                  "re-record compass after a change to the setting questions"

              Expect.exists pages _.Setting.IsSome "a sure answer is kept on its page"
          }

          testTask "the recorded story replays page for page" {
              let! (pages: Page list), events = playAll ()
              Expect.equal pages.Length 6 "opening + 5 turns"
              Expect.isTrue (pages |> List.forall (fun page -> page.Narration.Length > 200)) "every page is narrated"

              Expect.isTrue
                  (pages |> List.skip 1 |> List.forall (fun page -> not page.Actions.IsEmpty))
                  "every turn has actions"

              let rolled =
                  pages
                  |> List.collect _.Rolls
                  |> List.filter (function
                      | Checked _ -> true
                      | _ -> false)

              Expect.isGreaterThanOrEqual rolled.Length 4 "the interpreter asks for rolls"

              Expect.exists
                  events
                  (function
                  | Shared.NarrationDelta _ -> true
                  | _ -> false)
                  "narration streams"
          }

          testTask "the world after replay satisfies the invariants" {
              let! pages, _ = playAll ()
              let world = Evolve.ofPages pages
              Expect.equal world.Party.Length 2 ""

              for partyMember in world.Party do
                  Expect.equal world.Characters[partyMember].Location world.PartyLocation "the party is together"

              for character in world.Characters.Values do
                  Expect.isTrue
                      (character.Hp.Current >= 0 && character.Hp.Current <= character.Hp.Max)
                      $"{character.Name} HP"

              // Every page against the world before it (the opening against the empty world).
              let worlds = pages |> List.scan (fun before page -> Evolve.fold before page.Events) Evolve.empty

              for index, (before, after) in List.pairwise worlds |> List.indexed do
                  Expect.isEmpty (Invariants.check before after) $"page {index}"
          }

          testTask "pages round-trip through the store" {
              let! pages, _ = playAll ()
              let root = Path.Combine(Path.GetTempPath(), "rpggen-store-" + Guid.NewGuid().ToString("N"))
              let stories = Store.StoriesRoot root
              Expect.wantOk (Store.create stories header) "created"

              pages |> List.iter (fun page -> Expect.wantOk (Store.append stories header.Id page) "stored")

              let story = Expect.wantOk (Store.load stories header.Id) "the story loads"
              Expect.equal story.Pages pages "same pages"
              Expect.equal story.World (Evolve.ofPages pages) "same world"
              Expect.isOk (Store.tearOut stories header.Id) "tear out the last page"
              let shorter = Expect.wantOk (Store.load stories header.Id) "the story loads after the tear-out"
              Expect.equal shorter.Pages (List.take 5 pages) "one fewer"

              Directory.Delete(root, true)
          }

          testTask "a refused slash command fails the turn with its reason and calls no model" {
              let counting = new CountingHandler(new Cassette.Handler(Cassette.Replay cassette))
              let http = new HttpClient(counting)
              let engine = Shared.create http Llm.defaults
              let! opening = Pipeline.opening engine Samples.compass ignore CancellationToken.None
              let first = Expect.wantOk opening "the opening replays"
              let callsBefore = counting.Requests
              let events = ResizeArray<Shared.TurnEvent>()

              for input, reason in
                  [ "/go north", "no way from here is called \"north\""
                    "/give the moon to nobody", "does not hold the moon"
                    "/dance", "there is no /dance command" ] do
                  let! turn = Pipeline.turn engine header [ first ] input events.Add CancellationToken.None

                  match turn with
                  | Error error -> Expect.stringContains error reason input
                  | Ok _ -> failtestf "%s: expected a refusal" input

              Expect.equal counting.Requests callsBefore "no model call"

              Expect.isFalse
                  (events
                   |> Seq.exists (function
                       | Shared.PageReady _ -> true
                       | _ -> false))
                  "no page"

              Expect.isFalse
                  (events
                   |> Seq.exists (function
                       | Shared.Stage "interpreting" -> true
                       | _ -> false))
                  "no interpreting"

              http.Dispose()
          } ]
