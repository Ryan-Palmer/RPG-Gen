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

type Handler(mode: Mode) =
    inherit DelegatingHandler(new HttpClientHandler())

    member private _.BaseSend(req, ct) = base.SendAsync(req, ct)

    override this.SendAsync(req, ct) =
        task {
            let! body =
                match req.Content with
                | null -> Task.FromResult ""
                | c -> c.ReadAsStringAsync(ct)

            let url = string req.RequestUri

            match mode with
            | Live -> return! this.BaseSend(req, ct)
            | Record folder ->
                let! resp = this.BaseSend(req, ct)
                let! text = resp.Content.ReadAsStringAsync(ct)

                let contentType =
                    match resp.Content.Headers.ContentType with
                    | null -> "application/json"
                    | ct -> string ct

                Directory.CreateDirectory folder |> ignore

                let entry =
                    { Url = url
                      Request = body
                      Status = int resp.StatusCode
                      ContentType = contentType
                      Response = text }

                File.WriteAllText(Path.Combine(folder, key body + ".json"), Json.serialize entry)
                let copy = new HttpResponseMessage(resp.StatusCode)
                copy.Content <- new StringContent(text, Encoding.UTF8)
                copy.Content.Headers.ContentType <- Headers.MediaTypeHeaderValue.Parse contentType
                return copy
            | Replay folder ->
                let path = Path.Combine(folder, key body + ".json")

                if not (File.Exists path) then
                    return failwith $"cassette miss: no recording for this request in {folder}\n{body}"
                else
                    match Json.deserialize<Entry> (File.ReadAllText path) with
                    | Error e -> return failwith $"cassette {path}: {e}"
                    | Ok entry ->
                        let resp = new HttpResponseMessage(enum<HttpStatusCode> entry.Status)
                        resp.Content <- new StringContent(entry.Response, Encoding.UTF8)
                        resp.Content.Headers.ContentType <- Headers.MediaTypeHeaderValue.Parse entry.ContentType
                        return resp
        }

let httpClient (mode: Mode) =
    new HttpClient(new Handler(mode), Timeout = TimeSpan.FromMinutes 10.0)
