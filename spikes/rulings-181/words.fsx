// #181: answer-word candidates for the tend and cure questions, on probe lines only (design § 4 step 0).
// Prints each candidate's answer mass and top answer in both orders.
#load "../refs.fsx"
open System.Net.Http
open System.Text.Json
open RPGGen.Engine

let http = new HttpClient()

let odds (system: string) (user: string) (answers: string list) =
    let body =
        JsonSerializer.Serialize
            {| model = "google/gemma-4-26b-a4b-qat"; temperature = 0; max_tokens = 2; reasoning_effort = "none"
               logprobs = true; top_logprobs = 10
               messages = [| {| role = "system"; content = system |}; {| role = "user"; content = user |} |] |}
    use content = new StringContent(body, System.Text.Encoding.UTF8, "application/json")
    let text = http.PostAsync("http://127.0.0.1:1234/v1/chat/completions", content).Result.Content.ReadAsStringAsync().Result
    Llm.parseOdds (answers |> List.map _.ToUpperInvariant()) text |> Option.get

let question (head: string) (order: (string * string) list) =
    let lines = order |> List.map (fun (word, text) -> $"{word}: {text}") |> String.concat "\n"
    let words = order |> List.map fst |> String.concat ", "
    $"{head}\n{lines}\nAnswer with one word: {words}."

let show label system head (options: (string * string) list) =
    for order in [ options; List.rev options ] do
        let found = odds system (question head order) (List.map fst order)
        let text = found |> Map.toList |> List.map (fun (word, p) -> $"{word} {p:F3}") |> String.concat ", "
        printfn "%-28s mass %.3f | %s" label (Map.values found |> Seq.sum) text

let tendHead intent = $"Action: {intent}\nWhom does Odo tend in this action?"
let tend intent (korga, garrick, other) =
    [ korga, "Korga, a blunt hill barbarian"; garrick, "Garrick, a hired sword, a steady fighter"
      other, "nobody in particular, several at once, or someone else" ]

// for intent in [ "Odo kneels between the two fallen men and bandages Garrick's leg"
//                 "Odo presses a cloth to the barbarian's wound" ] do
//     printfn "== tend: %s" intent
//     show "upper" Prompts.tendRule (tendHead intent) (tend intent ("KORGA", "GARRICK", "OTHER"))
//     show "title" Prompts.tendRule (tendHead intent) (tend intent ("Korga", "Garrick", "Other"))
//     show "lower" Prompts.tendRule (tendHead intent) (tend intent ("korga", "garrick", "other"))
// 
// let cureHead intent = $"Action: {intent}\nShen is poisoned and hurt. What does Tamsin's Lay on Hands do?"
// for intent in [ "Tamsin places her palm on Shen's chest"; "Tamsin draws the venom out of Shen"; "Tamsin closes Shen's wounds" ] do
//     printfn "== cure: %s" intent
//     for cure, heal in [ "CURE", "HEAL"; "Cure", "Heal"; "POISON", "HEAL"; "PURGE", "HEAL"; "Purge", "Heal"; "Poison", "Wounds" ] do
//         show $"{cure}/{heal}" Prompts.cureRule (cureHead intent)
//             [ cure, "end Shen's poisoning"; heal, "restore Shen's hit points" ]

printfn "== tend labels (off-set lines only)"
for intent in [ "Odo kneels between the two fallen men and bandages Garrick's leg"
                "Odo presses a cloth to the barbarian's wound"
                "Odo checks on both of them"
                "Odo tends the sellsword" ] do
    printfn "-- %s" intent
    for labels in [ ("1", "2", "3"); ("1", "2", "OTHER"); ("1", "2", "0"); ("A1", "B2", "C3") ] do
        show $"{labels}" Prompts.tendRule (tendHead intent) (tend intent labels)
