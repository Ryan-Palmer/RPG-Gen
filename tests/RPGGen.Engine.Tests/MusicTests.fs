/// The music library's clips and workflow (#47), without ComfyUI.
module RPGGen.Engine.Tests.MusicTests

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

[<Tests>]
let tests =
    testList
        "Music library (#47)"
        [ test "the committed workflow is the graph the command sends" {
              let root = RepoRoot.find (DirectoryInfo(Directory.GetCurrentDirectory()))
              let committed = File.ReadAllText(Path.Combine(root, "comfy", "workflows", "ace-step-v1-music.json"))
              Expect.equal (committed.Trim()) (Comfy.toApi (Music.graph clip)) "run: RPGGen.Eval music graph"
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

              let fake =
                  new FakeComfy(fun (request: Seen) _ ->
                      match request.Path with
                      | "/prompt" -> 200, Encoding.UTF8.GetBytes """{"prompt_id":"p"}"""
                      | "/view" -> 200, [| 1uy; 2uy |]
                      | path -> 200, Encoding.UTF8.GetBytes(finished (path.Substring "/history/".Length)))

              try
                  let client = Comfy.client (new HttpClient(fake)) Comfy.defaults
                  let! made = Music.make client (fun _ -> Task.FromResult(Ok 21000)) folder clip CancellationToken.None
                  let made: Music.Made = Expect.wantOk made "made"
                  Expect.equal made.PeakMiB 21000 "peak"
                  Expect.equal (File.ReadAllBytes(Path.Combine(folder, "calm-1.mp3"))) [| 1uy; 2uy |] "saved"
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
          } ]
