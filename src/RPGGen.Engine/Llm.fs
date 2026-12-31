/// Agent Framework over LM Studio's OpenAI-compatible Chat Completions endpoint (Phase 0, S1).
/// Thinking is always off (Gemma 4 otherwise spends the budget reasoning). Structured output uses
/// hand-built schemas (Schema.fs) because RunAsync<T> cannot describe F# unions.
module RPGGen.Engine.Llm

open System
open FsToolkit.ErrorHandling
open System.Diagnostics
open System.Net.Http
open System.Collections.Generic
open System.Text
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading
open System.Threading.Tasks
open System.ClientModel
open System.ClientModel.Primitives
open Microsoft.Extensions.AI
open Microsoft.Agents.AI
open FSharp.Control
open global.OpenAI

type Settings =
    { Endpoint: string // always 127.0.0.1, never localhost (IPv6 lookup costs ~2 s)
      Model: string }

let defaults =
    { Endpoint = "http://127.0.0.1:1234/v1"
      Model = "google/gemma-4-26b-a4b-qat" }

/// One model call, for timings and the eval harness.
type CallRecord =
    {
        Agent: string
        Seconds: float
        FirstTokenSeconds: float option
        InputTokens: int64 option
        OutputTokens: int64 option
        /// The first reply did not parse and was resampled (counted by the evals).
        Resampled: bool
        /// Both replies were repetition loops, and the kept one is the second with its repeats dropped (#187).
        Salvaged: bool
        /// The call failed because LM Studio's model went away, waited for it to be loaded and ran again (#231): which way
        /// it failed, "transport" (no reply) or "400-while-unloaded" (a 400 reply while the model was not loaded).
        Retried: string option
    }

/// A call's record with nothing known but its time.
let callRecord (agentName: string) (seconds: float) =
    { Agent = agentName
      Seconds = seconds
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = false
      Salvaged = false
      Retried = None }

/// How long a call waits for LM Studio to list the model again after a transport failure, how often it asks, and the
/// clock both are read from (a test's own passes no real time, #512).
type ReloadWait =
    { Limit: TimeSpan
      Poll: TimeSpan
      Clock: TimeProvider }

let private defaultReloadWait =
    { Limit = TimeSpan.FromMinutes 5.0
      Poll = TimeSpan.FromSeconds 2.0
      Clock = TimeProvider.System }

/// The tag a retried call leaves on its reply (`ChatResponse.AdditionalProperties`) and on its trace span (#231).
let retriedKey = "rpggen.retried"

/// Whether an error is the server going away (llama-server aborted: connection reset or refused, "Service request
/// failed" with no HTTP status) rather than an answer: a reply with a status (a 400, say) is not retried.
let rec isTransportFailure (error: exn) : bool =
    match error with
    | :? OperationCanceledException -> false
    | :? HttpRequestException
    | :? IO.IOException
    | :? Net.Sockets.SocketException -> true
    | :? ClientResultException as failed when failed.Status = 0 -> true
    | :? AggregateException as many -> many.InnerExceptions |> Seq.exists isTransportFailure
    | _ ->
        match error.InnerException with
        | null -> false
        | inner -> isTransportFailure inner

/// LM Studio's REST address for the model list with each model's state: the endpoint without its `/v1`.
let private modelStateUrl (settings: Settings) =
    let endpoint = settings.Endpoint.TrimEnd('/')
    let root = if endpoint.EndsWith "/v1" then endpoint.Substring(0, endpoint.Length - 3) else endpoint
    root + "/api/v0/models"

/// What LM Studio says about the model: `Unknown` when it cannot be told (the state endpoint is missing, does not
/// answer, or does not list the model).
type private ModelState =
    | Loaded
    | NotLoaded
    | Unknown

