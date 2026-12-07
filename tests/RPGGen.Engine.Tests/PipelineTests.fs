/// Whole turns replayed from a recorded cassette: no GPU, same answers every time. If a prompt or schema
/// changes, the requests change and the replay misses; re-record with
///   dotnet run --project src/RPGGen.Eval -- play --record tests/RPGGen.Engine.Tests/cassettes/compass
module RPGGen.Engine.Tests.PipelineTests

open System
open System.IO
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let cassette = Path.Combine(AppContext.BaseDirectory, "cassettes", "compass")

let header: StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = "replay"
      Title = "replay"
      Seed = 42UL
      Created = DateTimeOffset.UnixEpoch }

let playAll () : Threading.Tasks.Task<Page list * Pipeline.TurnEvent list> =
    task {
        use http = Cassette.httpClient (Cassette.Replay cassette)
        let engine = Pipeline.create http Llm.defaults
        let ct = CancellationToken.None
        let events = ResizeArray<Pipeline.TurnEvent>()

        match! Pipeline.opening engine Samples.compass events.Add ct with
        | Error e -> return failwith e
        | Ok p0 ->
            let mutable pages = [ p0 ]

            for input in Samples.smokeScript do
                match! Pipeline.turn engine header pages input events.Add ct with
                | Ok p -> pages <- pages @ [ p ]
                | Error e -> failwith e

            return pages, List.ofSeq events
    }

[<Tests>]
let tests =
    testList
        "pipeline (cassette)"
        [ testTask "the recorded story replays page for page" {
              let! (pages: Page list), events = playAll ()
              Expect.equal pages.Length 6 "opening + 5 turns"
              Expect.isTrue (pages |> List.forall (fun p -> p.Narration.Length > 200)) "every page is narrated"
              Expect.isTrue (pages |> List.skip 1 |> List.forall (fun p -> not p.Actions.IsEmpty)) "every turn has actions"

              let rolled =
                  pages
                  |> List.collect _.Rolls
                  |> List.filter (function
                      | Checked _ -> true
                      | _ -> false)

              Expect.isGreaterThanOrEqual rolled.Length 4 "the interpreter asks for rolls"
              Expect.exists events (function Pipeline.NarrationDelta _ -> true | _ -> false) "narration streams"
          }

          testTask "the world after replay satisfies the invariants" {
              let! pages, _ = playAll ()
              let w = Evolve.ofPages pages
              Expect.equal w.Party.Length 2 ""

              for id in w.Party do
                  Expect.equal w.Characters[id].Location w.PartyLocation "the party is together"

              for c in w.Characters.Values do
                  Expect.isTrue (c.Hp.Current >= 0 && c.Hp.Current <= c.Hp.Max) $"{c.Name} HP"
          }

          testTask "pages round-trip through the store" {
              let! pages, _ = playAll ()
              let root = Path.Combine(Path.GetTempPath(), "rpggen-store-" + Guid.NewGuid().ToString("N"))
              let store = Store.Store root
              store.Create header

              for p in pages do
                  store.Append(header.Id, p)

              match store.Load header.Id with
              | Ok story ->
                  Expect.equal story.Pages pages "same pages"
                  Expect.equal story.World (Evolve.ofPages pages) "same world"
                  Expect.isOk (store.TearOut header.Id) "tear out the last page"

                  match store.Load header.Id with
                  | Ok s2 -> Expect.equal s2.Pages (List.take 5 pages) "one fewer"
                  | Error e -> failtest e
              | Error e -> failtest e

              Directory.Delete(root, true)
          } ]
