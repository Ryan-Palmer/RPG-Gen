/// The cassette itself: keys that ignore line endings (#90), resampled replies kept apart (#92).
module RPGGen.Engine.Tests.CassetteTests

open System
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading.Tasks
open Expecto
open RPGGen.Engine

let chatUrl = "http://127.0.0.1:1234/v1/chat/completions"

let compass = Path.Combine(AppContext.BaseDirectory, "cassettes", "compass")

/// A chat request body as System.Text.Json writes it, the prompt's line breaks given as `newline`.
let body (newline: string) =
    let escaped = newline.Replace("\r", @"\r").Replace("\n", @"\n")
    $"""{{"messages":[{{"role":"system","content":"First line.{escaped}Second line."}}],"temperature":0}}"""

/// A model that answers the same request differently each time: reply 1, reply 2, ...
type Resampler() =
    inherit HttpMessageHandler()
    let mutable replies = 0 // a test fake's counter

    member _.Replies = replies

    override _.SendAsync(_, _) =
        replies <- replies + 1

        Task.FromResult(
            new HttpResponseMessage(
                HttpStatusCode.OK,
                Content = new StringContent($"reply {replies}", Encoding.UTF8, "application/json")
            )
        )

/// Sends `body` to the cassette `times` times, one after another, and returns the replies.
let sendAll (handler: HttpMessageHandler) (body: string) (times: int) =
    task {
        use http = new HttpClient(handler)

        return!
            List.init times id
            |> List.map (fun _ ->
                fun () ->
                    task {
                        use content = new StringContent(body, Encoding.UTF8, "application/json")
                        let! response = http.PostAsync(chatUrl, content)
                        return! response.Content.ReadAsStringAsync()
                    })
            |> List.fold
                (fun (sent: Task<string list>) send ->
                    task {
                        let! earlier = sent
                        let! reply = send ()
                        return earlier @ [ reply ]
                    })
                (Task.FromResult [])
    }

let tempFolder () = Path.Combine(Path.GetTempPath(), "rpggen-cassette-" + Guid.NewGuid().ToString("N"))

