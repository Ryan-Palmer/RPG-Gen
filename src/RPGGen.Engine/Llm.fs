/// Agent Framework over LM Studio's OpenAI-compatible Chat Completions endpoint (Phase 0, S1).
/// Thinking is always off (Gemma 4 otherwise spends the budget reasoning). Structured output uses
/// hand-built schemas (Schema.fs) because RunAsync<T> cannot describe F# unions.
module RPGGen.Engine.Llm

open System
open System.Diagnostics
open System.Net.Http
open System.Text.Json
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
    { Agent: string
      Seconds: float
      FirstTokenSeconds: float option
      InputTokens: int64 option
      OutputTokens: int64 option
      /// The first reply did not parse and was resampled (counted by the evals).
      Resampled: bool }

let chatClient (http: HttpClient) (settings: Settings) : IChatClient =
    let openAi =
        OpenAIClient(
            ApiKeyCredential "lm-studio",
            OpenAIClientOptions(Endpoint = Uri settings.Endpoint, Transport = new HttpClientPipelineTransport(http))
        )

    openAi.GetChatClient(settings.Model).AsIChatClient()

/// Thinking is always off (see the top of this file).
let private noThinking () = ReasoningOptions(Effort = ReasoningEffort.None)

type Agent =
    { Name: string
      Inner: AIAgent
      Temperature: float32 }

let agent (client: IChatClient) (name: string) (instructions: string) (temperature: float32) =
    let chatOptions = ChatOptions(Temperature = Nullable temperature, Reasoning = noThinking (), Instructions = instructions)

    { Name = name
      Inner = client.AsAIAgent(ChatClientAgentOptions(Name = name, ChatOptions = chatOptions))
      Temperature = temperature }

let private usage (details: UsageDetails | null) =
    match details with
    | null -> None, None
    | details -> Option.ofNullable details.InputTokenCount, Option.ofNullable details.OutputTokenCount

/// Output cap for structured replies. The largest real Resolver reply in the baselines was about 1,100 tokens;
/// a repetition loop (DECISIONS 8 Dec) runs to the end of the context, so the cap ends it early.
let maxJsonTokens = 3000

/// Structured output: the reply is grammar-constrained to `schemaJson`, then deserialised with Json.options.
/// A reply that does not parse (in practice a repetition loop cut off by the token cap) is resampled once.
/// Returns the value, the raw text (for logs and repair prompts) and the call record (both attempts' time).
let runJson<'T> (chatAgent: Agent) (schemaName: string) (schemaJson: string) (prompt: string) (ct: CancellationToken) =
    task {
        let chatOptions =
            ChatOptions(
                Temperature = Nullable chatAgent.Temperature,
                Reasoning = noThinking (),
                ResponseFormat = ChatResponseFormat.ForJsonSchema(JsonDocument.Parse(schemaJson).RootElement, schemaName),
                MaxOutputTokens = Nullable maxJsonTokens
            )
        let stopwatch = Stopwatch.StartNew()

        let once () =
            task {
                let! response = chatAgent.Inner.RunAsync(prompt, options = ChatClientAgentRunOptions(chatOptions), cancellationToken = ct)
                let text = response.Text
                return Json.deserialize<'T> text |> Result.mapError (fun error -> $"{error}\n{text}"), text, response.Usage
            }

        let! first = once ()

        let! result, text, usageDetails =
            match first with
            | Error _, _, _ -> once ()
            | ok -> Task.FromResult ok

        let inputTokens, outputTokens = usage usageDetails

        let record =
            { Agent = chatAgent.Name
              Seconds = stopwatch.Elapsed.TotalSeconds
              FirstTokenSeconds = None
              InputTokens = inputTokens
              OutputTokens = outputTokens
              Resampled = (let firstResult, _, _ = first in Result.isError firstResult) }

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
        let stopwatch = Stopwatch.StartNew()

        let body =
            JsonSerializer.Serialize
                {| model = settings.Model
                   temperature = 0
                   max_tokens = 2
                   reasoning_effort = "none"
                   logprobs = true
                   top_logprobs = 10
                   messages = [| {| role = "system"; content = system |}; {| role = "user"; content = user |} |] |}

        let! odds =
            task {
                try
                    use content = new StringContent(body, Text.Encoding.UTF8, "application/json")
                    use! response = http.PostAsync(settings.Endpoint.TrimEnd('/') + "/chat/completions", content, ct)
                    let! text = response.Content.ReadAsStringAsync(ct)

                    return if response.IsSuccessStatusCode then parseOdds answers text else None
                with
                | :? OperationCanceledException as cancelled when ct.IsCancellationRequested -> return raise cancelled
                | _ -> return None
            }

        let record =
            { Agent = agentName
              Seconds = stopwatch.Elapsed.TotalSeconds
              FirstTokenSeconds = None
              InputTokens = None
              OutputTokens = None
              Resampled = false }

        return odds, record
    }

/// One item of streamed prose: a text delta with the seconds since the call started, then the total when it ends.
type StreamItem =
    | Delta of text: string * at: float
    | Finished of seconds: float

/// Streamed prose: deltas as they come, then `Finished`. `streamRecord` builds the call record from them.
let stream (chatAgent: Agent) (prompt: string) (ct: CancellationToken) =
    taskSeq {
        let stopwatch = Stopwatch.StartNew()

        for update in chatAgent.Inner.RunStreamingAsync(prompt, cancellationToken = ct) do
            let text = update.Text

            if not (String.IsNullOrEmpty text) then
                yield Delta(text, stopwatch.Elapsed.TotalSeconds)

        yield Finished stopwatch.Elapsed.TotalSeconds
    }

let streamRecord (agentName: string) (firstTokenSeconds: float option) (seconds: float) =
    { Agent = agentName
      Seconds = seconds
      FirstTokenSeconds = firstTokenSeconds
      InputTokens = None
      OutputTokens = None
      Resampled = false }
