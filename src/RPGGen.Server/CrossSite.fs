/// Requests that change a story are refused when another site sends them (#305): a page open in the same browser can
/// reach 127.0.0.1. One check, ahead of every route and WebSocket.
module RPGGen.Server.CrossSite

open System
open System.Net
open System.Threading.Tasks
open Giraffe
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http

let private header (request: HttpRequest) (name: string) =
    match request.Headers[name].ToString() with
    | "" -> None
    | value -> Some value

/// `localhost` or an address, never a name: a site can point its own name at 127.0.0.1 (DNS rebinding), and its
/// requests then carry an Origin that matches their Host.
let private addressedDirectly (host: HostString) =
    host.Host = "localhost" || fst (IPAddress.TryParse(host.Host.Trim('[', ']')))

/// Whether `request` is another site's and may change something. Reading is left alone: a browser keeps one site from
/// reading another's answers. A WebSocket counts as changing, since no such rule covers it. A request with neither
/// header is no browser's (a script, a test), and passes.
let refuses (request: HttpRequest) (isSocket: bool) : bool =
    let reads =
        HttpMethods.IsGet request.Method
        || HttpMethods.IsHead request.Method
        || HttpMethods.IsOptions request.Method

    if reads && not isSocket then
        false
    else
        match header request "Origin", header request "Sec-Fetch-Site" with
        | None, None -> false
        | origin, site ->
            // "none" is the reader's own doing (an address typed); "same-site" is another port, so another app.
            let elsewhere = site |> Option.exists (fun site -> site <> "same-origin" && site <> "none")
            let own = $"{request.Scheme}://{request.Host.Value}"

            let otherOrigin =
                origin
                |> Option.exists (fun origin -> not (String.Equals(origin, own, StringComparison.OrdinalIgnoreCase)))

            elsewhere || otherOrigin || not (addressedDirectly request.Host)

/// The check as middleware: put it after UseWebSockets (it asks whether a request is one) and ahead of the routes.
let guard (app: IApplicationBuilder) =
    app.Use(
        Func<HttpContext, RequestDelegate, Task>(fun ctx next ->
            if refuses ctx.Request ctx.WebSockets.IsWebSocketRequest then
                Replies.problem
                    403
                    "this request came from another site, or did not use an address of this computer"
                    (fun ctx -> Task.FromResult(Some ctx))
                    ctx
                :> Task
            else
                next.Invoke ctx)
    )
