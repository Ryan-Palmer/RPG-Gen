/// The music library as the page gets it (#47): the real folder's clips, and nothing else in it.
module RPGGen.Server.Tests.MusicTests

open System.IO
open System.Threading.Tasks
open Expecto
open Giraffe
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open RPGGen.Engine
open RPGGen.Server

let private answer (handler: HttpHandler) =
    task {
        let services = ServiceCollection().AddLogging().AddGiraffe()

        services.AddSingleton<Json.ISerializer>(Json.Serializer(RPGGen.Engine.Json.options)) |> ignore

        let context = DefaultHttpContext(RequestServices = services.BuildServiceProvider())
        use body = new MemoryStream()
        context.Request.Method <- "GET"
        context.Response.Body <- body
        let! _ = handler (fun ctx -> Task.FromResult(Some ctx)) context
        return context.Response.StatusCode, string context.Response.ContentType, body.ToArray()
    }

[<Tests>]
let tests =
    testList
        "Music library served (#47)"
        [ testTask "the folder's clips are listed by mood and served as MP3; other files are not" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              Directory.CreateDirectory folder |> ignore

              try
                  for file in [ "calm-1.mp3"; "calm-2.mp3"; "battle-1.mp3"; "notes.txt"; "loud-1.mp3" ] do
                      File.WriteAllBytes(Path.Combine(folder, file), [| 7uy; 8uy |])

                  let library = Music.Library folder
                  let! _, _, (listed: byte array) = answer (Music.list library)

                  Expect.equal
                      (Json.deserialize<Music.ClipView list>(System.Text.Encoding.UTF8.GetString listed)
                       |> Result.map (List.map _.Url))
                      (Ok [ "/api/music/battle-1.mp3"; "/api/music/calm-1.mp3"; "/api/music/calm-2.mp3" ])
                      "the clips"

                  let! status, kind, bytes = answer (Music.clip library "calm-2.mp3")
                  Expect.equal (status, kind, bytes) (200, "audio/mpeg", [| 7uy; 8uy |]) "a clip"

                  for other in [ "notes.txt"; "loud-1.mp3"; "../calm-1.mp3" ] do
                      let! status, _, _ = answer (Music.clip library other)
                      Expect.equal status 404 other
              finally
                  Directory.Delete(folder, true)
          }

          testTask "a vote changes how well a clip is liked, and only a clip of the library can have one" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              Directory.CreateDirectory folder |> ignore

              try
                  for file in [ "calm-1.mp3"; "calm-2.mp3" ] do
                      File.WriteAllBytes(Path.Combine(folder, file), [| 7uy |])

                  let library = Music.Library folder
                  let! status, _, _ = answer (Music.vote library None RPGGen.Engine.Music.Refreshed "calm-2.mp3")
                  Expect.equal status 200 "counted"

                  // The record beside the clip is not itself listed.
                  let! _, _, (listed: byte array) = answer (Music.list library)

                  match Json.deserialize<Music.ClipView list>(System.Text.Encoding.UTF8.GetString listed) with
                  | Ok [ first; second ] -> Expect.isLessThan second.Liking first.Liking "liked less"
                  | other -> failtest $"{other}"

                  let! status, _, _ = answer (Music.vote library None RPGGen.Engine.Music.Ended "calm-3.mp3")
                  Expect.equal status 404 "no such clip"
              finally
                  Directory.Delete(folder, true)
          }

          testTask "a refresh asks for a new clip of its mood, and a play to the end does not" {
              let folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              Directory.CreateDirectory folder |> ignore
              let asked = System.Collections.Concurrent.ConcurrentQueue()

              let maker =
                  NewMusic.maker
                      (fun mood _ _ ->
                          asked.Enqueue mood
                          Task.FromResult NewMusic.Made)
                      ignore

              try
                  File.WriteAllBytes(Path.Combine(folder, "calm-1.mp3"), [| 7uy |])
                  let vote kind = answer (Music.vote (Music.Library folder) (Some maker) kind "calm-1.mp3")
                  let! _ = vote RPGGen.Engine.Music.Ended
                  do! Task.Delay 50
                  Expect.isEmpty asked "an end"
                  let! _ = vote RPGGen.Engine.Music.Refreshed

                  while asked.IsEmpty do
                      do! Task.Delay 5

                  Expect.equal (List.ofSeq asked) [ RPGGen.Core.MusicMoods.Calm ] "a refresh"
              finally
                  Directory.Delete(folder, true)
          }

          testTask "no folder is an empty library" {
              let missing = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
              let! status, _, (listed: byte array) = answer (Music.list (Music.Library missing))
              Expect.equal (status, System.Text.Encoding.UTF8.GetString listed) (200, "[]") "empty"
          } ]
