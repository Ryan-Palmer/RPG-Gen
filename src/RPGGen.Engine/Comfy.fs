/// ComfyUI over HTTP (headless on 127.0.0.1:8188): API-format graphs as F# values, upload, queue, wait (by polling
/// /history), fetch (/view) and free (/free; waiting for the memory is Gpu's job). Every call returns a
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
    { Name = name
      Class = nodeClass
      Inputs = inputs }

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

/// A picture or sound file a finished prompt wrote, as /view wants it.
type OutputImage =
    { FileName: string
      Subfolder: string
      Kind: string } // "output" or "temp"

type Progress =
    | Pending
    | Succeeded of images: OutputImage list
    | Failed of error: string

/// The start of a reply, for an error message.
let private clip (body: string) = if body.Length <= 300 then body else body.Substring(0, 300) + "..."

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

let private textAt name element = property name element |> Option.bind text

/// /prompt's reply: the prompt id, or the validation error ComfyUI gave (with the node errors).
let readQueued (status: int) (body: string) : Result<string, string> =
    match status, parse body with
    | 200, Ok root -> textAt "prompt_id" root |> Result.requireSome $"/prompt replied without a prompt_id: {clip body}"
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
        |> Seq.collect (fun output ->
            // A picture node lists "images", a sound node (SaveAudioMP3) "audio"; /view serves both.
            [ "images"; "audio" ]
            |> List.collect (fun kind -> property kind output.Value |> Option.map items |> Option.defaultValue []))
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
            | Some "success" -> Succeeded(outputImages entry)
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

// ---------- Client ----------

type Settings =
    {
        Address: Uri
        /// Between two /history reads.
        Poll: TimeSpan
        /// One image, queue to finish. Generous: the first image loads FLUX.3 from disk and encodes text on the CPU.
        ImageTimeout: TimeSpan
        /// After /free, how long the GPU's memory may take to come back.
        FreeTimeout: TimeSpan
        /// What the waits for the GPU's memory read the time from (a test's own passes no real time, #512).
        Clock: TimeProvider
    }

let defaults =
    { Address = Uri "http://127.0.0.1:8188"
      Poll = TimeSpan.FromMilliseconds 100.0
      ImageTimeout = TimeSpan.FromMinutes 5.0
      FreeTimeout = TimeSpan.FromSeconds 30.0
      Clock = TimeProvider.System }

type Client =
    {
        Http: HttpClient
        Settings: Settings
        /// Sent with every prompt (ComfyUI uses it to address progress messages).
        ClientId: string
    }

let client (http: HttpClient) (settings: Settings) =
    { Http = http
      Settings = settings
      ClientId = Guid.NewGuid().ToString() }

let private url (client: Client) (path: string) = Uri(client.Settings.Address, path)

/// How the Error starts when nothing listens at ComfyUI's address: it is not running, so it holds no memory either.
let notRunning = "ComfyUI is not running"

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
        // However it is thrown: a request cancelled as it is sent can come as an AggregateException (#361).
        | _ when ct.IsCancellationRequested -> return Error "cancelled"
        | :? OperationCanceledException -> return Error "the HTTP request timed out"
        | :? HttpRequestException as error when error.HttpRequestError = HttpRequestError.ConnectionError ->
            return Error $"{notRunning} at {client.Settings.Address}: {error.Message}"
        | :? HttpRequestException as error ->
            return Error $"ComfyUI not reachable at {client.Settings.Address}: {error.Message}"
        | error -> return Error $"ComfyUI request failed: {error.Message}"
    }

/// How long a ComfyUI that is there may take to answer a small question: it answers while it draws, too.
let private answerLimit = TimeSpan.FromSeconds 10.0

/// Does ComfyUI answer at all? One that is still starting, or stuck, may take a request and never answer it: each exchange of a
/// picture would then wait for HttpClient's own limit, minutes in all. One that answers
/// with an error is not well either: it would be asked for half a minute, twice, to give memory back that it does not hold (#594).
let answers (client: Client) (ct: CancellationToken) =
    task {
        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
        limit.CancelAfter answerLimit

        match!
            exchange client (fun () -> new HttpRequestMessage(HttpMethod.Get, url client "/system_stats")) limit.Token
        with
        | Ok(200, _) -> return Ok()
        | Ok(status, _) -> return Error $"ComfyUI at {client.Settings.Address} answered with {status}"
        | Error _ when limit.IsCancellationRequested && not ct.IsCancellationRequested ->
            return Error $"ComfyUI at {client.Settings.Address} did not answer within {answerLimit.TotalSeconds} s"
        | Error error -> return Error error
    }

let private exchangeText client request ct =
    exchange client request ct
    |> TaskResult.map (fun (status, bytes) -> status, Encoding.UTF8.GetString bytes)

let private get (client: Client) (path: string) = fun () -> new HttpRequestMessage(HttpMethod.Get, url client path)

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

