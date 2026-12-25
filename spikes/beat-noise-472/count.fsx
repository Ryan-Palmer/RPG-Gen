// How saved beats end (#472), over gather.fsx's rows: a word rule that is a screen only. No model.
// Against two blind readers (144 beats, 387-tune1) it finds 45 of 50 unseen signs, and 45 of its 85 hits are real.
//   dotnet fsi spikes/beat-noise-472/count.fsx <rows.jsonl>
#load "../same-images-381/common.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Engine
open RPGGen.Eval
open Common

type Row =
    { Story: string
      Scenario: string
      Number: int
      Input: string
      Beat: string
      Kinds: string list
      Rolled: string
      News: int
      Ops: string list
      Note: string
      State: string
      Story': string
      LastBeat: string
      LastSummary: string
      Narration: string }

let noise =
    Regex(
        @"\b(sound|noise|thud|thump|thrum|hum|humm|scrap(?:e|es|ing)|grind|drag|splash|echo|rhythm|puls|vibrat|drumm|heartbeat|rattl|clink|chim|creak|groan|growl|howl|whisper|footstep|footfall|knock|tremor|rumbl|shadow|shape|silhouette|figure|something|unseen|smell|scent|stench|glow|flicker|ripple)",
        RegexOptions.IgnoreCase
    )

let sentences (text: string) =
    Regex.Split(text.Trim(), @"(?<=[.!?]['""\u201d]?)\s+") |> List.ofArray

let last (text: string) = sentences text |> List.last
let hits (text: string) = noise.IsMatch text
let ends (row: Row) = hits (last row.Beat)

let rows =
    Jsonl.read<Row> fsi.CommandLineArgs[1]
    |> orFail
    // The chronicle runs copy old stories.
    |> List.filter (fun row -> not (row.Story.Contains "-395") && not (row.Story.Contains "soak32"))
    |> List.distinctBy _.Beat

let table (title: string) (group: Row -> string) =
    printfn $"\n{title}"

    for name, own in rows |> List.groupBy group |> List.sortByDescending (snd >> List.length) |> List.truncate 14 do
        printfn $"  {name, -44} {own.Length, 6} {percent (own |> List.filter ends |> List.length) own.Length}"

let share (test: Row -> bool) (own: Row list) =
    $"{percent (own |> List.filter test |> List.length) own.Length} of {own.Length}"

printfn $"{rows.Length} beats, {rows |> List.map _.Story |> List.distinct |> List.length} stories; last sentence hits {share ends rows}"

let others = rows |> List.collect (fun row -> let all = sentences row.Beat in List.truncate (all.Length - 1) all)
printfn $"all other sentences of the beats hit {percent (others |> List.filter hits |> List.length) others.Length}"
let firsts = rows |> List.map (fun row -> { row with Beat = List.head (sentences row.Beat) })
printfn $"first sentence {share ends firsts}"

table "world" (fun row -> row.Scenario.Split('-')[0])
table "scenario" _.Scenario
table "page" (fun row -> if row.Number <= 3 then "1-3" elif row.Number <= 6 then "4-6" elif row.Number <= 9 then "7-9" elif row.Number <= 12 then "10-12" else "13+")
table "dice" _.Rolled
table "kinds" (fun row -> String.concat "+" row.Kinds)
table "news" (fun row -> if row.News = 0 then "nothing new" elif row.News = 1 then "one" else "more")
table "last beat ended so" (fun row -> string (hits (last row.LastBeat)))
table "last summary has it" (fun row -> string (hits row.LastSummary))
table "sentences in the beat" (fun row -> string (sentences row.Beat).Length)

let line (row: Row) (heading: string) =
    row.Note.Split '\n' |> Array.tryFind _.StartsWith(heading)

for heading in
    [ "MEANWHILE"
      "SCENE QUESTION"
      "This scene has run"
      "THE LAST SCENE IS OVER"
      "COMPLICATION"
      "DANGER"
      "CLUES"
      "THE PARTY HAS EARNED"
      "WHAT THEY WANT"
      "IF THE ACTION ALLOWS"
      "THE STORY'S NEXT TURN" ] do
    table heading (fun row ->
        match line row heading with
        | None -> "no line"
        | Some line when hits line -> "line, with the words"
        | Some _ -> "line, without")

table "clues with the words" (fun row -> string (row.Note.Split '\n' |> Array.exists (fun line -> line.StartsWith "- " && hits line)))
table "note at all" (fun row -> if row.Note = "" then "no note" elif hits row.Note then "with the words" else "without")
table "state has the words" (fun row -> string (hits row.State))
