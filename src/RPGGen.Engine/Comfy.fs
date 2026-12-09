/// ComfyUI over HTTP (headless on 127.0.0.1:8188): API-format graphs as F# values, upload, queue, wait (by polling
/// /history), fetch (/view) and free (/free, then /system_stats until the memory is back). Every call returns a
/// Result; no exception escapes. Completion is read from /history rather than the /ws socket: simpler, and the
/// whole client can be tested with a fake HTTP handler.
module RPGGen.Engine.Comfy

open System
open System.IO
open System.Net.Http
open System.Text
open System.Text.Encodings.Web
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open FSharp.Control

// ---------- Graphs (API format) ----------

type Input =
    | Text of string
    | Whole of int64
    | Seed of uint64
    | Number of float
    /// Another node's output, by that node's name in the graph.
    | Link of node: string * output: int

/// A node has a name for building and testing; ComfyUI gets the nodes numbered "1", "2", ... in list order.
type Node =
    { Name: string
      Class: string
      Inputs: (string * Input) list }

type Graph = Node list

let node name nodeClass inputs =
    { Name = name; Class = nodeClass; Inputs = inputs }

/// A node's first output.
let link name = Link(name, 0)

let private writerOptions =
    // Prompts cite references as <ref_image_0>: no need to escape < and > for a JSON body nobody puts in HTML.
    JsonWriterOptions(Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

/// JSON text built with a writer (no nulls to handle, exact control of number and link shapes).
let private writeJson (write: Utf8JsonWriter -> unit) =
    use stream = new MemoryStream()

    do
        use writer = new Utf8JsonWriter(stream, writerOptions)
        write writer

    Encoding.UTF8.GetString(stream.ToArray())

let private writeGraph (graph: Graph) (writer: Utf8JsonWriter) =
    let ids = graph |> List.mapi (fun index node -> node.Name, string (index + 1)) |> Map.ofList
    // An unknown name is left as it is: ComfyUI rejects it at /prompt, and that comes back as an Error.
    let idOf name = ids |> Map.tryFind name |> Option.defaultValue name

    writer.WriteStartObject()

    for node in graph do
        writer.WriteStartObject(idOf node.Name)
        writer.WriteString("class_type", node.Class)
        writer.WriteStartObject "inputs"

        for name, input in node.Inputs do
            match input with
            | Text value -> writer.WriteString(name, value)
            | Whole value -> writer.WriteNumber(name, value)
            | Seed value -> writer.WriteNumber(name, value)
            | Number value -> writer.WriteNumber(name, value)
            | Link(target, output) ->
                writer.WriteStartArray name
                writer.WriteStringValue(idOf target)
                writer.WriteNumberValue output
                writer.WriteEndArray()

        writer.WriteEndObject()
        writer.WriteEndObject()

    writer.WriteEndObject()

/// The graph in ComfyUI's API format: { "1": { "class_type": ..., "inputs": { ... } }, ... }.
let toApi (graph: Graph) = writeJson (writeGraph graph)

// ---------- Replies (pure readers, tested offline) ----------

/// An image a finished prompt wrote, as /view wants it.
type OutputImage =
    { FileName: string
      Subfolder: string
      Kind: string } // "output" or "temp"

type Progress =
    | Pending
    | Succeeded of images: OutputImage list
    | Failed of error: string

/// The start of a reply, for an error message.
let private clip (body: string) =
    if body.Length <= 300 then body else body.Substring(0, 300) + "..."

let private parse (body: string) =
    try
        use document = JsonDocument.Parse body
        Ok(document.RootElement.Clone())
    with error ->
        Error $"not JSON ({error.Message}): {clip body}"

let private property (name: string) (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Object then
        match element.TryGetProperty name with
        | true, value -> Some value
        | _ -> None
    else
        None

let private text (element: JsonElement) =
    if element.ValueKind = JsonValueKind.String then Option.ofObj (element.GetString()) else None

let private items (element: JsonElement) =
    if element.ValueKind = JsonValueKind.Array then element.EnumerateArray() |> List.ofSeq else []

let private textAt name element =
    property name element |> Option.bind text

/// /prompt's reply: the prompt id, or the validation error ComfyUI gave (with the node errors).
let readQueued (status: int) (body: string) : Result<string, string> =
    match status, parse body with
    | 200, Ok root ->
        textAt "prompt_id" root |> Result.requireSome $"/prompt replied without a prompt_id: {clip body}"
    | _, Ok root ->
        let message =
            property "error" root
            |> Option.bind (fun error -> textAt "message" error |> Option.orElse (text error))
            |> Option.defaultValue "rejected"

        let nodeErrors =
            property "node_errors" root
            |> Option.map _.GetRawText()
            |> Option.filter (fun raw -> raw <> "{}")
            |> Option.map (sprintf "; node errors: %s")
            |> Option.defaultValue ""

        Error $"/prompt {status}: {message}{nodeErrors}"
    | _, Error error -> Error $"/prompt {status}: {error}"

/// The error message an `execution_error` (or interruption) status message carries.
let private statusError (entry: JsonElement) =
    property "status" entry
    |> Option.bind (property "messages")
    |> Option.map items
    |> Option.defaultValue []
    |> List.tryPick (fun message ->
        match items message with
        | [ kind; data ] when text kind = Some "execution_error" ->
            let nodeType = textAt "node_type" data |> Option.defaultValue "?"
            let reason = textAt "exception_message" data |> Option.defaultValue "no message"
            Some $"{nodeType}: {reason.Trim()}"
        | [ kind; _ ] when text kind = Some "execution_interrupted" -> Some "interrupted"
        | _ -> None)

let private outputImages (entry: JsonElement) =
    match property "outputs" entry with
    | Some outputs when outputs.ValueKind = JsonValueKind.Object ->
        outputs.EnumerateObject()
        |> Seq.collect (fun output -> property "images" output.Value |> Option.map items |> Option.defaultValue [])
        |> Seq.choose (fun image ->
            option {
                let! fileName = textAt "filename" image

                return
                    { FileName = fileName
                      Subfolder = textAt "subfolder" image |> Option.defaultValue ""
                      Kind = textAt "type" image |> Option.defaultValue "output" }
            })
        |> List.ofSeq
    | _ -> []

/// /history/<id>'s reply: not there yet (queued or running), finished with images, or failed.
let readHistory (promptId: string) (body: string) : Result<Progress, string> =
    parse body
    |> Result.map (fun root ->
        match property promptId root with
        | None -> Pending
        | Some entry ->
            match property "status" entry |> Option.bind (textAt "status_str") with
            | Some "error" -> Failed(statusError entry |> Option.defaultValue "ComfyUI reported an error")
            | Some "success" ->
                match outputImages entry with
                | [] -> Failed "the prompt finished without an image"
                | images -> Succeeded images
            | _ -> Pending)

/// /upload/image's reply: the name LoadImage takes ("subfolder/name" when it went into a subfolder).
let readUploaded (body: string) : Result<string, string> =
    result {
        let! root = parse body
        let! name = textAt "name" root |> Result.requireSome $"/upload/image replied without a name: {clip body}"

        return
            match textAt "subfolder" root with
            | Some subfolder when subfolder <> "" -> $"{subfolder}/{name}"
            | _ -> name
    }

/// /system_stats's reply: bytes the ComfyUI process holds on its first GPU (torch's reserved memory).
let readHeldVram (body: string) : Result<int64, string> =
    result {
        let! root = parse body

        let! device =
            property "devices" root
            |> Option.map items
            |> Option.bind List.tryHead
            |> Result.requireSome "/system_stats lists no device"

        let! held = property "torch_vram_total" device |> Result.requireSome "/system_stats has no torch_vram_total"

        return!
            match held.TryGetInt64() with
            | true, bytes -> Ok bytes
            | _ -> Error "/system_stats torch_vram_total is not a whole number"
    }

// ---------- Client ----------

type Settings =
    { Address: Uri
      /// Between two /history reads.
      Poll: TimeSpan
      /// One image, queue to finish. Generous: the first image loads FLUX.3 from disk and encodes text on the CPU.
      ImageTimeout: TimeSpan
      /// After /free, how long to wait for the memory to come back, and how much ComfyUI may still hold.
      FreeTimeout: TimeSpan
      FreedBelow: int64 }

let defaults =
    { Address = Uri "http://127.0.0.1:8188"
      Poll = TimeSpan.FromMilliseconds 100.0
      ImageTimeout = TimeSpan.FromMinutes 5.0
      FreeTimeout = TimeSpan.FromSeconds 30.0
      FreedBelow = 1024L * 1024L * 1024L }

type Client =
    { Http: HttpClient
      Settings: Settings
      /// Sent with every prompt (ComfyUI uses it to address progress messages).
      ClientId: string }

let client (http: HttpClient) (settings: Settings) =
    { Http = http
      Settings = settings
      ClientId = Guid.NewGuid().ToString() }

let private url (client: Client) (path: string) = Uri(client.Settings.Address, path)

/// One HTTP exchange: status and body bytes, or why there was none. Cancellation by the caller's token is told
/// apart from HttpClient's own timeout (both throw TaskCanceledException).
let private exchange (client: Client) (request: unit -> HttpRequestMessage) (ct: CancellationToken) =
    task {
        try
            use message = request ()
            use! response = client.Http.SendAsync(message, ct)
            let! bytes = response.Content.ReadAsByteArrayAsync ct
            return Ok(int response.StatusCode, bytes)
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return Error "cancelled"
        | :? OperationCanceledException -> return Error "the HTTP request timed out"
        | :? HttpRequestException as error -> return Error $"ComfyUI not reachable at {client.Settings.Address}: {error.Message}"
        | error -> return Error $"ComfyUI request failed: {error.Message}"
    }

let private exchangeText client request ct =
    exchange client request ct |> TaskResult.map (fun (status, bytes) -> status, Encoding.UTF8.GetString bytes)

let private get (client: Client) (path: string) =
    fun () -> new HttpRequestMessage(HttpMethod.Get, url client path)

let private postJson (client: Client) (path: string) (json: string) =
    fun () ->
        new HttpRequestMessage(
            HttpMethod.Post,
            url client path,
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        )

let private requireOk (what: string) (status: int, body: string) =
    if status = 200 then Ok body else Error $"{what} {status}: {clip body}"

/// Upload an image into ComfyUI's input folder (under `subfolder`, replacing a file of the same name). Returns the
/// name LoadImage takes.
let upload (client: Client) (subfolder: string) (fileName: string) (bytes: byte array) (ct: CancellationToken) =
    let request () =
        let form = new MultipartFormDataContent()
        let image = new ByteArrayContent(bytes)
        image.Headers.ContentType <- Headers.MediaTypeHeaderValue "image/png"
        form.Add(image, "image", fileName)
        form.Add(new StringContent("true"), "overwrite")
        form.Add(new StringContent(subfolder), "subfolder")
        new HttpRequestMessage(HttpMethod.Post, url client "/upload/image", Content = form)

    exchangeText client request ct
    |> Task.map (Result.bind (requireOk "/upload/image" >> Result.bind readUploaded))

/// The request body for /prompt.
let promptBody (clientId: string) (promptId: string) (graph: Graph) =
    writeJson (fun writer ->
        writer.WriteStartObject()
        writer.WritePropertyName "prompt"
        writeGraph graph writer
        writer.WriteString("client_id", clientId)
        writer.WriteString("prompt_id", promptId)
        writer.WriteEndObject())

/// Queue a graph under a prompt id of our choosing (a lowercase UUID), so a timeout can cancel exactly it.
let queue (client: Client) (promptId: string) (graph: Graph) (ct: CancellationToken) =
    exchangeText client (postJson client "/prompt" (promptBody client.ClientId promptId graph)) ct
    |> Task.map (Result.bind (fun (status, body) -> readQueued status body))

let history (client: Client) (promptId: string) (ct: CancellationToken) =
    exchangeText client (get client $"/history/{promptId}") ct
    |> Task.map (Result.bind (requireOk "/history" >> Result.bind (readHistory promptId)))

/// The bytes of an output image.
let view (client: Client) (image: OutputImage) (ct: CancellationToken) =
    let query =
        [ "filename", image.FileName; "subfolder", image.Subfolder; "type", image.Kind ]
        |> List.map (fun (key, value) -> $"{key}={Uri.EscapeDataString value}")
        |> String.concat "&"

    exchange client (get client $"/view?{query}") ct
    |> Task.map (
        Result.bind (fun (status, bytes) ->
            if status = 200 then Ok bytes else Error $"/view {status}: {clip (Encoding.UTF8.GetString bytes)}")
    )

/// Best effort, on a timeout or cancellation: drop the prompt if still queued, interrupt it if running.
let private abandon (client: Client) (promptId: string) =
    task {
        use quick = new CancellationTokenSource(TimeSpan.FromSeconds 5.0)
        let! _ = exchange client (postJson client "/queue" $"""{{"delete":["{promptId}"]}}""") quick.Token
        let! _ = exchange client (postJson client "/interrupt" $"""{{"prompt_id":"{promptId}"}}""") quick.Token
        return ()
    }

/// /history reads, one per poll interval, until the token is cancelled.
let private polls (client: Client) (promptId: string) (ct: CancellationToken) =
    taskSeq {
        while not ct.IsCancellationRequested do
            let! progress = history client promptId ct
            yield progress

            match progress with
            | Ok Pending -> do! Task.Delay(client.Settings.Poll, ct).ContinueWith(fun (_: Task) -> ())
            | _ -> ()
    }

/// Wait for a queued prompt to finish, at most `ImageTimeout`. Ok with its images, or Error (failed, timed out,
/// cancelled, or ComfyUI stopped answering).
let wait (client: Client) (promptId: string) (ct: CancellationToken) =
    task {
        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
        limit.CancelAfter client.Settings.ImageTimeout

        let! outcome =
            polls client promptId limit.Token
            |> TaskSeq.tryPick (fun progress ->
                match progress with
                | Ok Pending -> None
                | Ok(Succeeded images) -> Some(Ok images)
                | Ok(Failed error) -> Some(Error error)
                | Error error -> Some(Error error))

        match outcome with
        | Some(Ok images) -> return Ok images
        | Some(Error _)
        | None when ct.IsCancellationRequested ->
            do! abandon client promptId
            return Error "cancelled"
        | Some(Error "cancelled")
        | None ->
            do! abandon client promptId
            return Error $"no image after {client.Settings.ImageTimeout.TotalSeconds} s"
        | Some(Error error) -> return Error error
    }

/// A finished image: its bytes and the seconds from queueing to having them.
type Made = { Bytes: byte array; Seconds: float }

/// Queue a graph, wait for it and fetch its first image.
let run (client: Client) (graph: Graph) (ct: CancellationToken) =
    taskResult {
        let started = Diagnostics.Stopwatch.StartNew()
        let promptId = Guid.NewGuid().ToString()
        let! _ = queue client promptId graph ct
        let! images = wait client promptId ct
        let! image = List.tryHead images |> Result.requireSome "the prompt finished without an image"
        let! bytes = view client image ct
        return { Bytes = bytes; Seconds = Math.Round(started.Elapsed.TotalSeconds, 2) }
    }

/// Bytes the ComfyUI process holds on the GPU.
let heldVram (client: Client) (ct: CancellationToken) =
    exchangeText client (get client "/system_stats") ct
    |> Task.map (Result.bind (requireOk "/system_stats" >> Result.bind readHeldVram))

/// Unload every model and free the cache, then wait until ComfyUI holds less than `FreedBelow` (/free only sets a
/// flag; the worker frees a moment later). Returns the bytes still held.
let free (client: Client) (ct: CancellationToken) =
    taskResult {
        let! _ =
            exchangeText client (postJson client "/free" """{"unload_models":true,"free_memory":true}""") ct
            |> Task.map (Result.bind (requireOk "/free"))

        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
        limit.CancelAfter client.Settings.FreeTimeout

        let readings =
            taskSeq {
                while not limit.Token.IsCancellationRequested do
                    let! held = heldVram client limit.Token
                    yield held

                    match held with
                    | Ok bytes when bytes >= client.Settings.FreedBelow ->
                        do! Task.Delay(client.Settings.Poll, limit.Token).ContinueWith(fun (_: Task) -> ())
                    | _ -> ()
            }

        let! settled =
            readings
            |> TaskSeq.tryPick (fun held ->
                match held with
                | Ok bytes when bytes >= client.Settings.FreedBelow -> None
                | other -> Some other)

        return!
            match settled with
            | Some reading -> reading
            | None when ct.IsCancellationRequested -> Error "cancelled"
            | None -> Error $"ComfyUI still held GPU memory {client.Settings.FreeTimeout.TotalSeconds} s after /free"
    }
