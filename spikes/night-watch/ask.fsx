// The rest question with a watch in the line, before and after (docs/design/night-watch.md). Gemma, through gpu.sh, after a build:
//   dotnet fsi spikes/night-watch/ask.fsx <evals/runs> <list of pages.jsonl of stories> <report in .run>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let runs, stories, report =
    match fsi.CommandLineArgs with
    | [| _; runs; stories; report |] -> runs, stories, report
    | _ -> failwith "ask.fsx <evals/runs> <stories> <report>"

let parsed (path: string) = JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, path))).RootElement

let seen =
    [ for part in (parsed "../../evals/mechanics/watches.json").GetProperty("parts").EnumerateObject() do
          for line in part.Value.EnumerateArray() ->
              line.GetProperty("id").GetString(), (if part.Name = "night" then "LONG" else "NO"), line.GetProperty("lines").EnumerateArray() |> Seq.head |> _.GetString() ]

let fresh =
    [ for line in (parsed "fresh.json").EnumerateArray() ->
          line.GetProperty("id").GetString(), line.GetProperty("want").GetString(), line.GetProperty("line").GetString() ]

/// Every saved line with a watch in it that the rest question is asked of. Not the sheet that is kept blind.
let saved =
    Directory.GetFiles(runs, "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.append (File.ReadLines stories)
    |> Seq.filter (fun path -> not (Regex.IsMatch(path, @"sheet-?2(?!\d)")))
    |> Seq.collect File.ReadLines
    |> Seq.collect (fun line -> Regex.Matches(line, "\"Input\":\\s*(\"(?:[^\"\\\\]|\\\\.)*\")") |> Seq.map (fun found -> found.Groups[1].Value))
    |> Seq.distinct
    |> Seq.map (fun text -> JsonSerializer.Deserialize<string> text |> Option.ofObj |> Option.defaultValue "")
    |> Seq.filter (fun text -> Mechanics.mayRest text && Regex.IsMatch(text, @"\b(?:watch|guard|lookout|sentry|awake|sits? up)", RegexOptions.IgnoreCase))
    |> Seq.mapi (fun index text -> sprintf "saved-%03d" (index + 1), "", text)
    |> List.ofSeq

let http = new HttpClient()

/// As the question was before.
let before (input: string) (order: string list) =
    let options =
        Map
            [ "LONG", "the party sleeps for the night (a long rest) in this action"
              "SHORT", "the party rests for about an hour (a short rest) in this action"
              "NO", "nobody rests in this action" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"
    let words = String.Join(", ", order)
    $"Does the party rest in this action?\nAction: {input}\n{lines}\nAnswer with one word: {words}."

let ask question input =
    let odds =
        [ for order in QuestionPrompts.restOrders ->
              (Llm.firstWordOdds http Llm.defaults "restcheck" QuestionPrompts.restRule (question input order) [ "LONG"; "SHORT"; "NO" ] CancellationToken.None).Result
              |> fst ]

    let long =
        odds
        |> List.map (Option.bind (Map.tryFind "LONG") >> Option.defaultValue 0.0 >> sprintf "%.2f")
        |> String.concat "/"

    let verdict =
        match Mechanics.restVerdict odds with
        | Some LongRest -> "LONG"
        | Some ShortRest -> "SHORT"
        | None when Mechanics.restDenied odds -> "NO"
        | None -> "unsure"

    verdict, long

let results =
    [ for id, want, input in seen @ fresh @ saved ->
          let was, wasLong = ask before input
          let now, nowLong = ask QuestionPrompts.restQuestion input
          id, want, was, now, sprintf "%-15s want %-5s was %-6s (%s) now %-6s (%s) asked %b | %s" id want was wasLong now nowLong (Mechanics.mayRest input) input ]

File.WriteAllLines(report, results |> List.map (fun (_, _, _, _, text) -> text))

for name, all in results |> List.groupBy (fun (id: string, want, _, _, _) -> Regex.Replace(id, @"-\d+$", ""), want) do
    let count pick verdict = all |> List.filter (fun result -> pick result = verdict) |> List.length
    let was, now = (fun (_, _, was, _, _) -> was), (fun (_, _, _, now, _) -> now)
    printfn "%s %s: %d lines; LONG was %d, now %d; SHORT was %d, now %d" (fst name) (snd name) all.Length (count was "LONG") (count now "LONG") (count was "SHORT") (count now "SHORT")

for _, _, was, now, text in results do
    if text.StartsWith "saved" && was <> now then printfn "%s" text
