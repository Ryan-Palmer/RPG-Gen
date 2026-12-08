/// Record and replay model traffic at the HTTP layer, so pipeline tests run without a GPU and give the same
/// answers every time. A cassette is a folder of <sha256 of the request body>.json files.
module RPGGen.Engine.Cassette

open System
open System.IO
open System.Net
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Threading.Tasks

type Mode =
    | Live
    | Record of folder: string
    | Replay of folder: string

type Entry =
    { Url: string
      Request: string
      Status: int
      ContentType: string
      Response: string }

let private key (body: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes body) |> Convert.ToHexString |> _.Substring(0, 24).ToLowerInvariant()

/// A response carrying `text` with the recorded content type.
let private respond (status: HttpStatusCode) (text: string) (contentType: string) =
    new HttpResponseMessage(
        status,
        Content = new StringContent(text, Encoding.UTF8, Headers.MediaTypeHeaderValue.Parse contentType)
    )

type Handler(mode: Mode) =
    inherit DelegatingHandler(new HttpClientHandler())

    member private _.BaseSend(request, ct) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync(ct)

            let url = string request.RequestUri

            match mode with
            | Live -> return! this.BaseSend(request, ct)
            | Record folder ->
                let! response = this.BaseSend(request, ct)
                let! text = response.Content.ReadAsStringAsync(ct)

                let contentType =
                    match response.Content.Headers.ContentType with
                    | null -> "application/json"
                    | mediaType -> string mediaType

                Directory.CreateDirectory folder |> ignore

                let entry =
                    { Url = url
                      Request = body
                      Status = int response.StatusCode
                      ContentType = contentType
                      Response = text }

                File.WriteAllText(Path.Combine(folder, key body + ".json"), Json.serialize entry)
                return respond response.StatusCode text contentType
            | Replay folder ->
                let path = Path.Combine(folder, key body + ".json")

                if not (File.Exists path) then
                    return failwith $"cassette miss: no recording for this request in {folder}\n{body}"
                else
                    match Json.deserialize<Entry> (File.ReadAllText path) with
                    | Error error -> return failwith $"cassette {path}: {error}"
                    | Ok entry ->
                        return respond (enum<HttpStatusCode> entry.Status) entry.Response entry.ContentType
        }

let httpClient (mode: Mode) =
    new HttpClient(new Handler(mode), Timeout = TimeSpan.FromMinutes 10.0)
