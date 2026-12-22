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
        let reply = JsonDocument.Parse(line).RootElement

        {| Time = DateTime.Parse(reply.GetProperty("time").GetString())
           Finish = reply.GetProperty("finish").GetString()
           Tokens = reply.GetProperty("tokens").GetInt32()
           Refused = reply.GetProperty("refused").GetBoolean()
           Chars = reply.GetProperty("reply").GetString().Length |})

let kept = replies |> Array.filter (fun reply -> not reply.Refused && reply.Finish = "stop")
let keptTokens = kept |> Array.map _.Tokens |> Array.sort
let perToken = kept |> Array.map (fun reply -> float reply.Chars / float reply.Tokens) |> Array.min

printfn
    "replies %d, kept %d: tokens max %d; reply chars max %d; chars per token min %.2f"
    replies.Length
    kept.Length
    (Array.last keptTokens)
    (kept |> Array.map _.Chars |> Array.max)
    perToken

for low, high in [ 0, 700; 701, 1000; 1001, 1500; 1501, 2999; 3000, 3000 ] do
    let keptHere, refusedHere =
        replies
        |> Array.filter (fun reply -> reply.Tokens >= low && reply.Tokens <= high)
        |> Array.partition (fun reply -> not reply.Refused && reply.Finish = "stop")

    printfn "  %4d-%4d tokens: %d kept, %d refused" low high keptHere.Length refusedHere.Length

for reply in replies |> Array.filter (fun reply -> reply.Finish = "length") do
    printfn "  cut off at %s, %d tokens" (reply.Time.ToString "HH:mm:ss") reply.Tokens

let entries =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          for line in File.ReadAllLines(Path.Combine(folder, "pages.jsonl")) do
              if line.Trim() <> "" then
                  match Json.deserialize<Scorecard.SavedPage> line with
                  | Ok saved ->
                      match saved.Page.Chronicle with
                      | Some chronicle -> yield chronicle.ThesePages.Length + chronicle.WholeStory.Length
                      | None -> ()
                  | Error error -> failwith error ]

printfn
    "kept entries in saved runs: %d, account plus whole story at most %d chars"
    entries.Length
    (List.fold max 0 entries)

// Tokens generated for these replies: today, and under a cap with and without the second ask of a cut-off answer.
// A reply already cut off is one line per ask, so it is capped once; one that finished would now be cut and asked again.
let today = replies |> Array.sumBy _.Tokens

for cap in [ 600; 800; 1000 ] do
    let cost (asks: int) =
        replies
        |> Array.sumBy (fun reply ->
            if reply.Tokens <= cap then reply.Tokens
            elif reply.Finish = "length" then cap
            else cap * asks)

    printfn
        "cap %4d: %d replies over it; tokens today %d, with the second ask %d, without %d"
        cap
        (replies |> Array.filter (fun reply -> reply.Tokens > cap) |> Array.length)
        today
        (cost 2)
        (cost 1)

// An answer with both texts at their limits, and the JSON around them, at the fewest characters per token seen. Not a
// hard bound: tidyChronicle refuses a whole story over its limit, but only trims a longer account of the new pages.
let longest = TablePrompts.maxThesePages + 1600 + 60

printfn
    "an answer with both texts at their limits: %d chars, about %.0f tokens"
    longest
    (float longest / perToken)