[<Tests>]
let tests =
    testList
        "cassette"
        [ test "a request keys the same with CRLF or LF line endings" {
              Expect.equal (Cassette.key chatUrl (body "\r\n")) (Cassette.key chatUrl (body "\n")) "escaped CRLF vs LF"
              Expect.equal (Cassette.key chatUrl "a\r\nb") (Cassette.key chatUrl "a\nb") "raw CRLF vs LF"

              Expect.notEqual
                  (Cassette.key chatUrl (body "\n"))
                  (Cassette.key chatUrl (body " "))
                  "a different body keys differently"
          }

          test "a request keys by its endpoint as well as its body (#153)" {
              let embeddings = "http://127.0.0.1:1234/v1/embeddings"

              Expect.notEqual
                  (Cassette.key chatUrl (body "\n"))
                  (Cassette.key embeddings (body "\n"))
                  "the endpoint counts"

              Expect.equal
                  (Cassette.key chatUrl (body "\n"))
                  (Cassette.key "http://localhost:9999/v1/chat/completions" (body "\n"))
                  "the host and port do not"
          }

          testTask "the same body sent to two endpoints replays each one's own reply (#153)" {
              let folder = tempFolder ()

              let model =
                  { new HttpMessageHandler() with
                      member _.SendAsync(request, _) =
                          Task.FromResult(
                              new HttpResponseMessage(
                                  HttpStatusCode.OK,
                                  Content =
                                      new StringContent(
                                          $"from {Cassette.endpointOf (string request.RequestUri)}",
                                          Encoding.UTF8,
                                          "application/json"
                                      )
                              )
                          ) }

              let send (http: HttpClient) (url: string) =
                  task {
                      use content = new StringContent(body "\n", Encoding.UTF8, "application/json")
                      let! response = http.PostAsync(url, content)
                      return! response.Content.ReadAsStringAsync()
                  }

              let recorder = new HttpClient(new Cassette.Handler(Cassette.Record folder, model))
              let! chatRecorded = send recorder chatUrl
              let! embedRecorded = send recorder "http://127.0.0.1:1234/v1/embeddings"
              Expect.equal [ chatRecorded; embedRecorded ] [ "from /v1/chat/completions"; "from /v1/embeddings" ] "live"
              Expect.equal (Directory.GetFiles folder).Length 2 "one file per endpoint"

              let replayer = new HttpClient(new Cassette.Handler(Cassette.Replay folder))
              let! chatReplayed = send replayer chatUrl
              let! embedReplayed = send replayer "http://127.0.0.1:1234/v1/embeddings"
              Expect.equal chatReplayed chatRecorded "chat"
              Expect.equal embedReplayed embedRecorded "embeddings"
              Directory.Delete(folder, true)
          }

          test "every compass entry is named by the key of its request" {
              let files = Directory.GetFiles(compass, "*.json")
              Expect.isNonEmpty files "the cassette is copied to the output"

              for path in files do
                  let entry = Expect.wantOk (Json.deserialize<Cassette.Entry>(File.ReadAllText path)) path
                  let name = Path.GetFileName path

                  Expect.equal
                      name
                      (Cassette.fileName (Cassette.key entry.Url entry.Request) (Cassette.indexOf name))
                      path
          }

          testTask "a resample's replies are recorded apart and replayed in order" {
              let folder = tempFolder ()
              let model = new Resampler()
              let! recordedReplies = sendAll (new Cassette.Handler(Cassette.Record folder, model)) (body "\r\n") 2
              Expect.equal recordedReplies [ "reply 1"; "reply 2" ] "the model resampled"

              let requestKey = Cassette.key chatUrl (body "\r\n")

              Expect.equal
                  (Directory.GetFiles folder |> Array.map Path.GetFileName |> Array.sort |> List.ofArray)
                  [ Cassette.fileName requestKey 1; Cassette.fileName requestKey 0 ] // "<key>-2.json" sorts first
                  "one file per reply"

              // Replayed with LF line endings, as on Linux; a third sending repeats the last reply.
              let! replayed = sendAll (new Cassette.Handler(Cassette.Replay folder)) (body "\n") 3
              Expect.equal replayed [ "reply 1"; "reply 2"; "reply 2" ] "in order, then the last again"
              Expect.equal model.Replies 2 "replay never reaches the model"
              Directory.Delete(folder, true)
          }

          testTask "a cassette with one reply per request answers every resample with it" {
              let folder = tempFolder ()
              let! _ = sendAll (new Cassette.Handler(Cassette.Record folder, new Resampler())) (body "\n") 1
              let! replayed = sendAll (new Cassette.Handler(Cassette.Replay folder)) (body "\n") 2
              Expect.equal replayed [ "reply 1"; "reply 1" ] "as before #92"
              Directory.Delete(folder, true)
          }

          test "rekey keeps a reply's sending index" {
              let folder = tempFolder ()
              Directory.CreateDirectory folder |> ignore

              let entry reply =
                  Json.serialize
                      { Cassette.Url = chatUrl
                        Cassette.Request = body "\r\n"
                        Cassette.Status = 200
                        Cassette.ContentType = "application/json"
                        Cassette.Response = reply }

              File.WriteAllText(Path.Combine(folder, "old.json"), entry "first")
              File.WriteAllText(Path.Combine(folder, "old-2.json"), entry "second")
              let renames = Expect.wantOk (Cassette.rekey folder) "rekeyed"
              Expect.equal renames.Length 2 "both renamed"
              let requestKey = Cassette.key chatUrl (body "\n")

              for index, reply in [ 0, "first"; 1, "second" ] do
                  let text = File.ReadAllText(Path.Combine(folder, Cassette.fileName requestKey index))
                  Expect.stringContains text reply $"sending {index}"

              Directory.Delete(folder, true)
          }

          test "a file name gives back its sending index" {
              for index in [ 0; 1; 5 ] do
                  Expect.equal (Cassette.indexOf (Cassette.fileName "0123abcd" index)) index $"index {index}"
          } ]
