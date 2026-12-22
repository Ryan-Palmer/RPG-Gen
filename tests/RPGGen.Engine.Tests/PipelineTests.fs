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

/// Keeps the body of every request that passes through to `inner`, in order (a test's own sink).
type RecordingHandler(inner: HttpMessageHandler) =
    inherit DelegatingHandler(inner)
    let bodies = ResizeArray<string>()
    member _.Bodies = List.ofSeq bodies

    override this.SendAsync(request, ct) =
        match request.Content with
        | null -> ()
        | content -> bodies.Add(content.ReadAsStringAsync(ct).Result)

        base.SendAsync(request, ct)

let header: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "replay"
      Title = "replay"
      Seed = 42UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None }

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

[<Tests>]
let tests =
    testList
        "pipeline (cassette)"
        [ testTask "every turn page carries the picture cast choice (#183: the cast question replays)" {
              // A cassette miss reads as "no odds" (Llm.firstWordOdds), which would leave Cast None silently.
              let! (pages: Page list), _ = playAll ()

              Expect.isTrue
                  (pages |> List.skip 1 |> List.forall _.Cast.IsSome)
                  "Cast is Some on every turn page: re-record compass after a cast prompt change"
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
                  [ "/go north", "there is no way north from here"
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
          }

          testTask "a secret tie is in no play request: the whole recorded story asks exactly the same (#266)" {
              /// Every request of the recorded turns, with `extra` events on the opening page.
              let requests (extra: Arc -> Event list) =
                  task {
                      use recording = new RecordingHandler(new Cassette.Handler(Cassette.Replay cassette))
                      use http = new HttpClient(recording)
                      let engine = Shared.create http Llm.defaults
                      let! opening = Pipeline.opening engine Samples.compass ignore CancellationToken.None
                      let first = Expect.wantOk opening "the opening replays"
                      let arc = Expect.wantSome (Evolve.ofPages [ first ]).Arc "the recorded story has an arc"

                      let first =
                          { first with
                              Events = first.Events @ extra arc }

                      let! pages =
                          TaskSeq.ofList Samples.smokeScript
                          |> TaskSeq.foldAsync
                              (fun (pages: Page list) input ->
                                  task {
                                      let! turn = Pipeline.turn engine header pages input ignore CancellationToken.None
                                      return pages @ [ Expect.wantOk turn $"the turn '{input}' replays" ]
                                  })
                              [ first ]

                      return recording.Bodies, Evolve.ofPages pages
                  }

              let secrets (arc: Arc) =
                  let people = Ties.people arc |> List.map _.Key

                  [ TiesDrafted
                        [ for from in people do
                              for toward in people do
                                  if from <> toward then
                                      { From = from
                                        Kind = LinkKind.Serves
                                        To = toward
                                        Open = false } ] ]

              let! (plain: string list), _ = requests (fun _ -> [])
              let! (withSecrets: string list), (world: World) = requests secrets
              Expect.isGreaterThan world.Ties.Length 1 "the arc has people to tie"
              Expect.isGreaterThan plain.Length 20 "the story asks the model"
              Expect.equal withSecrets plain "every request is the same"
          } ]
