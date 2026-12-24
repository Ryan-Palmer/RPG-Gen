/// Traces, metrics and logs for a local OpenTelemetry viewer (the Aspire Dashboard; `docs/evals.md` is still the measure
/// of quality).
/// Every turn is a span with one child per stage (interpret, the side questions, mechanics, resolve, repair,
/// narrate), tagged with what that stage decided; model calls add their own GenAI spans under them
/// (Llm.chatClient). Nothing is recorded unless a listener is attached (`export`, or the DM screen's `listen`), so tests
/// pay nothing; an eval story run listens (#259: each story's calls.jsonl), so its spans and tags are made.
module RPGGen.Engine.Telemetry

open System
open System.Collections.Generic
open System.Diagnostics
open System.Threading.Tasks
open Microsoft.Extensions.Logging
open OpenTelemetry
open OpenTelemetry.Logs
open OpenTelemetry.Metrics
open OpenTelemetry.Resources
open OpenTelemetry.Trace

/// Our spans. Model calls use `chatSourceName`.
let sourceName = "RPGGen"

/// Microsoft.Extensions.AI's GenAI spans for each model call (prompts and replies included).
let chatSourceName = "RPGGen.Llm"

let private source = new ActivitySource(sourceName)

/// A span that may not exist (no listener): tag it freely, dispose it to end it.
type Span(activity: Activity | null) =
    member _.Tag(key: string, value: obj) =
        match activity with
        | null -> ()
        | activity -> activity.SetTag(key, value) |> ignore

    /// Mark the span failed, with the reason.
    member _.Fail(reason: string) =
        match activity with
        | null -> ()
        | activity -> activity.SetStatus(ActivityStatusCode.Error, reason) |> ignore

    interface IDisposable with
        member _.Dispose() =
            match activity with
            | null -> ()
            | activity -> activity.Dispose()

/// Start a span named `name`, a child of whatever span is current.
let span (name: string) = new Span(source.StartActivity name)

/// The tag that marks a span of the DM's plans (#238): it and every span under it name hidden state in their questions
/// and failures, so the DM screen blanks them unless the spoilers are asked for.
let spoilerTag = "rpggen.spoiler"

/// A span of the DM's plans (the plot step, the arc writer): `span`, tagged `spoilerTag`.
let spoilerSpan (name: string) =
    let made = span name
    made.Tag(spoilerTag, "true")
    made

/// A record's exception by its type alone: its message can hold anything (a path, a model's reply), and the console has
/// it whole.
type private WithoutExceptionText() =
    inherit BaseProcessor<LogRecord>()

    override _.OnEnd record =
        match record.Exception with
        | null -> ()
        | error ->
            let kind = KeyValuePair<string, obj | null>("exception.type", string (error.GetType()))

            record.Attributes <-
                match record.Attributes with
                | null -> [| kind |]
                | attributes -> [| yield! attributes; kind |]

            record.Exception <- null

let private resourceOf (serviceName: string) = ResourceBuilder.CreateDefault().AddService serviceName

/// Send what `logging` hears to an OTLP endpoint, each record with the trace id of the span it is made under.
let exportLogs (serviceName: string) (endpoint: Uri) (logging: ILoggingBuilder) =
    logging.AddOpenTelemetry(fun options ->
        options.IncludeFormattedMessage <- true

        options
            .SetResourceBuilder(resourceOf serviceName)
            .AddProcessor(new WithoutExceptionText())
            .AddOtlpExporter(fun exporter -> exporter.Endpoint <- endpoint)
        |> ignore)
    |> ignore

/// Send our spans, our messages (Log) and the model-call spans to an OTLP endpoint (the Aspire Dashboard listens on
/// http://127.0.0.1:4317). Dispose the result to flush and stop.
/// Metrics too: the model calls' token usage and duration (Microsoft.Extensions.AI's GenAI metrics).
let export (serviceName: string) (endpoint: Uri) : IDisposable =
    let resource = resourceOf serviceName

    let traces =
        Sdk
            .CreateTracerProviderBuilder()
            .SetResourceBuilder(resource)
            .AddSource(sourceName, chatSourceName)
            .AddOtlpExporter(fun options -> options.Endpoint <- endpoint)
            .Build()

    let metrics =
        Sdk
            .CreateMeterProviderBuilder()
            .SetResourceBuilder(resource)
            .AddMeter(chatSourceName)
            .AddOtlpExporter(fun options -> options.Endpoint <- endpoint)
            .Build()

    let logs = LoggerFactory.Create(exportLogs serviceName endpoint)
    let sending = Log.sendTo (logs.CreateLogger serviceName)

    { new IDisposable with
        member _.Dispose() =
            sending.Dispose()
            // Side by side: with no viewer each gives up only after some seconds.
            Parallel.Invoke(logs.Dispose, traces.Dispose, metrics.Dispose) }

/// The endpoint from the standard OTEL_EXPORTER_OTLP_ENDPOINT variable, if set.
let endpointFromEnvironment () =
    Environment.GetEnvironmentVariable "OTEL_EXPORTER_OTLP_ENDPOINT"
    |> Option.ofObj
    |> Option.filter (String.IsNullOrWhiteSpace >> not)
    |> Option.map Uri
