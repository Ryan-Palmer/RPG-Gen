/// The chronicler's token cap (#292), over saved data; no model. What the kept answers used, and what the cap saves.
/// Usage: dotnet fsi spikes/phase6/chronicle_cap.fsx <replies.jsonl> <saved story folder>...
/// (the replies: one line per chronicler reply from the server logs, not committed: they are story text).
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Engine
open RPGGen.Eval
let replies =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.map (fun line ->
        let r = JsonDocument.Parse(line).RootElement
        {| Time = DateTime.Parse(r.GetProperty("time").GetString()); Finish = r.GetProperty("finish").GetString()
           Tokens = (let t = r.GetProperty("tokens") in if t.ValueKind = JsonValueKind.Number then t.GetInt32() else -1); Whole = (let w = r.GetProperty("wholeLength") in if w.ValueKind = JsonValueKind.Number then w.GetInt32() else -1)
           Refused = r.GetProperty("refused").GetBoolean(); Chars = r.GetProperty("reply").GetString().Length |})
let kept = replies |> Array.filter (fun r -> not r.Refused && r.Finish = "stop" && r.Tokens >= 0)
printfn "without a token count: %d" (replies |> Array.filter (fun r -> r.Tokens < 0) |> Array.length)
printfn "replies %d, kept %d: tokens max %d, p99 %d; reply chars max %d; chars per token min %.2f" replies.Length kept.Length (kept |> Array.map _.Tokens |> Array.max) (kept |> Array.map _.Tokens |> Array.sort |> fun a -> a[a.Length * 99 / 100]) (kept |> Array.map _.Chars |> Array.max) (kept |> Array.map (fun r -> float r.Chars / float r.Tokens) |> Array.min)
for low, high in [ 0, 700; 701, 1000; 1001, 1500; 1501, 2999; 3000, 3000 ] do
    let group = replies |> Array.filter (fun r -> r.Tokens >= low && r.Tokens <= high)
    printfn "  %4d-%4d tokens: %d kept, %d refused" low high (group |> Array.filter (fun r -> not r.Refused && r.Finish = "stop") |> Array.length) (group |> Array.filter (fun r -> r.Refused || r.Finish <> "stop") |> Array.length)
for r in replies |> Array.filter (fun r -> r.Finish = "length") do printfn "  cut off at %s, %d tokens" (r.Time.ToString "HH:mm:ss") r.Tokens
let entries =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
        for line in File.ReadAllLines(Path.Combine(folder, "pages.jsonl")) do
          if line.Trim() <> "" then
            match Json.deserialize<Scorecard.SavedPage> line with
            | Ok saved -> match saved.Page.Chronicle with Some c -> yield c.ThesePages.Length + c.WholeStory.Length | None -> ()
            | Error e -> failwith e ]
printfn "kept entries in saved runs: %d, account plus whole story at most %d chars" entries.Length (List.fold max 0 entries)
// Tokens generated for these replies: today, and under a cap with and without the second ask of a cut-off answer.
// A reply already cut off is one line per ask, so it is capped once; one that finished would now be cut and asked again.
let today = replies |> Array.sumBy _.Tokens
for cap in [ 600; 800; 1000 ] do
    let cost (again: int) =
        replies |> Array.sumBy (fun r -> if r.Tokens <= cap then r.Tokens elif r.Finish = "length" then cap else cap * again)
    printfn "cap %4d: %d refused-or-unread cut; tokens today %d, with the second ask %d, without %d" cap (replies |> Array.filter (fun r -> r.Tokens > cap) |> Array.length) today (cost 2) (cost 1)
// An answer with both texts at their limits, and the JSON around them, at the fewest characters per token seen. Not a
// hard bound: tidyChronicle refuses a whole story over its limit, but only trims a longer account of the new pages.
let perToken = kept |> Array.map (fun r -> float r.Chars / float r.Tokens) |> Array.min
let longest = TablePrompts.maxThesePages + 1600 + 60
printfn "an answer with both texts at their limits: %d chars, about %.0f tokens" longest (float longest / perToken)