/// Interrupt the prompt until ComfyUI no longer lists it, or does not say, or `ct` fires. More than once: ComfyUI forgets
/// an interrupt that comes just as it begins the prompt.
let rec private interruptUntilGone (client: Client) (promptId: string) (ct: CancellationToken) : Task<unit> =
    task {
        let! _ = exchange client (postJson client "/interrupt" $"""{{"prompt_id":"{promptId}"}}""") ct

        match! exchangeText client (get client "/queue") ct with
        | Ok(_, body) when body.Contains promptId ->
            do! Task.Delay(client.Settings.Poll, ct).ContinueWith(fun (_: Task) -> ())
            return! interruptUntilGone client promptId ct
        | _ -> return ()
    }

/// Best effort, on a timeout or cancellation: drop the prompt if still queued, interrupt it if running, and wait until
/// ComfyUI has let go of it (an interrupt is only seen between two steps).
let private abandon (client: Client) (promptId: string) =
    task {
        use quick = new CancellationTokenSource(TimeSpan.FromSeconds 5.0)
        let! _ = exchange client (postJson client "/queue" $"""{{"delete":["{promptId}"]}}""") quick.Token
        do! interruptUntilGone client promptId quick.Token
    }

/// /history reads, one per poll interval, until the prompt has finished or the token is cancelled. A read that
/// fails (refused, a 500, a timed-out request, an unreadable reply) is waited out like a pending one.
let private polls (client: Client) (promptId: string) (ct: CancellationToken) =
    taskSeq {
        while not ct.IsCancellationRequested do
            let! progress = history client promptId ct
            yield progress

            match progress with
            | Ok Pending
            | Error _ -> do! Task.Delay(client.Settings.Poll, ct).ContinueWith(fun (_: Task) -> ())
            | Ok(Succeeded _)
            | Ok(Failed _) -> ()
    }

/// Where a wait stands after each /history read: the last failed read (for the timeout's message), and the
/// outcome once the prompt has finished.
type private Waiting =
    { LastError: string option
      Finished: Result<OutputImage list, string> option }

/// Wait for a queued prompt to finish, at most `ImageTimeout`. Ok with its images, or Error: ComfyUI's own report
/// that the prompt failed, or (after dropping and interrupting the prompt, so it cannot run on unseen) a timeout or
/// the caller's cancellation. A failed /history read does not end the wait: ComfyUI may only be busy.
/// Nothing listening does: it has stopped, and the prompt is gone with it (#594).
let wait (client: Client) (promptId: string) (ct: CancellationToken) =
    task {
        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
        limit.CancelAfter client.Settings.ImageTimeout

        let! last =
            polls client promptId limit.Token
            |> TaskSeq.scan
                (fun waiting progress ->
                    match progress with
                    | Ok Pending -> waiting
                    // A read cut short by the limit itself says nothing about ComfyUI.
                    | Error _ when limit.IsCancellationRequested -> waiting
                    | Error error when error.StartsWith notRunning ->
                        { waiting with
                            Finished = Some(Error error) }
                    | Error error -> { waiting with LastError = Some error }
                    | Ok(Succeeded images) ->
                        { waiting with
                            Finished = Some(Ok images) }
                    | Ok(Failed error) ->
                        { waiting with
                            Finished = Some(Error error) })
                { LastError = None; Finished = None }
            |> TaskSeq.takeWhileInclusive (fun waiting -> waiting.Finished.IsNone)
            |> TaskSeq.tryLast

        match last |> Option.bind _.Finished with
        | Some finished -> return finished
        | None ->
            do! abandon client promptId

            if ct.IsCancellationRequested then
                return Error "cancelled"
            else
                let lastError =
                    last
                    |> Option.bind _.LastError
                    |> Option.map (fun error -> $" (last /history error: {error})")
                    |> Option.defaultValue ""

                return Error $"no image after {client.Settings.ImageTimeout.TotalSeconds} s{lastError}"
    }

/// A finished image: its bytes and the seconds from queueing to having them.
type Made = { Bytes: byte array; Seconds: float }

/// Queue a graph and wait for it: its images (none when it saves only words, Illustrate.wordsGraph).
let finish (client: Client) (graph: Graph) (ct: CancellationToken) =
    taskResult {
        let promptId = Guid.NewGuid().ToString()
        do! ct.IsCancellationRequested |> Result.requireFalse "cancelled"
        // Not on `ct`: a cancel meanwhile would leave the prompt running unseen. `wait` drops it instead.
        let! _ = queue client promptId graph CancellationToken.None
        return! wait client promptId ct
    }

/// Queue a graph, wait for it and fetch its first image.
let run (client: Client) (graph: Graph) (ct: CancellationToken) =
    taskResult {
        let started = Diagnostics.Stopwatch.StartNew()
        let! images = finish client graph ct
        let! image = List.tryHead images |> Result.requireSome "the prompt finished without an image"
        let! bytes = view client image ct

        return
            { Bytes = bytes
              Seconds = Math.Round(started.Elapsed.TotalSeconds, 2) }
    }

/// Ask ComfyUI to unload every model and free its cache. This only sets a flag: the worker frees a moment later, and
/// ComfyUI's own /system_stats does not show when (see Gpu), so callers wait on the device's memory.
let free (client: Client) (ct: CancellationToken) =
    exchangeText client (postJson client "/free" """{"unload_models":true,"free_memory":true}""") ct
    |> Task.map (Result.bind (requireOk "/free") >> Result.ignore)
