// Spike S1: Agent Framework over LM Studio.
// Questions: thinking off through ChatOptions? F# records/unions as structured output?
// Streaming time-to-first-token and tokens/s; framework overhead vs raw HTTP; prompt-cache reuse.
open System
open System.Diagnostics
open System.Net.Http
open System.Text
open System.Text.Json
open System.Text.Json.Serialization
open System.ClientModel
open System.ClientModel.Primitives
open Microsoft.Extensions.AI
open Microsoft.Agents.AI
open global.OpenAI

let endpoint = "http://127.0.0.1:1234/v1"
let model = "google/gemma-4-26b-a4b-qat"

// ---- capture request bodies so we can see what actually reaches LM Studio
let mutable lastRequestBody = ""

type CaptureHandler() =
    inherit DelegatingHandler(new HttpClientHandler())

    member private _.BaseSend(req, ct) = base.SendAsync(req, ct)

    override this.SendAsync(req, ct) =
        task {
            if not (isNull req.Content) then
                let! body = req.Content.ReadAsStringAsync(ct)
                lastRequestBody <- body
            return! this.BaseSend(req, ct)
        }

let http = new HttpClient(new CaptureHandler(), Timeout = TimeSpan.FromMinutes 5.0)

let openAi =
    OpenAIClient(
        ApiKeyCredential "unused",
        OpenAIClientOptions(Endpoint = Uri endpoint, Transport = new HttpClientPipelineTransport(http))
    )

// ---- timing middleware on IChatClient
type TimingChatClient(inner: IChatClient) =
    inherit DelegatingChatClient(inner)
    member val Log = ResizeArray<string>()
    member private _.BaseGet(m, o, ct) = base.GetResponseAsync(m, o, ct)

    override this.GetResponseAsync(messages, options, ct) =
        task {
            let sw = Stopwatch.StartNew()
            let! r = this.BaseGet(messages, options, ct)
            let u = r.Usage

            this.Log.Add(
                sprintf "call %.0f ms, in %A out %A" sw.Elapsed.TotalMilliseconds u.InputTokenCount u.OutputTokenCount
            )

            return r
        }

let baseClient = openAi.GetChatClient(model).AsIChatClient()
let timing = new TimingChatClient(baseClient)

let noThinking (temp: float32) =
    ChatOptions(Temperature = Nullable temp, Reasoning = ReasoningOptions(Effort = ReasoningEffort.None))

let agent name instructions temp =
    (timing :> IChatClient)
        .AsAIAgent(ChatClientAgentOptions(Name = name, ChatOptions = (noThinking temp |> fun o -> o.Instructions <- instructions; o)))

// ---- F# types for structured output
type Tavern = { Name: string; Keeper: string; Rumour: string }

[<JsonConverter(typeof<JsonStringEnumConverter>)>]
type Ability =
    | Str = 0
    | Dex = 1
    | Con = 2
    | Int = 3
    | Wis = 4
    | Cha = 5

type Check =
    | NoRoll of reason: string
    | AbilityCheck of ability: Ability * skill: string * dc: int

type Interpretation = { Actor: string; Intent: string; Check: Check }

let fsOptions =
    JsonFSharpOptions.Default().WithUnionExternalTag().WithUnionNamedFields().WithUnionUnwrapRecordCases().ToJsonSerializerOptions()

