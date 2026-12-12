// #181: raw first tokens for one tend wording (title case) on the probe line that names Garrick.
#load "../refs.fsx"
open System.Net.Http
open System.Text.Json
open RPGGen.Engine
let http = new HttpClient()
let raw (user: string) =
    let body =
        JsonSerializer.Serialize
            {| model = "google/gemma-4-26b-a4b-qat"; temperature = 0; max_tokens = 6; reasoning_effort = "none"
               logprobs = true; top_logprobs = 10
               messages = [| {| role = "system"; content = Prompts.tendRule |}; {| role = "user"; content = user |} |] |}
    use content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
    let text = http.PostAsync("http://127.0.0.1:1234/v1/chat/completions", content).Result.Content.ReadAsStringAsync().Result
    use doc = JsonDocument.Parse text
    let choice = doc.RootElement.GetProperty("choices")[0]
    printfn "reply: %A" (choice.GetProperty("message").GetProperty("content").GetString())
    for top in (choice.GetProperty("logprobs").GetProperty("content")[0]).GetProperty("top_logprobs").EnumerateArray() do
        printfn "  %A %.3f" (top.GetProperty("token").GetString()) (exp (top.GetProperty("logprob").GetDouble()))
for words in [ "Korga", "Garrick", "Other"; "korga", "garrick", "other" ] do
    let k, g, o = words
    raw $"Action: Odo kneels between the two fallen men and bandages Garrick's leg\nWhom does Odo tend in this action?\n{k}: Korga, a blunt hill barbarian\n{g}: Garrick, a hired sword, a steady fighter\n{o}: nobody in particular, several at once, or someone else\nAnswer with one word: {k}, {g}, {o}."
