/// The music library's clips and workflow (#47), without ComfyUI.
module RPGGen.Engine.Tests.MusicTests

open System.Collections.Concurrent
open System.IO
open System.Text
open System.Threading
open System.Threading.Tasks
open System.Net.Http
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.ComfyTests

let private clip: Music.Clip =
    { Mood = MusicMoods.Calm
      Take = 1
      Seconds = 60 }

let private finished (id: string) =
    """{"ID":{"outputs":{"10":{"audio":[{"filename":"rpggen-music_00001_.mp3","subfolder":"","type":"output"}]}},"status":{"status_str":"success","completed":true,"messages":[]}}}"""
        .Replace("ID", id)

let private finishes (request: Seen) (_: Seen list) =
    match request.Path with
    | "/prompt" -> 200, Encoding.UTF8.GetBytes """{"prompt_id":"p"}"""
    | "/view" -> 200, [| 1uy; 2uy |]
    | path -> 200, Encoding.UTF8.GetBytes(finished (path.Substring "/history/".Length))

let private neverFinishes (request: Seen) (_: Seen list) =
    match request.Path with
    | "/prompt" -> 200, Encoding.UTF8.GetBytes """{"prompt_id":"p"}"""
    | _ -> 200, Encoding.UTF8.GetBytes "{}"

/// The card's memory: `first` before the clip is queued, `later` on every reading after.
let private readings (first: Result<int, string>) (later: Result<int, string>) =
    let waiting = ConcurrentQueue [ first ]

    fun (_: CancellationToken) ->
        match waiting.TryDequeue() with
        | true, reading -> Task.FromResult reading
        | _ -> Task.FromResult later

[<Tests>]
let tests =
    testList
        "Music library (#47)"
        [ test "the committed workflow is the graph the command sends" {
              let root = RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory()))
              let committed = File.ReadAllText(Path.Combine(root, "comfy", "workflows", "ace-step-v1-music.json"))
              Expect.equal (committed.Trim()) (Comfy.toApi (Music.graph clip)) "run: RPGGen.Eval music graph"
          }

          test "XL is asked for two takes of each mood with other words, tempo and key" {
              for mood in MusicMoods.all do
                  match MusicXl.scores mood with
                  | [ one; two ] ->
                      Expect.notEqual one.Words two.Words "words"
                      Expect.notEqual one.Bpm two.Bpm "tempo"
                      Expect.notEqual one.Key two.Key "key"
                      let sent = Comfy.toApi (MusicXl.graph one 7UL 60)
                      Expect.stringContains sent $"\"bpm\":{one.Bpm}" "tempo has its own input"
                      Expect.stringContains sent "\"generate_audio_codes\":true" "a JSON flag"
                  | other -> failtest $"{other.Length} takes"
          }

          test "file names give back their mood, and nothing else does" {
              for mood in MusicMoods.all do
                  Expect.equal (Music.moodOf (Music.fileName { clip with Mood = mood; Take = 12 })) (Some mood) "mood"

              for other in [ "calm.mp3"; "loud-1.mp3"; "../calm-1.mp3"; "calm-1.mp3.part"; "calm-1.wav" ] do
                  Expect.isNone (Music.moodOf other) other
          }

          test "every clip has its own seed" {
              let seeds =
                  [ for mood in MusicMoods.all do
                        for take in 1..9 -> Music.seed { clip with Mood = mood; Take = take } ]

              Expect.equal (List.distinct seeds).Length seeds.Length "distinct"
          }

          testTask "a clip is fetched from its audio output, saved, and its peak memory kept" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())

              let file = Path.Combine(folder, "calm-1.mp3")
              let fake = new FakeComfy(finishes)

              try
                  let client = Comfy.client (new HttpClient(fake)) Comfy.defaults

                  let! made =
                      Music.make
                          client
                          (fun _ -> Task.FromResult(Ok 21000))
                          30500
                          file
                          (Music.graph clip)
                          CancellationToken.None

                  let made: Music.Made = Expect.wantOk made "made"
                  Expect.equal made.PeakMiB 21000 "peak"
                  Expect.equal (File.ReadAllBytes file) [| 1uy; 2uy |] "saved"
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
          }

          testTask "a bad reading while a clip is made interrupts it, and nothing is saved" {
              let cases =
                  [ Ok 31000, "dropped at 31000 MiB, over 30500"
                    Error "the driver hung", "dropped: no GPU memory reading (the driver hung)" ]

              for bad, expected in cases do
                  let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
                  let fake = new FakeComfy(neverFinishes)
                  let client = Comfy.client (new HttpClient(fake)) Comfy.defaults

                  let! made =
                      Music.make
                          client
                          (readings (Ok 21000) bad)
                          30500
                          (Path.Combine(folder, "a.mp3"))
                          (Music.graph clip)
                          CancellationToken.None

                  Expect.equal made (Error expected) "dropped"
                  Expect.isFalse (Directory.Exists folder) "nothing saved"
                  let paths = fake.Seen |> List.map _.Path
                  Expect.contains paths "/prompt" "queued"
                  Expect.contains paths "/interrupt" "interrupted"
          }

          testTask "a clip that finishes over the limit is an error too" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              let client = Comfy.client (new HttpClient(new FakeComfy(finishes))) Comfy.defaults

              let! made =
                  Music.make
                      client
                      (readings (Ok 21000) (Ok 31000))
                      30500
                      (Path.Combine(folder, "a.mp3"))
                      (Music.graph clip)
                      CancellationToken.None

              Expect.equal made (Error "dropped at 31000 MiB, over 30500") "dropped"
              Expect.isFalse (Directory.Exists folder) "nothing saved"
          }

          testTask "nothing is queued when the first reading is bad" {
              let fake = new FakeComfy(finishes)
              let client = Comfy.client (new HttpClient(fake)) Comfy.defaults

              let! made =
                  Music.make
                      client
                      (readings (Ok 31000) (Ok 0))
                      30500
                      "unused"
                      (Music.graph clip)
                      CancellationToken.None

              Expect.isError made "refused"
              Expect.isEmpty fake.Seen "no request"
          } ]
