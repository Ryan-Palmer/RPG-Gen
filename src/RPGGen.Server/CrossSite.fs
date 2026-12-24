/// Requests that another site sends are refused (#305, #460): a page open in the same browser can reach 127.0.0.1, where
/// a read may start a model call. One check, ahead of every file, route and WebSocket.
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
/// requests are then the book's own to the browser. A read of that kind carries neither header below, only the Host.
let private addressedDirectly (host: HostString) =
    host.Host = "localhost" || fst (IPAddress.TryParse(host.Host.Trim('[', ']')))

/// A link followed to the book from elsewhere: the whole window goes there, not a frame, and not to a route of the API.
let private opensBook (request: HttpRequest) =
    HttpMethods.IsGet request.Method
    && header request "Sec-Fetch-Mode" = Some "navigate"
    && header request "Sec-Fetch-Dest" = Some "document"
    && not (request.Path.StartsWithSegments(PathString "/api"))

/// Whether `request` is another site's, or was sent to a name. One with neither header is a script's or a test's, and
/// passes when it is sent to an address.
let refuses (request: HttpRequest) : bool =
    // "none" is the reader's own doing (an address typed); "same-site" is another port, so another app.
    let elsewhere =
        header request "Sec-Fetch-Site"
        |> Option.exists (fun site -> site <> "same-origin" && site <> "none")

    let own = $"{request.Scheme}://{request.Host.Value}"

    let otherOrigin =
        header request "Origin"
        |> Option.exists (fun origin -> not (String.Equals(origin, own, StringComparison.OrdinalIgnoreCase)))

    not (addressedDirectly request.Host) || ((elsewhere || otherOrigin) && not (opensBook request))

/// The check as middleware: put it ahead of the files and the routes.
let guard (app: IApplicationBuilder) =
    app.Use(
        Func<HttpContext, RequestDelegate, Task>(fun ctx next ->
            if refuses ctx.Request then
                Replies.problem
                    403
                    "this request came from another site, or did not use an address of this computer"
                    (fun ctx -> Task.FromResult(Some ctx))
                    ctx
                :> Task
            else
                next.Invoke ctx)
    )
