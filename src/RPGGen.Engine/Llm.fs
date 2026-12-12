/// Agent Framework over LM Studio's OpenAI-compatible Chat Completions endpoint (Phase 0, S1).
/// Thinking is always off (Gemma 4 otherwise spends the budget reasoning). Structured output uses
/// hand-built schemas (Schema.fs) because RunAsync<T> cannot describe F# unions.
module RPGGen.Engine.Llm

open System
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
    }

let chatClient (http: HttpClient) (settings: Settings) : IChatClient =
    let openAi =
        OpenAIClient(
            ApiKeyCredential "lm-studio",
            OpenAIClientOptions(Endpoint = Uri settings.Endpoint, Transport = new HttpClientPipelineTransport(http))
        )

    // GenAI spans and metrics for every model call (prompt and reply included: local only). They cost nothing
    // unless Telemetry.export is listening, and they do not change the request.
    openAi
        .GetChatClient(settings.Model)
        .AsIChatClient()
        .AsBuilder()
        .UseOpenTelemetry(
            sourceName = Telemetry.chatSourceName,
            configure = fun telemetry -> telemetry.EnableSensitiveData <- true
        )
        .Build()

/// Thinking is always off (see the top of this file).
let private noThinking () = ReasoningOptions(Effort = ReasoningEffort.None)

type Agent =
    { Name: string
      Inner: AIAgent
      Temperature: float32 }

let agent (client: IChatClient) (name: string) (instructions: string) (temperature: float32) =
    let chatOptions =
        ChatOptions(Temperature = Nullable temperature, Reasoning = noThinking (), Instructions = instructions)

    { Name = name
      Inner = client.AsAIAgent(ChatClientAgentOptions(Name = name, ChatOptions = chatOptions))
      Temperature = temperature }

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

/// Output cap for structured replies. The largest real Resolver reply in the baselines was about 1,100 tokens;
/// a repetition loop (DECISIONS 8 Dec) runs to the end of the context, so the cap ends it early.
let maxJsonTokens = 3000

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
/// there and parses (a dozen identical CreateItems would become world state), so a full list counts as a loop.
/// No real page has used more than 10 ops (4,922 pages, 8 Dec).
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

/// A repetition loop's reply without the repeats (#187), or None. A reply whose list reached the cap and whose
/// repeats (items equal to an earlier item in the same list) bring every list back under the cap. Gemma's loops repeat
/// one op exactly (compass-trouble s2 p9: `MoveCharacter bram` to where the party stands, 14 times after the ops the
/// beat needs), and the rest of such a reply is whole: the grammar closes the list at the cap and the fields after it
/// follow. None for a reply that does not parse, has no list at the cap, or is still at the cap without its repeats.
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
/// A reply that does not parse, or has a list at the cap (in practice a repetition loop either way), is resampled once.
/// If the second reply fails too, a loop in either reply is kept without its repeats when that is enough
/// (`salvageLoop`, #187: both samples looped on the same page in three saved dev runs, failing the turn).
/// Returns the value, the raw text (for logs and repair prompts) and the call record (both attempts' time).
let runJson<'T> (chatAgent: Agent) (schemaName: string) (schemaJson: string) (prompt: string) (ct: CancellationToken) =
    task {
        let chatOptions =
            ChatOptions(
                Temperature = Nullable chatAgent.Temperature,
                Reasoning = noThinking (),
                RawRepresentationFactory = Func<IChatClient, obj>(fun _ -> responseFormat schemaName schemaJson),
                MaxOutputTokens = Nullable maxJsonTokens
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
                        $"the {chatAgent.Name}'s answer could not be read\n{error}\n{text}")

                return parsed, text, response.Usage
            }

        let! first = once ()

        let firstResult, firstText, firstUsage = first
        let resampled = Result.isError firstResult

        let! secondResult, secondText, usageDetails = if resampled then once () else Task.FromResult first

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
              Salvaged = salvaged.IsSome }

        return result, text, record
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
                    let token = token.Trim().ToUpperInvariant()
                    // The whole word, or a piece of it at least two letters long ("RO" of "ROLL").
                    if token <> "" && answer.StartsWith token && (token = answer || token.Length >= 2) then
                        exp (top.GetProperty("logprob").GetDouble())
                    else
                        0.0)

            Some(answers |> List.map (fun answer -> answer, probability answer) |> Map.ofList)
        | _ -> None
    | _ -> None

