// #181: the raw first tokens of the stabilise and cure questions (the probe found their answer mass near 0).
#load "../refs.fsx"
open System.Net.Http
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let http = new HttpClient()

let raw (system: string) (user: string) =
    let body =
        JsonSerializer.Serialize
            {| model = "google/gemma-4-26b-a4b-qat"; temperature = 0; max_tokens = 12; reasoning_effort = "none"
               logprobs = true; top_logprobs = 10
               messages = [| {| role = "system"; content = system |}; {| role = "user"; content = user |} |] |}
    use content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
    let text = http.PostAsync("http://127.0.0.1:1234/v1/chat/completions", content).Result.Content.ReadAsStringAsync().Result
    use doc = JsonDocument.Parse text
    let choice = doc.RootElement.GetProperty("choices")[0]
    printfn "reply: %s" (choice.GetProperty("message").GetProperty("content").GetString())
    let first = choice.GetProperty("logprobs").GetProperty("content")[0]
    for top in first.GetProperty("top_logprobs").EnumerateArray() do
        printfn "  %A %.3f" (top.GetProperty("token").GetString()) (exp (top.GetProperty("logprob").GetDouble()))

let items = RulingsSet.probes
for item in items |> List.filter (fun item -> item.Ruling = "stabilise" || item.Ruling = "cure") do
    let world = Fixtures.world item.Fixture
    match Pipeline.rulingQuestion world item.Action with
    | Some(rule, options, wording, _) ->
        for order in Prompts.rulingOrders options do
            printfn "==== %s\n--- system:\n%s\n--- user:\n%s" item.Ruling rule (wording order)
            raw rule (wording order)
    | None -> printfn "not asked"
