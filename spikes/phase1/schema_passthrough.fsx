// Does our JSON schema reach LM Studio as written? Microsoft.Extensions.AI's OpenAI client rewrites
// ChatOptions.ResponseFormat schemas for OpenAI's strict mode, which moves `maxItems` into a "description"
// string, so LM Studio's grammar never sees the cap (the 8 Dec op-loop mystery in DECISIONS). This compares the
// request body sent the usual way with one whose response format is set on the raw OpenAI options through
// ChatOptions.RawRepresentationFactory. No model call: a handler captures the body and returns a canned reply.
// Run: dotnet fsi spikes/phase1/schema_passthrough.fsx (after dotnet build RPGGen.slnx)
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/System.Memory.Data.dll"

open System
open System.Net
open System.Net.Http
open System.Text
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open Microsoft.Extensions.AI
open Microsoft.Agents.AI
open RPGGen.Engine

type Capture() =
    inherit HttpMessageHandler()
    member val Bodies: string list = [] with get, set

    override handler.SendAsync(request, _) =
        task {
            let! body = request.Content.ReadAsStringAsync()
            handler.Bodies <- handler.Bodies @ [ body ]
            let reply = """{"id":"x","object":"chat.completion","created":0,"model":"m","choices":[{"index":0,"message":{"role":"assistant","content":"{\"Things\":[]}"},"finish_reason":"stop"}]}"""
            return new HttpResponseMessage(HttpStatusCode.OK, Content = new StringContent(reply, Encoding.UTF8, "application/json"))
        }

let schemaJson = """{"type":"object","properties":{"Things":{"type":"array","items":{"type":"string"},"maxItems":3}},"required":["Things"],"additionalProperties":false}"""

let sentSchema (body: string) =
    use document = JsonDocument.Parse body
    document.RootElement.GetProperty("response_format").GetProperty("json_schema").GetProperty("schema").GetRawText()

let send (options: ChatOptions) =
    let capture = new Capture()
    let client = Llm.chatClient (new HttpClient(capture)) Llm.defaults
    let agent = client.AsAIAgent(ChatClientAgentOptions(Name = "probe"))
    agent.RunAsync("List things.", options = ChatClientAgentRunOptions(options)).GetAwaiter().GetResult() |> ignore
    capture.Bodies |> List.last |> sentSchema

let usual (name: string) (schema: string) =
    send (ChatOptions(ResponseFormat = ChatResponseFormat.ForJsonSchema(JsonDocument.Parse(schema).RootElement, name)))

let raw (name: string) (schema: string) =
    send (
        ChatOptions(
            RawRepresentationFactory =
                Func<IChatClient, obj>(fun _ ->
                    OpenAI.Chat.ChatCompletionOptions(
                        ResponseFormat = OpenAI.Chat.ChatResponseFormat.CreateJsonSchemaFormat(name, BinaryData.FromString schema)
                    )
                    |> box)
        )
    )

/// Every place two JSON trees differ, as "path: left | right".
let rec differences (path: string) (left: JsonElement) (right: JsonElement) : string list =
    match left.ValueKind, right.ValueKind with
    | JsonValueKind.Object, JsonValueKind.Object ->
        let names (element: JsonElement) = element.EnumerateObject() |> Seq.map _.Name |> Set.ofSeq
        let all = Set.union (names left) (names right)
        [ for name in all do
              match left.TryGetProperty name, right.TryGetProperty name with
              | (true, leftValue), (true, rightValue) -> yield! differences $"{path}.{name}" leftValue rightValue
              | (true, leftValue), _ -> yield $"{path}.{name}: {leftValue.GetRawText()} | (absent)"
              | _, (true, rightValue) -> yield $"{path}.{name}: (absent) | {rightValue.GetRawText()}"
              | _ -> () ]
    | JsonValueKind.Array, JsonValueKind.Array when left.GetArrayLength() = right.GetArrayLength() ->
        Seq.zip (left.EnumerateArray()) (right.EnumerateArray())
        |> Seq.indexed
        |> Seq.collect (fun (index, (leftItem, rightItem)) -> differences $"{path}[{index}]" leftItem rightItem)
        |> Seq.toList
    | _ when left.GetRawText() = right.GetRawText() -> []
    | _ -> [ $"{path}: {left.GetRawText()} | {right.GetRawText()}" ]

let report (name: string) (schema: string) =
    let original = JsonDocument.Parse(schema).RootElement
    let check label (sent: string) =
        let found = differences "$" original (JsonDocument.Parse(sent).RootElement)
        let lastName (line: string) = (line.Split ':').[0].Split '.' |> Array.last
        let kinds = found |> List.map lastName |> List.countBy id
        printfn "%s, %s: %d differences %A" name label found.Length kinds
        found |> List.truncate 2 |> List.iter (printfn "    %s")
    check "usual" (usual name schema)
    check "raw" (raw name schema)

report "Things" schemaJson
// The real schemas, as `RPGGen.Eval dump .run/dump-new` wrote them.
report "Resolution" (System.IO.File.ReadAllText "I:/Repos/RPGGen/.run/dump-new/resolution.schema.json")
report "Interpretation" (System.IO.File.ReadAllText "I:/Repos/RPGGen/.run/dump-new/interpretation.schema.json")