/// One question at temperature 0 whose answer is one word, and the odds of each word in `answers` (see
/// firstWordOdds). `user` is the user turn's content: a string, or a list of content parts (text and images).
/// Error says why there are no odds (the HTTP status and reply, or the exception).
let private oddsOfFirstWord
    (http: HttpClient)
    (settings: Settings)
    (agentName: string)
    (system: string)
    (user: obj)
    (answers: string list)
    (ct: CancellationToken)
    =
    task {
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

        let! odds =
            task {
                try
                    use content = new StringContent(body, Text.Encoding.UTF8, "application/json")
                    use! response = http.PostAsync(settings.Endpoint.TrimEnd('/') + "/chat/completions", content, ct)
                    let! text = response.Content.ReadAsStringAsync(ct)

                    let shown = if text.Length > 400 then text.Substring(0, 400) + "..." else text

                    return
                        if not response.IsSuccessStatusCode then
                            Error $"HTTP {int response.StatusCode}: {shown}"
                        else
                            match parseOdds answers text with
                            | Some odds -> Ok odds
                            | None -> Error $"no logprobs in the reply: {shown}"
                with
                | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
                | error -> return Error error.Message
            }

        let record =
            { Agent = agentName
              Seconds = stopwatch.Elapsed.TotalSeconds
              FirstTokenSeconds = None
              InputTokens = None
              OutputTokens = None
              Resampled = false
              Salvaged = false }

        return odds, record
    }

/// One plain-text question at temperature 0 whose answer is one word, and the odds of each word in `answers`,
/// read from the first token's top_logprobs with case and spacing variants summed (Holly's first_word_odds,
/// docs/holly-lessons.md). A direct HTTP call: the Agent Framework does not surface logprobs, and the cassette
/// records at the HTTP layer anyway. None on any failure or when no logprobs come back; the caller must then keep
/// its default. The odds are not normalised: the caller sees how much of the mass the answers hold.
let firstWordOdds
    (http: HttpClient)
    (settings: Settings)
    (agentName: string)
    (system: string)
    (user: string)
    (answers: string list)
    (ct: CancellationToken)
    =
    task {
        let! odds, record = oddsOfFirstWord http settings agentName system (user :> obj) answers ct
        return Result.toOption odds, record
    }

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

        let! reply =
            task {
                try
                    use content = new StringContent(body, Text.Encoding.UTF8, "application/json")
                    use! response = http.PostAsync(settings.Endpoint.TrimEnd('/') + "/chat/completions", content, ct)
                    let! text = response.Content.ReadAsStringAsync(ct)
                    let shown = if text.Length > 400 then text.Substring(0, 400) + "..." else text

                    return
                        if response.IsSuccessStatusCode then
                            parseJsonReply text |> Result.mapError (fun error -> $"{error}: {shown}")
                        else
                            Error $"HTTP {int response.StatusCode}: {shown}"
                with
                | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
                | error -> return Error error.Message
            }

        return reply, stopwatch.Elapsed.TotalSeconds
    }

/// A data URL for a PNG, as the OpenAI image content part takes it.
let pngDataUrl (png: byte array) = "data:image/png;base64," + Convert.ToBase64String png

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

    oddsOfFirstWord http settings agentName system (parts :> obj) answers ct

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
    { Agent = agentName
      Seconds = seconds
      FirstTokenSeconds = firstTokenSeconds
      InputTokens = None
      OutputTokens = None
      Resampled = false
      Salvaged = false }
