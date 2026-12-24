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
open System.Diagnostics.Metrics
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

/// The spans of the work around the model's: pictures, voices, waits, new music, speech to text (#463). A source of their own,
/// so the DM screen and calls.jsonl (which hear `sourceName`) stay as they are, and they are no step's time.
let workSourceName = "RPGGen.Work"

let private source = new ActivitySource(sourceName)
let private workSource = new ActivitySource(workSourceName)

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

/// Start a span of the work around the model's. No names, ids of people or words in it or its tags: they say how long, of
/// what kind.
let workSpan (name: string) = new Span(workSource.StartActivity name)

/// `workSpan`, linked to the runs that it waits for.
let linkedSpan (name: string) (runs: ActivityContext list) =
    new Span(
        workSource.StartActivity(
            name,
            ActivityKind.Internal,
            ActivityContext(),
            [],
            runs |> List.filter ((<>) (ActivityContext())) |> List.map (fun run -> ActivityLink run)
        )
    )

/// The current span and those around it, innermost first.
let private around () =
    Option.ofObj Activity.Current
    |> List.unfold (Option.map (fun span -> span, Option.ofObj span.Parent))

/// Tag the nearest span named `name` around this work with the seconds since it began.
let tagElapsed (name: string) (key: string) =
    around ()
    |> List.tryFind (fun span -> span.OperationName = name)
    |> Option.iter (fun span ->
        span.SetTag(key, Math.Round((DateTime.UtcNow - span.StartTimeUtc).TotalSeconds, 2)) |> ignore)

/// The tag that marks a span of the DM's plans (#238): it and every span under it name hidden state in their questions
/// and failures, so the DM screen blanks them unless the spoilers are asked for.
let spoilerTag = "rpggen.spoiler"

/// A span of the DM's plans (the plot step, the arc writer): `span`, tagged `spoilerTag`.
let spoilerSpan (name: string) =
    let made = span name
    made.Tag(spoilerTag, "true")
    made

// ---------- Metrics (#463) ----------
// Aspire shows them; nothing is measured while nobody listens. A tag names a step, never a story.

let private meter = new Meter(sourceName)

/// Seconds, in steps that tell a side question from a page. The library's own are for milliseconds.
let private seconds (name: string) (description: string) =
    let bounds =
        [| 0.1
           0.25
           0.5
           1.0
           2.0
           3.0
           5.0
           7.5
           10.0
           15.0
           20.0
           30.0
           45.0
           60.0
           90.0
           120.0
           180.0 |]

    meter.CreateHistogram<float>(name, "s", description, [], InstrumentAdvice(HistogramBucketBoundaries = bounds))

let private stepDuration =
    seconds "rpggen.step.duration" "How long each step of a page takes, by its span's name"

/// From the page being ready to its picture (#463).
let timeToPicture = seconds "rpggen.page.time_to_picture" "From a page being ready to its picture"

/// From the page being ready to the first sound of its reading.
let timeToFirstSound =
    seconds "rpggen.page.time_to_first_sound" "From a page being ready to the first sound of its reading"

let private readyKey = "rpggen.ready"

/// The page of the current run is ready for its reader now: `sinceReady` counts from here.
let pageReady () =
    match Activity.Current with
    | null -> ()
    | run -> run.SetCustomProperty(readyKey, Stopwatch.GetTimestamp())

/// Record the seconds since the run's page was ready. Nothing for a run whose page was not (the last page's picture,
/// drawn before the next turn).
let sinceReady (measure: Histogram<float>) =
    around ()
    |> List.tryPick (fun span ->
        match span.GetCustomProperty readyKey with
        | :? int64 as ready -> Some ready
        | _ -> None)
    |> Option.iter (fun ready -> measure.Record(Stopwatch.GetElapsedTime(ready).TotalSeconds))

/// Each of our spans is a step: its time is measured as it ends.
type private StepTimes() =
    inherit BaseProcessor<Activity>()

    override _.OnEnd span =
        if span.Source.Name = sourceName then
            stepDuration.Record(span.Duration.TotalSeconds, KeyValuePair("rpggen.step", box span.OperationName))

/// The instruments of .NET's own meter that show the app's memory; the rest are dropped.
let private memoryInstruments =
    set
        [ "dotnet.process.memory.working_set"
          "dotnet.gc.last_collection.memory.committed_size"
          "dotnet.gc.last_collection.heap.size" ]

let private runtimeMeter = "System.Runtime"

/// Metrics are read and sent this often (the library's own is a minute, too long to catch a picture's memory).
let private metricsEvery = TimeSpan.FromSeconds 15.0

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
/// Metrics too: the model calls' token usage and duration (Microsoft.Extensions.AI's GenAI metrics), the steps' times, the
/// waits for a page's picture and sound, the memory of the card (Gpu.gauge) and of the app.
let export (serviceName: string) (endpoint: Uri) : IDisposable =
    let resource = resourceOf serviceName

    let traces =
        Sdk
            .CreateTracerProviderBuilder()
            .SetResourceBuilder(resource)
            // Every span: a web request's own, the parent of a wait before a turn, is not sent and would drop it.
            .SetSampler(AlwaysOnSampler())
            .AddSource(sourceName, workSourceName, chatSourceName)
            .AddProcessor(new StepTimes())
            .AddOtlpExporter(fun options -> options.Endpoint <- endpoint)
            .Build()

    let metrics =
        Sdk
            .CreateMeterProviderBuilder()
            .SetResourceBuilder(resource)
            .AddMeter(sourceName, chatSourceName, runtimeMeter)
            .AddView(fun instrument ->
                if instrument.Meter.Name = runtimeMeter && not (memoryInstruments.Contains instrument.Name) then
                    MetricStreamConfiguration.Drop
                else
                    null)
            .AddOtlpExporter(fun options reader ->
                options.Endpoint <- endpoint

                reader.PeriodicExportingMetricReaderOptions.ExportIntervalMilliseconds <-
                    int metricsEvery.TotalMilliseconds)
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
