/// Record and replay model traffic at the HTTP layer, so pipeline tests run without a GPU and give the same
/// answers every time. A cassette is a folder of <key>.json files, the key a hash of the request body with its line
/// endings normalised (`key`), so a cassette recorded on Windows replays on Linux.
module RPGGen.Engine.Cassette

open System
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
let normalise (body: string) =
    body.Replace(@"\r\n", @"\n").Replace("\r\n", "\n")

/// The cassette key of a request body: the first 24 hex digits of the SHA-256 of the normalised body.
let key (body: string) =
    SHA256.HashData(Encoding.UTF8.GetBytes(normalise body))
    |> Convert.ToHexString
    |> _.Substring(0, 24).ToLowerInvariant()

/// Renames every entry in `folder` to the key of its stored request (after a change to `key`). Returns
/// (old name, new name) for each renamed file; renames nothing if any entry fails to read or two would share a name.
let rekey (folder: string) : Result<(string * string) list, string> =
    result {
        let! names =
            Directory.GetFiles(folder, "*.json")
            |> Array.sort
            |> Array.toList
            |> List.traverseResultM (fun path ->
                Json.deserialize<Entry> (File.ReadAllText path)
                |> Result.map (fun entry -> Path.GetFileName path, key entry.Request + ".json")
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
