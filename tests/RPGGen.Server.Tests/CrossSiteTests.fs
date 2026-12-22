/// Which requests are refused as another site's (#305).
module RPGGen.Server.Tests.CrossSiteTests

open Expecto
open Microsoft.AspNetCore.Http
open RPGGen.Server

let private request (verb: string) (host: string) (headers: (string * string) list) =
    let context = DefaultHttpContext()
    context.Request.Method <- verb
    context.Request.Scheme <- "http"
    context.Request.Host <- HostString host

    for name, value in headers do
        context.Request.Headers[name] <- value

    context.Request

let private here = "127.0.0.1:5080"
let private fromHere = [ "Origin", "http://127.0.0.1:5080"; "Sec-Fetch-Site", "same-origin" ]
let private fromElsewhere = [ "Origin", "https://example.com"; "Sec-Fetch-Site", "cross-site" ]

[<Tests>]
let tests =
    testList
        "requests from another site (#305)"
        [ test "the book's own changes pass, on 127.0.0.1, localhost and [::1], on any port" {
              for host in [ here; "localhost:5081"; "[::1]:5080"; "192.168.1.20:5080" ] do
                  for verb in [ "POST"; "PUT"; "DELETE" ] do
                      let headers = [ "Origin", $"http://{host}"; "Sec-Fetch-Site", "same-origin" ]
                      Expect.isFalse (CrossSite.refuses (request verb host headers) false) $"{verb} {host}"

              Expect.isFalse (CrossSite.refuses (request "GET" here fromHere) true) "its WebSocket"
          }

          test "a script with no Origin passes" {
              Expect.isFalse (CrossSite.refuses (request "POST" here []) false) "a change"
              Expect.isFalse (CrossSite.refuses (request "GET" here []) true) "a WebSocket"
          }

          test "another site's changes and WebSockets are refused" {
              for headers in
                  [ fromElsewhere
                    [ "Origin", "https://example.com" ]
                    [ "Sec-Fetch-Site", "cross-site" ]
                    [ "Origin", "null" ] // a sandboxed frame or a file
                    [ "Origin", "http://127.0.0.1:3000"; "Sec-Fetch-Site", "same-site" ] // another app on this computer
                    [ "Origin", "http://localhost:5080" ] ] do
                  Expect.isTrue (CrossSite.refuses (request "POST" here headers) false) $"%A{headers}"
                  Expect.isTrue (CrossSite.refuses (request "GET" here headers) true) $"socket %A{headers}"
          }

          test "a name pointed at this computer is refused, though its Origin matches" {
              let headers = [ "Origin", "http://example.com:5080"; "Sec-Fetch-Site", "same-origin" ]
              Expect.isTrue (CrossSite.refuses (request "POST" "example.com:5080" headers) false) "rebinding"
          }

          test "reading is left alone" {
              for verb in [ "GET"; "HEAD"; "OPTIONS" ] do
                  Expect.isFalse (CrossSite.refuses (request verb here fromElsewhere) false) verb
          } ]
