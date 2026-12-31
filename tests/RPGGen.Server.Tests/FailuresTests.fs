/// What the reader is told when something fails (#78): a short sentence, never a model's raw reply or an
/// exception's text (which can name absolute paths). The whole text goes to the server log instead.
module RPGGen.Server.Tests.FailuresTests

open System
open System.IO
open System.Net.Http
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open RPGGen.Core
open RPGGen.Server

/// The SSE text of a stream whose run ends with `run`'s outcome (or exception).
let private streamed (run: unit -> Task<Result<Page, string>>) =
    task {
        let context = DefaultHttpContext()
        let body = new MemoryStream()
        context.Response.Body <- body
        do! Sse.stream context (fun _ -> run ())
        return Text.Encoding.UTF8.GetString(body.ToArray())
    }

/// The one Failed event's message.
let private failedMessage (text: string) =
    let data = text.Split('\n') |> Array.find (fun line -> line.StartsWith "data: {\"Failed\"")
    use document = Text.Json.JsonDocument.Parse(data.Substring 6)
    document.RootElement.GetProperty("Failed").GetProperty("error").GetString() |> string

let private secretPath = @"C:\Users\someone\stories\secret\story.json"

[<Tests>]
let tests =
    testList
        "failures"
        [ testTask "an engine error: the reader gets its first line, not the raw reply after it" {
              let error =
                  $"the resolver's answer could not be read\nJSON: unexpected end\n{{\"Beat\": \"{secretPath}\""

              let! text = streamed (fun () -> Task.FromResult(Error error))
              Expect.equal (failedMessage text) "the resolver's answer could not be read" "the first line only"
              Expect.isFalse (text.Contains "someone") "no raw reply"
          }

          testTask "an exception: a fixed sentence, never its message" {
              let! text = streamed (fun () -> raise (FileNotFoundException($"Could not find file '{secretPath}'")))

              Expect.equal
                  (failedMessage text)
                  "something went wrong in the storybook (its log has the details)"
                  "fixed"

              Expect.isFalse (text.Contains "someone") "no path"
          }

          testTask "the model server not answering says so, without the address or message" {
              let! text =
                  streamed (fun () ->
                      raise (
                          InvalidOperationException("wrapped", HttpRequestException $"No connection ({secretPath})")
                      ))

              Expect.equal
                  (failedMessage text)
                  "the storyteller's model did not answer: see that LM Studio is running with its model loaded"
                  "named, briefly, with what helps"

              Expect.isFalse (text.Contains "someone") "no message"
          }

          testTask "a model that breaks off, answers with an error or never answers is named too (#594)" {
              let broken =
                  AggregateException(HttpIOException(HttpRequestError.ResponseEnded, $"ended ({secretPath})"))

              let tooLong = TaskCanceledException $"The operation was cancelled ({secretPath})"

              for error, words in [ (broken :> exn), "did not answer"; tooLong, "took too long to answer" ] do
                  let! text = streamed (fun () -> raise error)
                  Expect.stringContains (failedMessage text) $"the storyteller's model {words}: see that" words
                  Expect.isFalse (text.Contains "someone") "no message"
          }

          test "a long first line is clipped" {
              let message = Failures.readerPart (String('x', 500) + "\nmore")
              Expect.equal message.Length Failures.longest "clipped"
              Expect.isTrue (message.EndsWith "…") "marked as clipped"
          } ]

[<Tests>]
let beginnings =
    testList
        "failures (new story)"
        [ test "an unreadable new-story request names no parser detail (#78)" {
              let tales: Backend.Tale list = []
              let reasons = Expect.wantError (Program.beginningOf tales "{\"World\": {\"Title\": 3}") "unreadable"
              Expect.equal reasons [ "the request could not be read (unreadable JSON)" ] "one short reason"
          } ]
