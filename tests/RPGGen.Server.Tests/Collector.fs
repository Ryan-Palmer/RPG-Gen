/// A small OTLP collector on a free port: it stands in for the Aspire Dashboard, so what is sent can be read off the wire
/// and nothing reaches the real one (#463).
module RPGGen.Server.Tests.Collector

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Hosting
open Microsoft.AspNetCore.Http
open Microsoft.AspNetCore.Server.Kestrel.Core
open Microsoft.Extensions.Logging

/// The bytes as text, one character for each byte, so words and ids can be looked for.
let latin (bytes: byte array) = Text.Encoding.Latin1.GetString bytes

let timesIn (whole: string) (part: string) = whole.Split(part).Length - 1

/// What the collector had: each call's path and body.
type Received(calls: ConcurrentQueue<string * string>) =
    /// The bodies for one kind ("Logs", "Metrics", "Trace"), as `latin` text.
    member _.Of(kind: string) =
        calls
        |> Seq.filter (fun (path, _) -> path.Contains $"{kind}Service")
        |> Seq.map snd
        |> String.concat ""

/// Run `work` with the address of a collector that answers every OTLP call, and what it has had.
let collecting (work: Uri -> Received -> Task) =
    task {
        let builder = WebApplication.CreateSlimBuilder()
        builder.Logging.ClearProviders() |> ignore

        builder.WebHost.ConfigureKestrel(fun options ->
            options.Listen(IPAddress.Loopback, 0, (fun listen -> listen.Protocols <- HttpProtocols.Http2)))
        |> ignore

        use app = builder.Build()
        let calls = ConcurrentQueue<string * string>()

        let answer (context: HttpContext) =
            task {
                use body = new MemoryStream()
                do! context.Request.Body.CopyToAsync body

                calls.Enqueue(string context.Request.Path, latin (body.ToArray()))

                context.Response.ContentType <- "application/grpc"
                context.Response.DeclareTrailer "grpc-status"
                // An empty message, and "done well".
                do! context.Response.Body.WriteAsync(ReadOnlyMemory(Array.zeroCreate<byte> 5))
                context.Response.AppendTrailer("grpc-status", "0")
            }

        app.Run(RequestDelegate(fun context -> answer context))

        do! app.StartAsync()
        do! work (Uri(Seq.head app.Urls)) (Received calls)
        do! app.StopAsync()
    }