/// The model's state from `GET /api/v0/models` (`state` = "loaded"). The plain `/v1/models` also lists models that are
/// only downloaded, and a call then makes LM Studio load one with its default settings (JIT loading is on), so this
/// never sends a chat request. LM Studio's server stays up when its engine aborts, so an answer is expected during a
/// reload; no answer means it cannot be told, and callers then give up at once instead of waiting.
let private modelState (http: HttpClient) (settings: Settings) (ct: CancellationToken) =
    task {
        try
            use! response = http.GetAsync(modelStateUrl settings, ct)

            if not response.IsSuccessStatusCode then
                return Unknown
            else
                let! text = response.Content.ReadAsStringAsync ct
                use document = JsonDocument.Parse text

                let field (model: JsonElement) (name: string) =
                    match model.TryGetProperty name with
                    | true, value when value.ValueKind = JsonValueKind.String -> value.GetString()
                    | _ -> null

                let states =
                    match document.RootElement.TryGetProperty "data" with
                    | true, data when data.ValueKind = JsonValueKind.Array ->
                        data.EnumerateArray()
                        |> Seq.filter (fun model -> field model "id" = settings.Model)
                        |> Seq.map (fun model -> field model "state")
                        |> Seq.toList
                    | _ -> []

                return
                    match states with
                    | [] -> Unknown
                    | states when states |> List.contains "loaded" -> Loaded
                    | _ -> NotLoaded
        with
        | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
        | _ -> return Unknown
    }

/// The least context that a page is played with: scripts/dev.ps1 loads the model with it (play mode).
let private leastContext = 12288

/// Can a page be written now? If not, why, for the reader, with what to do.
type Readiness =
    /// The model is there, or LM Studio cannot tell.
    | Ready
    /// LM Studio is there without its model. Asked something, it would load the model by itself with settings of its own.
    | Unloaded of string
    /// LM Studio is off, or the model is loaded with too small a context.
    | Lacking of string

/// Whether the model is there to be asked.
/// It only reads the model list: a chat request would make LM Studio load the model with settings of its own.
let readiness (http: HttpClient) (settings: Settings) (ct: CancellationToken) : Task<Readiness> =
    task {
        use limit = CancellationTokenSource.CreateLinkedTokenSource ct
        limit.CancelAfter(TimeSpan.FromSeconds 5.0)
        let start = "pwsh -File scripts/dev.ps1 up"

        try
            use! response = http.GetAsync(modelStateUrl settings, limit.Token)
            let! text = response.Content.ReadAsStringAsync limit.Token

            if not response.IsSuccessStatusCode then
                return Ready
            else
                use document = JsonDocument.Parse text

                let ours =
                    document.RootElement.GetProperty("data").EnumerateArray()
                    |> Seq.filter (fun model -> model.GetProperty("id").GetString() = settings.Model)
                    |> Seq.toList

                let loaded = ours |> List.filter (fun model -> model.GetProperty("state").GetString() = "loaded")

                let small (model: JsonElement) =
                    match model.TryGetProperty "loaded_context_length" with
                    | true, length -> length.GetInt32() < leastContext
                    | _ -> false

                return
                    match ours, loaded with
                    | [], _ -> Ready
                    | _, [] ->
                        Unloaded
                            $"The storyteller's model is not loaded yet. If {start} is still at work, wait for it; if not, run it. Words sent before that are not answered."
                    | _ when loaded |> List.forall small ->
                        Lacking
                            "The storyteller's model is loaded with too little room for a page. To load it again as it should be, run pwsh -File scripts/dev.ps1 mode play."
                    | _ -> Ready
        with
        | _ when ct.IsCancellationRequested -> return Ready
        | :? HttpRequestException
        | :? OperationCanceledException ->
            return Lacking $"LM Studio is not answering, so no page can be written yet. To start it, run {start}."
        // A list of another shape says nothing of the model.
        | _ -> return Ready
    }

let rec private pollForModel
    (http: HttpClient)
    (settings: Settings)
    (wait: ReloadWait)
    (started: int64)
    (ct: CancellationToken)
    : Task<bool> =
    task {
        match! modelState http settings ct with
        | Loaded -> return true
        | Unknown -> return false
        | NotLoaded ->
            if wait.Clock.GetElapsedTime started + wait.Poll > wait.Limit then
                return false
            else
                do! Task.Delay(wait.Poll, wait.Clock, ct)
                return! pollForModel http settings wait started ct
    }

/// Waits until LM Studio reports the model loaded (`modelState`), asking every `wait.Poll`; false when `wait.Limit` passes first or the state cannot be told.
let private waitForModel
    (http: HttpClient)
    (settings: Settings)
    (wait: ReloadWait)
    (ct: CancellationToken)
    : Task<bool> =
    pollForModel http settings wait (wait.Clock.GetTimestamp()) ct

/// A 400 reply read by hand (the direct HTTP calls); the chat client's own is a `ClientResultException`.
type private BadRequestReply(text: string) =
    inherit Exception($"HTTP 400: {text}")

