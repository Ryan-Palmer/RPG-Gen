// Which of the Narrator's causes carries the sameness (#381, #387, #388)? The same saved turns told again, one thing changed at a
// time; the beat, the facts and the ops stay as they were played, so only the telling can differ.
//   dotnet fsi spikes/same-images-381/narrate.fsx dry <set> <arms>            (no model: the pages chosen, one request)
//   dotnet fsi spikes/same-images-381/narrate.fsx play <set> <arms> <label>   (through the GPU queue)
// Sets: tune (72 pages) and gate (120 pages, other stories). Arms: comma-separated names of `arms`.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "arms.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

let part, set, wanted = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3].Split ','

let chosen = pagesOf set

printfn $"{chosen.Length} pages from {chosen |> List.map _.Source.Code |> List.distinct |> List.length} stories; arms {wanted |> List.ofArray}"

for arm in wanted do
    if not (arms.ContainsKey arm) then failwith $"no arm {arm}"
    // Every swap must find its words before any time is spent.
    arms[arm].Prompt Prompts.narrator |> ignore

let measure (texts: (Turn * string) list) =
    texts
    |> List.map (fun (turn, text) -> turn.Before.Bible.Title, { turn.Page with Narration = text })
    |> SamenessMetrics.sameness

let report (name: string) (texts: (Turn * string) list) =
    printfn "%s" (SamenessMetrics.line name (measure texts))

    let share word =
        percent (texts |> List.filter (snd >> has word) |> List.length) texts.Length

    printfn "  heavy %s, rhythm %s, game words %s" (share @"\bheav(y|ier|ily)") (share "rhythm") (share (string ProseMetrics.gameWords))

    let inLength =
        texts
        |> List.filter (fun (turn, text) ->
            let low, high = asked turn
            let words = (Text.words text).Length
            words >= low - 10 && words <= high + 10)

    printfn "  within 10 words of the range code would ask for: %s" (percent inLength.Length texts.Length)

let saved = chosen |> List.map (fun turn -> turn, turn.Page.Narration)
report "saved" saved

/// Whole sentences from the start, up to the middle of the asked range: what a shorter page does to the marks by itself.
let cut (turn: Turn, text: string) =
    let low, high = asked turn

    let kept, _ =
        Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?])\s+")
        |> Array.fold
            (fun (kept, words) sentence ->
                let more = words + (Text.words sentence).Length
                if words = 0 || more <= (low + high) / 2 then sentence :: kept, more else kept, 9999)
            ([], 0)

    turn, String.concat " " (List.rev kept)

report "saved, only cut" (saved |> List.map cut)

if part = "dry" then
    let arm = arms[wanted[0]]
    printfn "%s\n-----\n%s" (arm.Prompt Prompts.narrator) (request arm chosen.Head)
else
    let out =
        Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + fsi.CommandLineArgs[4]) |> Directory.CreateDirectory

    let mode = (ModelGuard.detect "before the probe").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults

    // Arms interleaved page by page, so a change in the machine falls on all of them alike. One request at a time: in eval
    // mode the queue gives the model's other place to another run.
    let write (name: string) (turn: Turn) (text: string) =
        let row =
            Json.serialize
                {| Story = turn.Source.Code
                   Number = turn.Number
                   World = turn.Before.Bible.Title
                   Input = turn.Page.Input
                   Beat = turn.Page.Beat
                   Facts = (narratorParts turn).Facts
                   Text = text |}

        File.AppendAllText(Path.Combine(out.FullName, name + ".jsonl"), row + "\n")

    let told =
        [ for turn in chosen do
              for name in wanted -> name, turn ]
        |> TaskSeq.ofList
        |> TaskSeq.mapAsync (fun (name, turn) ->
            task {
                let! text = tell client arms[name] turn
                text |> Option.iter (write name turn)
                return name, turn, text
            })
        |> TaskSeq.toListAsync
        |> _.Result

    for name, rows in told |> List.groupBy (fun (name, _, _) -> name) do
        let pages = rows |> List.choose (fun (_, turn, text) -> text |> Option.map (fun text -> turn, text))
        report name pages
        if pages.Length < rows.Length then printfn $"  {rows.Length - pages.Length} calls gave no page"

    printfn $"{out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the probe (its result is not valid)").Wait()
