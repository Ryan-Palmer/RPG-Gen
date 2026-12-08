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

/// Streamed prose. Yields text deltas; `onDone` receives the call record when the stream ends.
let stream (a: Agent) (prompt: string) (onDone: CallRecord -> unit) (ct: CancellationToken) =
    taskSeq {
        let sw = Stopwatch.StartNew()
        let mutable first = None

        for update in a.Inner.RunStreamingAsync(prompt, cancellationToken = ct) do
            let t = update.Text

            if not (String.IsNullOrEmpty t) then
                if first.IsNone then
                    first <- Some sw.Elapsed.TotalSeconds

                yield t

        onDone
            { Agent = a.Name
              Seconds = sw.Elapsed.TotalSeconds
              FirstTokenSeconds = first
              InputTokens = None
              OutputTokens = None
              Resampled = false }
    }
