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

let private clip = Music.clip MusicMoods.Calm 1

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

          test "file names give back their mood and take, and nothing else does" {
              for mood in MusicMoods.all do
                  Expect.equal
                      (Music.takeOf (Music.fileName { clip with Mood = mood; Take = 12 }))
                      (Some(mood, 12))
                      "mood and take"

              for other in [ "calm.mp3"; "loud-1.mp3"; "../calm-1.mp3"; "calm-1.mp3.part"; "calm-1.wav" ] do
                  Expect.isNone (Music.takeOf other) other
          }

          test "every clip has its own seed" {
              let seeds =
                  [ for mood in MusicMoods.all do
                        for take in 1..9 -> Music.seed mood take ]

              Expect.equal (List.distinct seeds).Length seeds.Length "distinct"
          }

          test "a refresh lowers a clip more than playing to its end raises it, and never to nothing" {
              let liking ended refreshed =
                  Music.liking
                      { Mood = clip.Mood
                        Words = ""
                        Seed = 0UL
                        Ended = ended
                        Refreshed = refreshed }

              Expect.equal (liking 0 0) Music.unheard "no votes"
              Expect.isGreaterThan (liking 1 0) (liking 0 0) "an end raises it"
              Expect.isLessThan (liking 3 1) (liking 0 0) "one refresh outweighs three ends"
              Expect.isLessThan (liking 400 1) (0.85 * liking 400 0) "one refresh is felt after many ends"
              Expect.isLessThan (liking 400 2) (liking 1 0) "two put a clip often played below a new one"
              Expect.isGreaterThan (liking 0 1000) 0.0 "never silenced"
          }

          test "votes are kept beside the clip with what it was made from" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              let kept = Path.Combine(folder, "calm-1.json")

              try
                  Music.keepNew folder "calm-1.mp3" "other words" |> ignore
                  Expect.isTrue (File.Exists kept) "a new clip's record"
                  Music.vote folder "calm-1.mp3" Music.Refreshed |> ignore
                  let last = Music.vote folder "calm-1.mp3" Music.Ended
                  let read = Music.recordOf folder "calm-1.mp3"

                  Expect.equal
                      read
                      (Ok
                          { Mood = MusicMoods.Calm
                            Words = "other words"
                            Seed = Music.seed MusicMoods.Calm 1
                            Ended = 1
                            Refreshed = 1 })
                      "the record"

                  Expect.equal last read "the answer is what was kept"

                  File.WriteAllText(kept, "not a record")

                  Expect.equal
                      (Music.vote folder "calm-1.mp3" Music.Ended)
                      (Error "the clip's record cannot be read")
                      "a record that does not read, in plain words"

                  Expect.equal (File.ReadAllText kept) "not a record" "left alone"
                  Expect.isError (Music.vote folder "../calm-1.mp3" Music.Ended) "no clip"
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
          }

          test "a clip drawn again starts afresh, whatever its old record said; the sound test's clips have none" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())

              let old: Music.ClipRecord =
                  { Mood = MusicMoods.Calm
                    Words = "another model's words"
                    Seed = 1UL
                    Ended = 3
                    Refreshed = 5 }

              try
                  Store.writeWhole (Path.Combine(folder, "calm-1.json")) (Encoding.UTF8.GetBytes(Json.serialize old))
                  Expect.equal (Music.recordOf folder "calm-1.mp3") (Ok old) "the old record"
                  Expect.isOk (Music.keepNew folder "calm-1.mp3" clip.Words) "kept"

                  Expect.equal
                      (Music.recordOf folder "calm-1.mp3")
                      (Ok
                          { Mood = MusicMoods.Calm
                            Words = Music.tags MusicMoods.Calm
                            Seed = Music.seed MusicMoods.Calm 1
                            Ended = 0
                            Refreshed = 0 })
                      "a fresh one"

                  Expect.isOk (Music.keepNew folder "calm-1-half.flac" clip.Words) "no error"
                  Expect.equal (Directory.GetFiles folder).Length 1 "and no record"
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
          }

          test "a mood has 75 mixes of words, each with its own instruments, and none names a singer" {
              for mood in MusicMoods.all do
                  let mixes = Music.mixes mood
                  Expect.equal (List.distinct mixes).Length 75 $"{mood}"

                  for mix in mixes do
                      let instruments = (mix.Split ", " |> Array.rev)[1..2]

                      Expect.isFalse
                          ((Array.last (instruments[0].Split ' ')) = Array.last (instruments[1].Split ' '))
                          $"two instruments: {mix}"
          }

          test "a new clip's number and words are its own, and a clip turned down keeps its number for ever" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              Directory.CreateDirectory folder |> ignore
              let mixes = Music.mixes MusicMoods.Calm
              let calm () = Music.nextClip folder MusicMoods.Calm

              try
                  Expect.equal (calm ()).Take 1 "the first"
                  File.WriteAllBytes(Path.Combine(folder, "calm-2.mp3"), [| 1uy |])
                  File.WriteAllBytes(Path.Combine(folder, "battle-9.mp3"), [| 1uy |])
                  Expect.isFalse (Music.turnedDown folder "calm-2.mp3") "a sound with no record"

                  // Takes 3 on have had every mix but the last; the sound of none is left.
                  for index, words in List.indexed (List.take 74 mixes) do
                      Expect.isOk (Music.keepNew folder $"calm-{index + 3}.mp3" words) "kept"

                  Expect.isTrue (Music.turnedDown folder "calm-3.mp3") "a record with no sound"
                  let next = calm ()
                  Expect.equal (next.Take, next.Words) (77, List.last mixes) "after the highest, with the unused mix"
                  Expect.isOk (Music.keepNew folder "calm-77.mp3" next.Words) "kept"
                  Expect.contains mixes (calm ()).Words "all used: any of them"
              finally
                  Directory.Delete(folder, true)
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
