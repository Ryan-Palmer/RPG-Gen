// Live check that LM Studio now enforces `maxItems` on the app's own path (Llm.runJson through the Agent
// Framework), after the response format moved to the raw OpenAI options (schema_passthrough.fsx). Asks for a
// dozen items under a cap of 3, three times, and once under the real cap of 16 to see the loop guard fire.
// Run (Gemma loaded, after dotnet build RPGGen.slnx): dotnet fsi spikes/phase1/array_cap_live.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Engine

type Colours = { Colours: string list }

let schema (cap: int) =
    """{"type":"object","properties":{"Colours":{"type":"array","items":{"type":"string"},"maxItems":"""
    + string cap
    + """}},"required":["Colours"],"additionalProperties":false}"""

let http = new HttpClient()
let client = Llm.chatClient http Llm.defaults
let agent = Llm.agent client "Probe" "You answer in JSON." 0.4f

let ask cap (prompt: string) =
    task {
        let! result, text, record = Llm.runJson<Colours> agent "Colours" (schema cap) prompt CancellationToken.None

        let shown =
            match result with
            | Ok value -> $"Ok, {value.Colours.Length} items"
            | Error error -> "Error: " + (error.Split '\n').[0]

        return $"cap {cap}: {shown}; resampled {record.Resampled}; reply {text.Length} chars"
    }

let lines =
    [ 3, "List twelve different colours."
      3, "List twelve different colours."
      3, "List twelve different colours."
      16, "List twenty different colours." ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (cap, prompt) -> ask cap prompt)
    |> TaskSeq.toListAsync
    |> _.GetAwaiter().GetResult()

lines |> List.iter (printfn "%s")
