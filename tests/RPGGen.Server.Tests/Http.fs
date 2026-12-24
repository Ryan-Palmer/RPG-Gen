/// A route's handler called without a server: a request in memory, and what it was answered.
module RPGGen.Server.Tests.Http

open System.IO
open System.Text
open System.Threading.Tasks
open Giraffe
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection

/// The JSON serializer the server registers, so BindJsonAsync works as it does in the app.
let private services =
    ServiceCollection()
        .AddGiraffe()
        .AddSingleton<Json.ISerializer>(Json.Serializer(RPGGen.Engine.Json.options))
        .BuildServiceProvider()

let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)

/// A request with a JSON body, answered into memory.
let request (method: string) (body: string) : HttpContext =
    let context = DefaultHttpContext()
    context.RequestServices <- services
    context.Request.Method <- method
    context.Request.ContentType <- "application/json"
    context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes body)
    context.Response.Body <- new MemoryStream()
    context

/// What has been answered so far (a stream may still be writing).
let answer (context: HttpContext) = Encoding.UTF8.GetString((context.Response.Body :?> MemoryStream).ToArray())

/// Call `handler`: the status and the reply's text.
let send (handler: HttpHandler) (method: string) (body: string) : Task<int * string> =
    task {
        let context = request method body
        let! _ = handler finish context
        return context.Response.StatusCode, answer context
    }