let time label (f: unit -> System.Threading.Tasks.Task<'a>) =
    task {
        let sw = Stopwatch.StartNew()
        let! r = f ()
        printfn "  [%s] %.0f ms" label sw.Elapsed.TotalMilliseconds
        return r
    }

let section s = printfn "\n=== %s" s

[<EntryPoint>]
let main _ =
    task {
        // Warm up (model already loaded; first call can include prompt-cache misses)
        let warm = agent "warm" "Reply with one word." 0.2f
        let! _ = warm.RunAsync("hello")

        // A. record via RunAsync<T>
        section "A. F# record via RunAsync<T>"
        let a = agent "tavern" "You invent fantasy details. Be brief." 0.7f

        for i in 1..3 do
            let! r = time $"record #{i}" (fun () -> a.RunAsync<Tavern>("Invent a tavern for a mountain town."))
            printfn "  %A" r.Result

        let body = JsonDocument.Parse(lastRequestBody).RootElement
        printfn "  request has reasoning_effort: %b" (body.TryGetProperty("reasoning_effort") |> fst)

        if body.TryGetProperty("reasoning_effort") |> fst then
            printfn "  reasoning_effort = %s" (body.GetProperty("reasoning_effort").GetRawText())

        printfn "  response_format = %s" (body.GetProperty("response_format").GetRawText().Substring(0, 400))

        // B. union via RunAsync<T> with FSharp.SystemTextJson options
        section "B. F# union via RunAsync<T> + FSharp.SystemTextJson"
        let interp =
            agent "interpreter" "Classify the player's action for a D&D 5e game. Pick a DC from 5,10,15,20,25. Use NoRoll for talking, looking or trivial acts." 0.2f

        let actions =
            [ "Mira tries to climb the slick cliff in the rain"
              "Bram asks the innkeeper about rumours"
              "Mira picks the lock on the strongbox" ]

        for act in actions do
            try
                let! r = time "union" (fun () -> interp.RunAsync<Interpretation>($"Party: Mira (rogue), Bram (fighter). Action: {act}", serializerOptions = fsOptions))
                printfn "  %A" r.Result
            with e ->
                printfn "  FAILED: %s" (e.Message.Split('\n')[0])
                printfn "  raw request schema: %s" (JsonDocument.Parse(lastRequestBody).RootElement.GetProperty("response_format").GetRawText())

        // B2. union with a hand-built schema, deserialised with FSharp.SystemTextJson
        section "B2. F# union via hand-built schema"
        let schemaJson = """{"type":"object","additionalProperties":false,"required":["Actor","Intent","Check"],
          "properties":{"Actor":{"type":"string","enum":["Mira","Bram"]},"Intent":{"type":"string"},
          "Check":{"oneOf":[
            {"type":"object","additionalProperties":false,"required":["NoRoll"],"properties":{"NoRoll":{"type":"object","additionalProperties":false,"required":["reason"],"properties":{"reason":{"type":"string"}}}}},
            {"type":"object","additionalProperties":false,"required":["AbilityCheck"],"properties":{"AbilityCheck":{"type":"object","additionalProperties":false,"required":["ability","skill","dc"],"properties":{"ability":{"type":"string","enum":["Str","Dex","Con","Int","Wis","Cha"]},"skill":{"type":"string"},"dc":{"type":"integer","enum":[5,10,15,20,25]}}}}}
          ]}}}"""
        let fmt = ChatResponseFormat.ForJsonSchema(JsonDocument.Parse(schemaJson).RootElement, "Interpretation")
        let o2 = noThinking 0.2f
        o2.ResponseFormat <- fmt
        let runOpts = ChatClientAgentRunOptions(o2)
        for act in actions do
            let! r = time "union-hand" (fun () -> interp.RunAsync($"Party: Mira (rogue), Bram (fighter). Action: {act}", options = runOpts))
            try printfn "  %A" (JsonSerializer.Deserialize<Interpretation>(r.Text, fsOptions))
            with e -> printfn "  FAILED %s on %s" e.Message r.Text

        // C. streaming narration
        section "C. Streaming narration"
        let narrator =
            agent "narrator" "You are the narrator of an illustrated fantasy storybook. Write vivid, warm prose in second person plural. About 120 words." 0.9f

        for i in 1..2 do
            let sw = Stopwatch.StartNew()
            let mutable first = 0.0
            let mutable chars = 0
            let sb = StringBuilder()

            let e =
                narrator
                    .RunStreamingAsync("Mira climbs the slick cliff and reaches the ledge, scraped but alive. Narrate.")
                    .GetAsyncEnumerator()

            let mutable go = true

            while go do
                let! ok = e.MoveNextAsync()

                if ok then
                    let t = e.Current.Text

                    if not (String.IsNullOrEmpty t) then
                        if first = 0.0 then first <- sw.Elapsed.TotalMilliseconds
                        chars <- chars + t.Length
                        sb.Append(t) |> ignore
                else
                    go <- false

            let total = sw.Elapsed.TotalMilliseconds
            let words = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Length
            printfn "  stream #%d: first text %.0f ms, total %.0f ms, %d words (~%.0f words/s after first)" i first total words (float words / ((total - first) / 1000.0))

            if i = 1 then printfn "  ---\n  %s\n  ---" (sb.ToString().Replace("\n", "\n  "))

        // D. prompt-cache reuse: long shared prefix, different suffixes
        section "D. Prompt cache reuse"
        let bible = String.replicate 120 "The kingdom of Vael lies between grey mountains and a cold sea; its people distrust magic and keep old oaths. "
        let pre = agent "cache" ("World bible:\n" + bible) 0.2f

        for q in [ "Name the capital."; "Name a river."; "Name a god." ] do
            let! r = time $"cached-prefix '{q}'" (fun () -> pre.RunAsync(q))
            ()

        // E. raw HTTP baseline for the same structured call as A
        section "E. Raw HTTP baseline"
        let rawBody =
            """{"model":"google/gemma-4-26b-a4b-qat","reasoning_effort":"none","temperature":0.7,
                "messages":[{"role":"system","content":"You invent fantasy details. Be brief."},{"role":"user","content":"Invent a tavern for a mountain town."}],
                "response_format":{"type":"json_schema","json_schema":{"name":"t","strict":true,"schema":{"type":"object","properties":{"name":{"type":"string"},"keeper":{"type":"string"},"rumour":{"type":"string"}},"required":["name","keeper","rumour"],"additionalProperties":false}}}}"""

        let raw = new HttpClient()

        for i in 1..3 do
            let! resp =
                time $"raw #{i}" (fun () ->
                    raw.PostAsync(endpoint + "/chat/completions", new StringContent(rawBody, Encoding.UTF8, "application/json")))

            resp.EnsureSuccessStatusCode() |> ignore

        section "Timing middleware log"
        timing.Log |> Seq.iter (printfn "  %s")
        return 0
    }
    |> _.Result