let rec private isBadRequest (error: exn) : bool =
    match error with
    | :? BadRequestReply -> true
    | :? ClientResultException as failed -> failed.Status = 400
    | :? AggregateException as many -> many.InnerExceptions |> Seq.exists isBadRequest
    | _ ->
        match error.InnerException with
        | null -> false
        | inner -> isBadRequest inner

/// Why a failed call is worth a retry, or None. "transport": the server went away. "400-while-unloaded": LM Studio
/// answered 400 while its model was being unloaded or reloaded, which `/api/v0/models` shows as a model that is not
/// loaded; a 400 while the model is loaded is a real error and stays one.
let private retryPath
    (http: HttpClient)
    (settings: Settings)
    (ct: CancellationToken)
    (error: exn)
    : Task<string option> =
    task {
        if ct.IsCancellationRequested then
            return None
        elif isTransportFailure error then
            return Some "transport"
        elif isBadRequest error then
            match! modelState http settings ct with
            | NotLoaded -> return Some "400-while-unloaded"
            | Loaded
            | Unknown -> return None
        else
            return None
    }

/// Runs `call`; after a failure `retryPath` accepts, waits for the model to be loaded (`waitForModel`) and runs it once more. The second
/// run's failure, or the first failure when the model does not come back in time, is raised as it was. The bool says
/// why the call was retried (`retryPath`), if it was.
let private retryOnce
    (http: HttpClient)
    (settings: Settings)
    (wait: ReloadWait)
    (ct: CancellationToken)
    (call: unit -> Task<'T>)
    : Task<'T * string option> =
    task {
        let! first =
            task {
                try
                    let! value = call ()
                    return Ok value
                with error ->
                    return Error error
            }

        match first with
        | Ok value -> return value, None
        | Error failure ->
            match! retryPath http settings ct failure with
            | None -> return raise failure
            | Some path ->
                let! back = waitForModel http settings wait ct

                if not back then
                    return raise failure
                else
                    match Activity.Current with
                    | null -> ()
                    | span ->
                        span.AddEvent(
                            ActivityEvent(
                                "llm.retry",
                                tags = ActivityTagsCollection [ KeyValuePair(retriedKey, box path) ]
                            )
                        )
                        |> ignore

                    let! value = call ()
                    return value, Some path
    }

/// The updates of a stream already opened and advanced once (`firstMore` is that first MoveNext's answer).
let private streamFrom (live: IAsyncEnumerator<ChatResponseUpdate>) (firstMore: bool) =
    TaskSeq.unfoldAsync
        (fun (more: bool option) ->
            task {
                let! more =
                    match more with
                    | Some known -> Task.FromResult known
                    | None -> live.MoveNextAsync().AsTask()

                if more then
                    return Some(live.Current, None)
                else
                    do! live.DisposeAsync()
                    return None
            })
        (Some firstMore)

/// An `IChatClient` that retries a call once after the server went away and came back (#231). A stream is retried
/// only when it failed before its first update.
type private RetryingChatClient(inner: IChatClient, http: HttpClient, settings: Settings, wait: ReloadWait) =
    inherit DelegatingChatClient(inner)

    override _.GetResponseAsync(messages, options, ct) =
        task {
            let messages = Seq.toList messages

            let! response, retried =
                retryOnce http settings wait ct (fun () -> inner.GetResponseAsync(messages, options, ct))

            match retried with
            | Some path ->
                let properties = AdditionalPropertiesDictionary()
                properties[retriedKey] <- box path
                response.AdditionalProperties <- properties
            | None -> ()

            return response
        }

    override _.GetStreamingResponseAsync(messages, options, ct) =
        let messages = Seq.toList messages

        let open' () =
            let live = inner.GetStreamingResponseAsync(messages, options, ct).GetAsyncEnumerator ct
            live, live.MoveNextAsync().AsTask()

        taskSeq {
            let! live, firstMore =
                task {
                    let first, pending = open' ()

                    try
                        let! more = pending
                        return first, more
                    with error ->
                        match! retryPath http settings ct error with
                        | None -> return raise error
                        | Some _ ->
                            do! first.DisposeAsync()
                            let! back = waitForModel http settings wait ct

                            if not back then
                                return raise error
                            else
                                let again, pending = open' ()
                                let! more = pending
                                return again, more
                }

            yield! streamFrom live firstMore
        }

/// The OpenAI client's retry policy without its retries of transport failures (an exception and no reply).
type private NoTransportRetry() =
    inherit ClientRetryPolicy()

    override _.ShouldRetry(message, error) =
        match error with
        | null -> base.ShouldRetry(message, error)
        | _ -> false

    override _.ShouldRetryAsync(message, error) =
        match error with
        | null -> base.ShouldRetryAsync(message, error)
        | _ -> ValueTask<bool>(false)

let chatClientWith (wait: ReloadWait) (http: HttpClient) (settings: Settings) : IChatClient =
    let openAi =
        OpenAIClient(
            ApiKeyCredential "lm-studio",
            OpenAIClientOptions(
                Endpoint = Uri settings.Endpoint,
                Transport = new HttpClientPipelineTransport(http),
                // The client keeps its retries for replies (429, 5xx), but not for transport failures: its quick ones
                // (three, a second or so apart) are no use against a dead server, and the retry below waits for the
                // model to be loaded again (#231).
                RetryPolicy = NoTransportRetry()
            )
        )

    // GenAI spans and metrics for every model call (prompt and reply included: local only). They cost nothing
    // unless Telemetry.export is listening, and they do not change the request. The retry sits inside the span
    // (added last, so innermost): one span covers both tries and carries an `llm.retry` event (#231).
    openAi
        .GetChatClient(settings.Model)
        .AsIChatClient()
        .AsBuilder()
        .UseOpenTelemetry(
            sourceName = Telemetry.chatSourceName,
            configure = fun telemetry -> telemetry.EnableSensitiveData <- true
        )
        .Use(fun inner -> new RetryingChatClient(inner, http, settings, wait) :> IChatClient)
        .Build()

let chatClient (http: HttpClient) (settings: Settings) : IChatClient = chatClientWith defaultReloadWait http settings

/// Thinking is always off (see the top of this file).
let private noThinking () = ReasoningOptions(Effort = ReasoningEffort.None)
/// Output cap for structured replies, unless the agent sets its own: a repetition loop (DECISIONS 8 Dec) runs to the end of
/// the context, so the cap ends it early.
let private maxJsonTokens = 3000

type Agent =
    {
        Name: string
        Inner: AIAgent
        Temperature: float32
        /// The most tokens a structured answer (runJson) may use.
        MaxTokens: int
        /// Whether runJson asks a second time when the answer cannot be read.
        AsksAgain: bool
    }

let agent (client: IChatClient) (name: string) (instructions: string) (temperature: float32) =
    let chatOptions =
        ChatOptions(Temperature = Nullable temperature, Reasoning = noThinking (), Instructions = instructions)

    { Name = name
      Inner = client.AsAIAgent(ChatClientAgentOptions(Name = name, ChatOptions = chatOptions))
      Temperature = temperature
      MaxTokens = maxJsonTokens
      AsksAgain = true }

let private usage (details: UsageDetails | null) =
    match details with
    | null -> None, None
    | details -> Option.ofNullable details.InputTokenCount, Option.ofNullable details.OutputTokenCount

/// The tokens of several calls added up: None when none of them reported.
let private totalUsage (calls: (UsageDetails | null) list) =
    let add (readings: int64 option list) =
        match List.choose id readings with
        | [] -> None
        | counts -> Some(List.sum counts)

    let each = calls |> List.map usage
    add (each |> List.map fst), add (each |> List.map snd)

/// The schema exactly as Schema.fs wrote it. Set through ChatOptions.ResponseFormat, Microsoft.Extensions.AI
/// rewrites it for OpenAI's strict mode and turns `maxItems` into a description, so LM Studio's grammar never saw
/// the array cap (spikes/phase1/schema_passthrough.fsx; DECISIONS 8 Dec). On the raw OpenAI options it is sent
/// as written; the client still fills temperature, reasoning and the token cap from ChatOptions.
let private responseFormat (schemaName: string) (schemaJson: string) : obj =
    OpenAI.Chat.ChatCompletionOptions(
        ResponseFormat =
            OpenAI.Chat.ChatResponseFormat.CreateJsonSchemaFormat(schemaName, BinaryData.FromString schemaJson)
    )

/// The length of the longest list anywhere in a JSON reply. (Tree recursion: depth is the reply's nesting.)
let rec private longestList (element: JsonElement) : int =
    match element.ValueKind with
    | JsonValueKind.Array -> element.EnumerateArray() |> Seq.map longestList |> Seq.fold max (element.GetArrayLength())
    | JsonValueKind.Object -> element.EnumerateObject() |> Seq.map (_.Value >> longestList) |> Seq.fold max 0
    | _ -> 0

/// A reply that parses but has a list at the schema's cap. With the cap in the grammar, a repetition loop ends
/// there and parses, so a full list counts as a loop.
let private loopCheck (text: string) value =
    use document = JsonDocument.Parse text

    if longestList document.RootElement >= Schema.maxItems then
        Error $"a list reached the cap of {Schema.maxItems} items (a repetition loop)"
    else
        Ok value

/// A reply with every list at the cap cut to its first copy of each item, so that only repeats go (#187).
let rec private dropRepeats (element: JsonElement) : JsonNode | null =
    match element.ValueKind with
    | JsonValueKind.Array ->
        let items = element.EnumerateArray() |> Seq.toList

        let kept =
            if items.Length < Schema.maxItems then
                items
            else
                items
                |> List.fold
                    (fun kept item ->
                        if kept |> List.exists (fun earlier -> JsonElement.DeepEquals(earlier, item)) then
                            kept
                        else
                            item :: kept)
                    []
                |> List.rev

        JsonArray(kept |> List.map dropRepeats |> List.toArray)
    | JsonValueKind.Object ->
        JsonObject(
            element.EnumerateObject()
            |> Seq.map (fun property -> KeyValuePair(property.Name, dropRepeats property.Value))
        )
    | _ -> JsonSerializer.SerializeToNode element

let private salvageOptions =
    JsonSerializerOptions(WriteIndented = true, Encoder = Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

/// A repetition loop's reply without the repeats (#187): each list at the cap keeps the first of its equal items. None for
/// a reply that does not parse, has no list at the cap, or is still at the cap without its repeats. The rest of such a
/// reply is whole: the grammar closes the list at the cap and the fields after it follow.
let salvageLoop (text: string) : string option =
    try
        use document = JsonDocument.Parse text

        if longestList document.RootElement < Schema.maxItems then
            None
        else
            match dropRepeats document.RootElement with
            | null -> None
            | node ->
                let salvaged = node.ToJsonString salvageOptions
                use again = JsonDocument.Parse salvaged

                if longestList again.RootElement < Schema.maxItems then Some salvaged else None
    with :? JsonException ->
        None

/// Structured output: the reply is grammar-constrained to `schemaJson`, then deserialised with Json.options.
/// A reply that does not parse, or has a list at the cap (in practice a repetition loop either way), is resampled once,
/// unless the agent does not ask again (`AsksAgain`: its caller has something to write instead, #292).
/// If the second reply fails too, a loop in either reply is kept without its repeats when that is enough (`salvageLoop`).
/// Returns the value, the raw text (for logs and repair prompts) and the call record (both attempts' time).
let runJson<'T> (chatAgent: Agent) (schemaName: string) (schemaJson: string) (prompt: string) (ct: CancellationToken) =
    task {
        let chatOptions =
            ChatOptions(
                Temperature = Nullable chatAgent.Temperature,
                Reasoning = noThinking (),
                RawRepresentationFactory = Func<IChatClient, obj>(fun _ -> responseFormat schemaName schemaJson),
                MaxOutputTokens = Nullable chatAgent.MaxTokens
            )

        let stopwatch = Stopwatch.StartNew()
        let read text = Json.deserialize<'T> text |> Result.bind (loopCheck text)

        let once () =
            task {
                let! response =
                    chatAgent.Inner.RunAsync(
                        prompt,
                        options = ChatClientAgentRunOptions(chatOptions),
                        cancellationToken = ct
                    )

                let text = response.Text

                let parsed =
                    read text
                    // The first line is for the reader (the server shows them only that); the rest for the logs.
                    |> Result.mapError (fun error ->
                        $"the storyteller's answer could not be read\n{chatAgent.Name}: {error}\n{text}")

                let retried =
                    match response.AdditionalProperties with
                    | null -> None
                    | properties ->
                        match properties.TryGetValue retriedKey with
                        | true, (:? string as path) -> Some path
                        | _ -> None

                return parsed, text, response.Usage, retried
            }

        let! first = once ()

        let firstResult, firstText, firstUsage, firstRetried = first
        let resampled = chatAgent.AsksAgain && Result.isError firstResult

        let! secondResult, secondText, usageDetails, secondRetried =
            if resampled then once () else Task.FromResult first

        let salvaged =
            match secondResult with
            | Ok _ -> None
            | Error _ ->
                [ secondText; firstText ]
                |> List.tryPick (fun reply ->
                    salvageLoop reply
                    |> Option.bind (fun kept -> read kept |> Result.toOption |> Option.map (fun value -> value, kept)))

        let result, text =
            match salvaged with
            | Some(value, kept) -> Ok value, kept
            | None -> secondResult, secondText

        // A resample's first call cost tokens too (#153): both attempts count, as the seconds do.
        let inputTokens, outputTokens =
            totalUsage (if resampled then [ firstUsage; usageDetails ] else [ usageDetails ])

        let record =
            { Agent = chatAgent.Name
              Seconds = stopwatch.Elapsed.TotalSeconds
              FirstTokenSeconds = None
              InputTokens = inputTokens
              OutputTokens = outputTokens
              Resampled = resampled
              Salvaged = salvaged.IsSome
              Retried = Option.orElse secondRetried firstRetried }

        return result, text, record
    }

/// `runJson`'s value alone. The error is its first line, which is for the reader; the rest went to the logs with the call.
let jsonAnswer<'T>
    (chatAgent: Agent)
    (schemaName: string)
    (schemaJson: string)
    (prompt: string)
    (ct: CancellationToken)
    =
    task {
        let! result, _, _ = runJson<'T> chatAgent schemaName schemaJson prompt ct
        return result |> Result.mapError (fun error -> error.Split('\n')[0])
    }

/// The odds of each word in `answers` in a chat completion: the first token's top_logprobs, with case and spacing
/// variants summed. None when the reply has no logprobs.
let parseOdds (answers: string list) (completion: string) =
    use doc = JsonDocument.Parse completion

    match doc.RootElement with
    | Prop "choices" (ArrayValue & choices) when choices.GetArrayLength() > 0 ->
        match choices[0] with
        | Prop "logprobs" (Prop "content" (ArrayValue & content)) when content.GetArrayLength() > 0 ->
            let tops = content[0].GetProperty("top_logprobs").EnumerateArray() |> Seq.toList

            let probability (answer: string) =
                tops
                |> List.sumBy (fun top ->
                    let token = top.GetProperty("token").GetString() |> Option.ofObj |> Option.defaultValue ""

                    if AnswerWords.isStartOf answer token then exp (top.GetProperty("logprob").GetDouble()) else 0.0)

            Some(answers |> List.map (fun answer -> answer, probability answer) |> Map.ofList)
        | _ -> None
    | _ -> None

/// POSTs a chat completion body: whether it succeeded, the reply text, and whether the call was retried after the
/// server went away (#231; `retryOnce`, the same wait as the chat client's). Each try has `limit` to answer in; the wait
/// for a model that is loaded again is not part of it.
let private postChat (http: HttpClient) (settings: Settings) (limit: TimeSpan) (body: string) (ct: CancellationToken) =
    retryOnce http settings defaultReloadWait ct (fun () ->
        task {
            use timed = CancellationTokenSource.CreateLinkedTokenSource ct
            timed.CancelAfter limit
            use content = new StringContent(body, Text.Encoding.UTF8, "application/json")

            use! response =
                http.PostAsync(settings.Endpoint.TrimEnd('/') + "/chat/completions", content, timed.Token)

            let! text = response.Content.ReadAsStringAsync(timed.Token)

            if response.StatusCode = Net.HttpStatusCode.BadRequest then
                return raise (BadRequestReply text)
            else
                return
                    response.IsSuccessStatusCode,
                    (if response.IsSuccessStatusCode then text else $"{int response.StatusCode}: {text}")
        })

/// POSTs a chat completion body and reads the reply. Error says why there is nothing (the HTTP status and reply, or the
/// exception). Beside it, why the call was retried, if it was (#231).
let private askChat http settings limit (body: string) (read: string -> Result<'T, string>) (ct: CancellationToken) =
    task {
        try
            let! (success, text), retried = postChat http settings limit body ct
            let shown = if text.Length > 400 then text.Substring(0, 400) + "..." else text

            return
                (if success then
                     read text |> Result.mapError (fun error -> $"{error}: {shown}")
                 else
                     Error $"HTTP {shown}"),
                retried
        with
        | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
        | error -> return Error error.Message, None
    }

/// One question at temperature 0 whose answer is one word, and the odds of each word in `answers` (see
/// firstWordOdds). `user` is the user turn's content: a string, or a list of content parts (text and images).
/// Error says why there are no odds (the HTTP status and reply, or the exception). Throws, before the call, on answers
/// that could not be read (AnswerWords.check).
let private oddsOfFirstWord
    (http: HttpClient)
    (settings: Settings)
    (limit: TimeSpan)
    (agentName: string)
    (system: string)
    (user: obj)
    (answers: string list)
    (ct: CancellationToken)
    =
    task {
        AnswerWords.check answers
        let stopwatch = Stopwatch.StartNew()

        let body =
            JsonSerializer.Serialize
                {| model = settings.Model
                   temperature = 0
                   max_tokens = 2
                   reasoning_effort = "none"
                   logprobs = true
                   top_logprobs = 10
                   messages =
                    [| {| role = "system"
                          content = (system :> obj) |}
                       {| role = "user"; content = user |} |] |}

        let! odds, retried =
            askChat http settings limit body (parseOdds answers >> Result.requireSome "no logprobs in the reply") ct

        return
            odds,
            { callRecord agentName stopwatch.Elapsed.TotalSeconds with
                Retried = retried }
    }

/// The most time that one side question gets. It is one word: a second, or a few while a picture is drawn;
/// far longer only when the model is loaded or serves another run first.
let private oddsLimit = TimeSpan.FromSeconds 120.0

/// One plain-text question at temperature 0 whose answer is one word, and the odds of each word in `answers`,
/// read from the first token's top_logprobs with case and spacing variants summed (Holly's first_word_odds,
/// docs/holly-lessons.md). A direct HTTP call: the Agent Framework does not surface logprobs, and the cassette
/// records at the HTTP layer anyway. None on any failure or when no logprobs come back; the caller must then keep
/// its default. The odds are not normalised: the caller sees how much of the mass the answers hold. A model that has not
/// answered within `limit` counts as a failure (#594): the client's own limit, ten minutes, is a turn's whole patience.
let firstWordOddsWithin
    (limit: TimeSpan)
    (http: HttpClient)
    (settings: Settings)
    (agentName: string)
    (system: string)
    (user: string)
    (answers: string list)
    (ct: CancellationToken)
    =
    task {
        let! odds, record = oddsOfFirstWord http settings limit agentName system (user :> obj) answers ct
        return Result.toOption odds, record
    }

/// `firstWordOddsWithin` the time that a side question gets.
let firstWordOdds (http: HttpClient) = firstWordOddsWithin oddsLimit http

/// A structured reply with its tokens' odds (the story judge, docs/evals.md "Story-quality judge").
type JsonReply =
    {
        Text: string
        /// Each generated token with its top alternatives (trimmed token text -> probability, variants summed).
        Tokens: (string * Map<string, float>) list
        CompletionTokens: int option
    }

/// The content, the tokens' top logprobs and the completion token count from a chat completion. Tokens are empty
/// when the reply has no logprobs.
let parseJsonReply (completion: string) : Result<JsonReply, string> =
    try
        use doc = JsonDocument.Parse completion

        match doc.RootElement with
        | Prop "choices" (ArrayValue & choices) when choices.GetArrayLength() > 0 ->
            let choice = choices[0]

            let text =
                match choice with
                | Prop "message" (Prop "content" content) when content.ValueKind = JsonValueKind.String ->
                    content.GetString() |> Option.ofObj |> Option.defaultValue ""
                | _ -> ""

            let tokens =
                match choice with
                | Prop "logprobs" (Prop "content" (ArrayValue & content)) ->
                    [ for position in content.EnumerateArray() do
                          let token =
                              position.GetProperty("token").GetString() |> Option.ofObj |> Option.defaultValue ""

                          let tops =
                              match position with
                              | Prop "top_logprobs" (ArrayValue & tops) ->
                                  [ for top in tops.EnumerateArray() ->
                                        (top.GetProperty("token").GetString() |> Option.ofObj |> Option.defaultValue "")
                                            .Trim(),
                                        exp (top.GetProperty("logprob").GetDouble()) ]
                                  |> List.groupBy fst
                                  |> List.map (fun (word, pairs) -> word, List.sumBy snd pairs)
                                  |> Map.ofList
                              | _ -> Map.empty

                          token, tops ]
                | _ -> []

            let completionTokens =
                match doc.RootElement with
                | Prop "usage" (Prop "completion_tokens" count) when count.ValueKind = JsonValueKind.Number ->
                    Some(count.GetInt32())
                | _ -> None

            Ok
                { Text = text
                  Tokens = tokens
                  CompletionTokens = completionTokens }
        | _ -> Error "no choices in the reply"
    with error ->
        Error error.Message

/// One structured question at temperature 0 with thinking off, the reply grammar-constrained to `schemaJson`, with
/// every token's top logprobs (Holly's judges: `json_schema` strict works in LM Studio). A direct HTTP call: the
/// Agent Framework does not surface logprobs. Error says why there is no reply (the HTTP status and reply, or the
/// exception). Returns the seconds taken as well.
let jsonWithLogprobs
    (http: HttpClient)
    (settings: Settings)
    (system: string)
    (user: string)
    (schemaName: string)
    (schemaJson: string)
    (maxTokens: int)
    (ct: CancellationToken)
    =
    task {
        let stopwatch = Stopwatch.StartNew()

        let body =
            JsonSerializer.Serialize
                {| model = settings.Model
                   temperature = 0
                   max_tokens = maxTokens
                   reasoning_effort = "none"
                   logprobs = true
                   top_logprobs = 10
                   response_format =
                    {| ``type`` = "json_schema"
                       json_schema =
                        {| name = schemaName
                           strict = true
                           schema = Nodes.JsonNode.Parse schemaJson |} |}
                   messages = [| {| role = "system"; content = system |}; {| role = "user"; content = user |} |] |}

        let! reply, _ = askChat http settings Timeout.InfiniteTimeSpan body parseJsonReply ct
        return reply, stopwatch.Elapsed.TotalSeconds
    }

/// A data URL for a PNG, as the OpenAI image content part takes it.
let private pngDataUrl (png: byte array) = "data:image/png;base64," + Convert.ToBase64String png

/// firstWordOdds about pictures (the image judge, docs/evals.md § 3): the user turn is each PNG, then the question.
/// Needs a model loaded with its vision projector (Gemma 4's mmproj in LM Studio). Error says why there are no odds.
let firstWordOddsSeeing
    (http: HttpClient)
    (settings: Settings)
    (agentName: string)
    (system: string)
    (pngs: byte array list)
    (user: string)
    (answers: string list)
    (ct: CancellationToken)
    =
    let images =
        pngs
        |> List.map (fun png ->
            {| ``type`` = "image_url"
               image_url = {| url = pngDataUrl png |} |}
            :> obj)

    let parts = Array.ofList (images @ [ {| ``type`` = "text"; text = user |} :> obj ])

    oddsOfFirstWord http settings Timeout.InfiniteTimeSpan agentName system (parts :> obj) answers ct

/// One item of streamed prose: a text delta with the seconds since the call started, `Capped` if the stream was
/// stopped at the cap, then the total when it ends.
type StreamItem =
    | Delta of text: string * at: float
    | Capped of deltas: int
    | Finished of seconds: float

/// Output cap for streamed prose, in deltas. LM Studio streams one token per delta (in the compass cassette every
/// narration's completion_tokens is its deltas + 1); the longest narration there is 197 deltas (an Engine test checks
/// the headroom against the cassette). A repetition loop at temperature 0.9 would otherwise run
/// to the end of the context. Counted here, not sent as max_tokens: that would change every recorded request body
/// (the cassette's key), and stopping the enumeration disposes the HTTP response, which ends the generation.
let maxProseDeltas = 1200

/// Streamed prose: deltas as they come, then `Finished`; `Capped` before it when the stream reached
/// `maxProseDeltas` (the rest is never read). `streamRecord` builds the call record from them.
let stream (chatAgent: Agent) (prompt: string) (ct: CancellationToken) =
    taskSeq {
        let stopwatch = Stopwatch.StartNew()

        let deltas =
            chatAgent.Inner.RunStreamingAsync(prompt, cancellationToken = ct)
            |> TaskSeq.map _.Text
            |> TaskSeq.filter (String.IsNullOrEmpty >> not)
            |> TaskSeq.indexed
            |> TaskSeq.truncate (maxProseDeltas + 1)

        for index, text in deltas do
            if index < maxProseDeltas then
                yield Delta(text, stopwatch.Elapsed.TotalSeconds)
            else
                yield Capped maxProseDeltas

        yield Finished stopwatch.Elapsed.TotalSeconds
    }

let streamRecord (agentName: string) (firstTokenSeconds: float option) (seconds: float) =
    { callRecord agentName seconds with
        FirstTokenSeconds = firstTokenSeconds }
