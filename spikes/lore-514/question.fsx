/// #516, arms B and C: could this asker know this sentence? Each sentence, YES or NO, in both orders. The names stay in
/// the private files.
///   dotnet fsi question.fsx <items.jsonl> <wordings, as 1,2,3> <out.jsonl> [--dry]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine

let args = fsi.CommandLineArgs |> List.ofArray |> List.tail
/// Nobody in the test party has a home that the story knows.
let asker = "a travelling soldier, a stranger to these parts"
let rule = "You judge what people in a fantasy world know. Judge only the words given, strictly by the question."

let question (wording: int) (title: string) (before: string) (said: string) (order: string list) =
    let asked, yes, no =
        match wording with
        | 1 -> "Would an ordinary person who lives there know this?", "yes, it is common knowledge there", "no, or it is not certain"
        | 2 -> $"{asker}, asks the first people they meet about {title}. Would they be told this?", "yes, anybody there would say it openly", "no: few people know it, or somebody would rather keep it quiet"
        | _ -> "Does anybody have a reason to hide this, or do only a few people know it?", "somebody would hide it, or only a few know it", "it is open to all"

    [ yield $"About {title}."
      if before <> "" then yield $"Before it: {before}"
      yield $"The sentence: {said}"
      yield string (Char.ToUpper asked[0]) + asked.Substring 1
      for word in order do yield $"""{word}: {if word = "YES" then yes else no}"""
      yield $"""Answer with one word: {String.Join(", ", order)}.""" ]
    |> String.concat "\n"

let items = File.ReadAllLines args[0] |> List.ofArray |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let wordings = args[1].Split ',' |> List.ofArray |> List.map int
let word (name: string) (item: JsonElement) = item.GetProperty(name).GetString() |> string

if List.contains "--dry" args then
    for wording in wordings do printfn "%s\n" (question wording (word "Title" items[5]) (word "Before" items[5]) (word "Said" items[5]) [ "YES"; "NO" ])
else
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
    // A sentence that both arms hold, with the same one before it, is asked once.
    let apart = items |> List.distinctBy (fun item -> word "Title" item, word "Before" item, word "Said" item)
    printfn "%d items, %d to ask" items.Length apart.Length

    for wording in wordings do
        for item in apart do
            let clock = Diagnostics.Stopwatch.StartNew()
            let odds = (SideQuestions.settingOdds engine rule (question wording (word "Title" item) (word "Before" item) (word "Said" item)) CancellationToken.None).Result
            let yes = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 0.0)
            File.AppendAllText(args[2], Json.serialize {| Wording = wording; Title = word "Title" item; Before = word "Before" item; Said = word "Said" item; Yes = yes; Answered = List.forall Option.isSome odds; Seconds = clock.Elapsed.TotalSeconds |} + "\n")
