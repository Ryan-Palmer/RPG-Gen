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

let chatClient (http: HttpClient) (s: Settings) : IChatClient =
    let openAi =
        OpenAIClient(
            ApiKeyCredential "lm-studio",
            OpenAIClientOptions(Endpoint = Uri s.Endpoint, Transport = new HttpClientPipelineTransport(http))
        )

    openAi.GetChatClient(s.Model).AsIChatClient()

let chatOptions (temperature: float32) =
    ChatOptions(Temperature = Nullable temperature, Reasoning = ReasoningOptions(Effort = ReasoningEffort.None))

type Agent =
    { Name: string
      Inner: AIAgent
      Temperature: float32 }

let agent (client: IChatClient) (name: string) (instructions: string) (temperature: float32) =
    let o = chatOptions temperature
    o.Instructions <- instructions

    { Name = name
      Inner = client.AsAIAgent(ChatClientAgentOptions(Name = name, ChatOptions = o))
      Temperature = temperature }

let private usage (u: UsageDetails | null) =
    match u with
    | null -> None, None
    | u -> Option.ofNullable u.InputTokenCount, Option.ofNullable u.OutputTokenCount

/// Output cap for structured replies. The largest real Resolver reply in the baselines was about 1,100 tokens;
/// a repetition loop (DECISIONS 8 Dec) runs to the end of the context, so the cap ends it early.
let maxJsonTokens = 3000

/// Structured output: the reply is grammar-constrained to `schemaJson`, then deserialised with Json.options.
/// A reply that does not parse (in practice a repetition loop cut off by the token cap) is resampled once.
/// Returns the value, the raw text (for logs and repair prompts) and the call record (both attempts' time).
let runJson<'T> (a: Agent) (schemaName: string) (schemaJson: string) (prompt: string) (ct: CancellationToken) =
    task {
        let o = chatOptions a.Temperature
        o.ResponseFormat <- ChatResponseFormat.ForJsonSchema(JsonDocument.Parse(schemaJson).RootElement, schemaName)
        o.MaxOutputTokens <- Nullable maxJsonTokens
        let sw = Stopwatch.StartNew()

        let once () =
            task {
                let! r = a.Inner.RunAsync(prompt, options = ChatClientAgentRunOptions(o), cancellationToken = ct)
                let text = r.Text
                return Json.deserialize<'T> text |> Result.mapError (fun e -> $"{e}\n{text}"), text, r.Usage
            }

        let! first = once ()

        let! result, text, u =
            match first with
            | Error _, _, _ -> once ()
            | ok -> Task.FromResult ok

        let inp, out = usage u

        let record =
            { Agent = a.Name
              Seconds = sw.Elapsed.TotalSeconds
              FirstTokenSeconds = None
              InputTokens = inp
              OutputTokens = out
              Resampled = (match first with
                           | Error _, _, _ -> true
                           | _ -> false) }

        return result, text, record
    }

/// One plain-text question at temperature 0 whose answer is one word, and the odds of each word in `answers`,
/// read from the first token's top_logprobs with case and spacing variants summed (Holly's first_word_odds,
/// docs/holly-lessons.md). A direct HTTP call: the Agent Framework does not surface logprobs, and the cassette
/// records at the HTTP layer anyway. None on any failure or when no logprobs come back; the caller must then keep
/// its default. The odds are not normalised: the caller sees how much of the mass the answers hold.
let firstWordOdds
    (http: HttpClient)
    (s: Settings)
    (agentName: string)
    (system: string)
    (user: string)
    (answers: string list)
    (ct: CancellationToken)
    =
    task {
        let sw = Stopwatch.StartNew()

        let body =
            JsonSerializer.Serialize
                {| model = s.Model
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
                    use! resp = http.PostAsync(s.Endpoint.TrimEnd('/') + "/chat/completions", content, ct)
                    let! text = resp.Content.ReadAsStringAsync(ct)

                    if not resp.IsSuccessStatusCode then
                        return None
                    else
                        use doc = JsonDocument.Parse text
                        let choice = doc.RootElement.GetProperty("choices")[0]

                        match choice.TryGetProperty "logprobs" with
                        | true, lp when lp.ValueKind = JsonValueKind.Object ->
                            match lp.TryGetProperty "content" with
                            | true, c when c.ValueKind = JsonValueKind.Array && c.GetArrayLength() > 0 ->
                                let tops = c[0].GetProperty("top_logprobs").EnumerateArray() |> Seq.toList

                                let p (answer: string) =
                                    tops
                                    |> List.sumBy (fun t ->
                                        let w = t.GetProperty("token").GetString() |> Option.ofObj |> Option.defaultValue ""
                                        let w = w.Trim().ToUpperInvariant()
                                        // The whole word, or a piece of it at least two letters long ("RO" of "ROLL").
                                        if w <> "" && answer.StartsWith w && (w = answer || w.Length >= 2) then
                                            exp (t.GetProperty("logprob").GetDouble())
                                        else
                                            0.0)

                                return Some(answers |> List.map (fun a -> a, p a) |> Map.ofList)
                            | _ -> return None
                        | _ -> return None
                with
                | :? OperationCanceledException as e when ct.IsCancellationRequested -> return raise e
                | _ -> return None
            }

        let record =
            { Agent = agentName
              Seconds = sw.Elapsed.TotalSeconds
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
let stream (a: Agent) (prompt: string) (ct: CancellationToken) =
    taskSeq {
        let sw = Stopwatch.StartNew()

        for update in a.Inner.RunStreamingAsync(prompt, cancellationToken = ct) do
            let t = update.Text

            if not (String.IsNullOrEmpty t) then
                yield Delta(t, sw.Elapsed.TotalSeconds)

        yield Finished sw.Elapsed.TotalSeconds
    }

let streamRecord (agentName: string) (firstTokenSeconds: float option) (seconds: float) =
    { Agent = agentName
      Seconds = seconds
      FirstTokenSeconds = firstTokenSeconds
      InputTokens = None
      OutputTokens = None
      Resampled = false }
