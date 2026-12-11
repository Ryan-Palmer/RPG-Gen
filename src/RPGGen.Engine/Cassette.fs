/// Record and replay model traffic at the HTTP layer, so pipeline tests run without a GPU and give the same
/// answers every time. A cassette is a folder of <key>.json files, the key a hash of the request's endpoint (URL path
/// and query) and body with its line endings normalised (`key`), so a cassette recorded on Windows replays on Linux.
/// A request sent again with the same body (a resample) gets its own file per reply, <key>-2.json, <key>-3.json and
/// so on, replayed in order.
module RPGGen.Engine.Cassette

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Http
open System.Security.Cryptography
open System.Text
open System.Threading.Tasks
open FsToolkit.ErrorHandling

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

/// The request body with CRLF turned into LF, both as the JSON escape text a serialised chat request carries (a
/// backslash, r, a backslash, n) and as raw characters. Prompt literals are checked out with CRLF on Windows
/// (core.autocrlf) and the state block joins lines with Environment.NewLine, so the same request differs by platform
/// only in its line endings.
let normalise (body: string) = body.Replace(@"\r\n", @"\n").Replace("\r\n", "\n")

/// The part of a request URL a cassette key hashes: its path and query, so a cassette recorded against one host or
/// port replays against another, while two endpoints (chat completions, embeddings) never share a key.
let endpointOf (url: string) =
    match Uri.TryCreate(url, UriKind.Absolute) with
    | true, Null -> url
    | true, NonNull uri -> uri.PathAndQuery
    | _ -> url

/// The cassette key of a request: the first 24 hex digits of the SHA-256 of its endpoint, a line feed and the
/// normalised body. The same body sent to a different endpoint keys differently.
let key (url: string) (body: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes(endpointOf url + "\n" + normalise body))
    |> Convert.ToHexString
    |> _.Substring(0, 24).ToLowerInvariant()

/// The file holding the reply to the `index`th (from 0) sending of a request: <key>.json for the first, so a
/// cassette recorded before resamples were kept apart still reads, then <key>-2.json, <key>-3.json.
let fileName (requestKey: string) (index: int) =
    if index = 0 then $"{requestKey}.json" else $"{requestKey}-{index + 1}.json"

/// The sending index a file name carries (see `fileName`): 0 for <key>.json, n - 1 for <key>-n.json.
let indexOf (name: string) =
    let stem = Path.GetFileNameWithoutExtension name

    match stem.LastIndexOf '-' with
    | -1 -> 0
    | dash ->
        match Int32.TryParse(stem.Substring(dash + 1)) with
        | true, number when number >= 2 -> number - 1
        | _ -> 0

/// Renames every entry in `folder` to the key of its stored request (after a change to `key`), keeping its sending
/// index. Returns (old name, new name) for each renamed file; renames nothing if any entry fails to read or two
/// would share a name.
let rekey (folder: string) : Result<(string * string) list, string> =
    result {
        let! names =
            Directory.GetFiles(folder, "*.json")
            |> Array.sort
            |> Array.toList
            |> List.traverseResultM (fun path ->
                let name = Path.GetFileName path

                Json.deserialize<Entry>(File.ReadAllText path)
                |> Result.map (fun entry -> name, fileName (key entry.Url entry.Request) (indexOf name))
                |> Result.mapError (fun error -> $"{path}: {error}"))

        let clashes = names |> List.countBy snd |> List.filter (fun (_, count) -> count > 1)

        do! if clashes.IsEmpty then Ok() else Error $"entries would share a name: %A{clashes}"

        let renames = names |> List.filter (fun (oldName, newName) -> oldName <> newName)

        // Through temporary names, so a new name that is another entry's old name is never overwritten.
        for oldName, _ in renames do
            File.Move(Path.Combine(folder, oldName), Path.Combine(folder, oldName + ".rekey"))

        for oldName, newName in renames do
            File.Move(Path.Combine(folder, oldName + ".rekey"), Path.Combine(folder, newName))

        return renames
    }

/// The recording for the `index`th sending of a request, or failing that the latest one before it: once a
/// request's recorded replies run out, the last one answers again (as every reply did before #92).
[<TailCall>]
let rec private recorded (folder: string) (requestKey: string) (index: int) =
    if index < 0 then
        None
    else
        let path = Path.Combine(folder, fileName requestKey index)
        if File.Exists path then Some path else recorded folder requestKey (index - 1)

/// A response carrying `text` with the recorded content type.
let private respond (status: HttpStatusCode) (text: string) (contentType: string) =
    new HttpResponseMessage(
        status,
        Content = new StringContent(text, Encoding.UTF8, Headers.MediaTypeHeaderValue.Parse contentType)
    )

/// `inner` sends live requests (an HttpClientHandler unless a test supplies its own).
type Handler(mode: Mode, inner: HttpMessageHandler) =
    inherit DelegatingHandler(inner)

    // How many times this handler has seen each request key, so repeated identical requests (resamples) record
    // and replay their replies in order. Mutable by exception: requests may arrive concurrently.
    let sendings = ConcurrentDictionary<string, int>()

    /// The sending index (from 0) of this request among those with the same key.
    let nextIndex (requestKey: string) = sendings.AddOrUpdate(requestKey, 0, fun _ count -> count + 1)

    new(mode: Mode) = new Handler(mode, new HttpClientHandler())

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
                let requestKey = key url body
                let index = nextIndex requestKey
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

                File.WriteAllText(Path.Combine(folder, fileName requestKey index), Json.serialize entry)
                return respond response.StatusCode text contentType
            | Replay folder ->
                let requestKey = key url body

                match recorded folder requestKey (nextIndex requestKey) with
                | None -> return failwith $"cassette miss: no recording for this request in {folder}\n{body}"
                | Some path ->
                    match Json.deserialize<Entry>(File.ReadAllText path) with
                    | Error error -> return failwith $"cassette {path}: {error}"
                    | Ok entry -> return respond (enum<HttpStatusCode> entry.Status) entry.Response entry.ContentType
        }

let httpClient (mode: Mode) = new HttpClient(new Handler(mode), Timeout = TimeSpan.FromMinutes 10.0)
