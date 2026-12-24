/// The server's messages sent to the OpenTelemetry viewer (#463), read off the wire: Collector.fs stands in for the
/// Aspire Dashboard.
module RPGGen.Server.Tests.LogTests

open System
open System.Diagnostics
open System.IO
open System.Net
open System.Net.Sockets
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Logging
open RPGGen.Engine
open RPGGen.Server
open RPGGen.Server.Tests.Collector

let private marker = "the smith hid the crown"

/// A page of a story that fails as `run` says, streamed under a request's activity as ASP.NET Core makes one; the
/// trace id of the page's own span.
let private failedPage (run: unit -> Task<Result<unit, string>>) =
    task {
        use request = new Activity("request")
        request.ActivityTraceFlags <- ActivityTraceFlags.Recorded
        request.Start() |> ignore
        let context = DefaultHttpContext()
        context.Response.Body <- new MemoryStream()
        let page = TaskCompletionSource<ActivityTraceId>()

        do!
            Sse.stream context (fun _ ->
                DmScreen.underPage "a-story" 1 None (fun () ->
                    Activity.Current
                    |> Option.ofObj
                    |> Option.iter (fun span -> page.TrySetResult span.TraceId |> ignore)

                    run ()))

        return! page.Task.WaitAsync(TimeSpan.FromSeconds 5.0)
    }

/// A trace id as OTLP carries it: its sixteen bytes.
let private wire (id: ActivityTraceId) = Convert.FromHexString(id.ToHexString()) |> latin

[<Tests>]
let tests =
    testSequenced
    <| testList
        "logs"
        [ testTask "a failed turn sends one record, with the turn's trace id and none of the reason" {
              do!
                  collecting (fun address received ->
                      task {
                          let exporting = Telemetry.export "rpggen-tests" address

                          let! refused =
                              failedPage (fun () -> Task.FromResult(Error $"unreadable: {marker}\nraw: {marker}"))

                          let! thrown = failedPage (fun () -> raise (InvalidDataException marker))
                          exporting.Dispose()
                          let sent = received.Of "Logs"
                          Expect.equal (timesIn sent (wire refused)) 1 "one record for the refused turn"
                          Expect.equal (timesIn sent (wire thrown)) 1 "one record for the turn that threw"
                          Expect.stringContains sent "a page was not written" "what failed"
                          Expect.stringContains sent "InvalidDataException" "the kind of exception"
                          Expect.isFalse (sent.Contains marker) "no text of the story"
                      })
          }

          testTask "a note is whole on the console, and sent without its reason" {
              let console = new StringWriter()
              let before = Console.Error

              do!
                  collecting (fun address received ->
                      task {
                          let exporting = Telemetry.export "rpggen-tests" address
                          Console.SetError(TextWriter.Synchronized console)

                          try
                              Log.write "Pictures" (Log.because "story a-story, page 4: no picture" marker)
                          finally
                              Console.SetError before

                          exporting.Dispose()
                          let sent = received.Of "Logs"
                          Expect.stringContains sent "Pictures: story a-story, page 4: no picture" "sent"
                          Expect.isFalse (sent.Contains marker) "without the reason"
                      })

              Expect.stringContains
                  (string console)
                  $"Pictures: story a-story, page 4: no picture ({marker})"
                  "the console has it all"
          }

          testTask "an exception that ASP.NET Core logs is sent by its type, never its message" {
              do!
                  collecting (fun address received ->
                      task {
                          let factory = LoggerFactory.Create(Telemetry.exportLogs "rpggen-tests" address)

                          factory
                              .CreateLogger("Microsoft.AspNetCore.Server.Kestrel")
                              .LogError(InvalidDataException marker, "Connection {Id}: unhandled", 7)

                          factory.Dispose()
                          let sent = received.Of "Logs"
                          Expect.stringContains sent "Connection 7: unhandled" "the message"
                          Expect.stringContains sent "System.IO.InvalidDataException" "the type"
                          Expect.isFalse (sent.Contains marker) "not the exception's text"
                      })
          }

          testTask "with nothing listening there is no error, no wait and no noise" {
              // A port that was free a moment ago.
              let listener = new TcpListener(IPAddress.Loopback, 0)
              listener.Start()
              let port = (listener.LocalEndpoint :?> IPEndPoint).Port
              listener.Stop()

              let console = new StringWriter()
              let before = Console.Error
              let exporting = Telemetry.export "rpggen-tests" (Uri $"http://127.0.0.1:{port}")
              Console.SetError(TextWriter.Synchronized console)

              try
                  let clock = Stopwatch.StartNew()

                  for number in 1..200 do
                      Log.send LogLevel.Warning $"message {number}"

                  Expect.isLessThan clock.ElapsedMilliseconds 1000L "a message never waits for the viewer"
                  clock.Restart()
                  exporting.Dispose()
                  Expect.isLessThan clock.ElapsedMilliseconds 15000L "nor does the server's stop, for long"
                  printfn $"stop with nothing listening: {clock.ElapsedMilliseconds} ms"
              finally
                  Console.SetError before

              Expect.isFalse ((string console).Contains(string port)) "nothing is said about it"
              Expect.isFalse ((string console).Contains "OpenTelemetry") "nor by the exporter"
          } ]
