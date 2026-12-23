// Which of the Narrator's causes carries the sameness (#381, #387, #388)? The same saved turns told again, one thing changed at a
// time; the beat, the facts and the ops stay as they were played, so only the telling can differ.
//   dotnet fsi spikes/same-images-381/narrate.fsx dry <set> <arms>            (no model: the pages chosen, one request)
//   dotnet fsi spikes/same-images-381/narrate.fsx play <set> <arms> <label>   (through the GPU queue)
// Sets: tune (72 pages) and gate (120 pages, other stories). Arms: comma-separated names of `arms`.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "common.fsx"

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

let part, set, wanted = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3].Split ','
let runs = "I:/Repos/RPGGen/evals/runs"

// ---------- the frozen pages ----------

let standing (turn: Turn) =
    turn.After.Party |> List.exists (fun id -> turn.After.Characters[id].Life = Alive)

/// Tune and gate share no scenario and no player's line: the scripted sets play the same line in many stories.
let chosen =
    let turns =
        load runs (Path.Combine(__SOURCE_DIRECTORY__, "..", "story-reading", "key.json"))
        |> List.filter (fun turn ->
            // `tcggt` 10 had a join note that is not rebuilt here.
            isTurn turn && turn.Page.Beat <> "" && standing turn && (turn.Source.Code, turn.Number) <> ("tcggt", 10))

    let worlds = turns |> List.groupBy _.Before.Bible.Title |> List.sortBy fst

    let tuneScenarios =
        worlds
        |> List.collect (fun (_, turns) ->
            let scenarios = turns |> List.map _.Source.Scenario |> List.distinct |> List.sort

            scenarios
            |> List.randomShuffleWith (Random 381)
            |> List.truncate (scenarios.Length * 2 / 5))
        |> Set.ofList

    let isTune (turn: Turn) = tuneScenarios.Contains turn.Source.Scenario
    let tuneLines = turns |> List.filter isTune |> List.map _.Page.Input |> Set.ofList

    worlds
    |> List.collect (fun (_, turns) ->
        turns
        |> List.filter (fun turn ->
            if set = "tune" then isTune turn
            else not (isTune turn) && not (tuneLines.Contains turn.Page.Input))
        |> List.sortBy (fun turn -> turn.Source.Code, turn.Number)
        |> List.randomSampleWith (Random 381) (if set = "tune" then 24 else 40))

// ---------- the arms ----------

let swap (from: string) (into: string) (text: string) =
    if text.Contains from then text.Replace(from, into) else failwith $"not in the prompt: {from}"

let senses = "Add sight, sound, smell and feeling. "
let size = "90 to 160 words"
let ending = "End on a moment that invites the next deed, without asking a question."

let people =
    swap
        senses
        "Follow the people: what they do, say, want and feel. Most of the page is deeds and what comes of them; the place gets one detail at most, one that matters to a deed. "

let endTold =
    swap ending "End when the beat is told, on what a person has just done, said or learned. Do not ask a question."

let byRequest = swap $"third person, {size}, no headings" "third person, as long as the request says, no headings"

let news (turn: Turn) = turn.Page.Events |> List.filter Pacing.substantive |> List.length

/// The length code asks for, from what happened.
let asked (turn: Turn) =
    match news turn with
    | 0 -> 50, 80
    | 1 -> 80, 110
    | _ -> 110, 150

let lengthLine (turn: Turn) =
    let low, high = asked turn
    $"\n\nLength: {low} to {high} words."

type Arm =
    { Prompt: string -> string
      Temperature: float32
      Worn: bool
      After: Turn -> string }

let head =
    { Prompt = id
      Temperature = 0.9f
      Worn = true
      After = fun _ -> "" }

let arms =
    Map
        [ "head", head
          "head2", head
          "nosense", { head with Prompt = swap senses "" } // the line only taken out
          "noworn", { head with Worn = false }
          "ending", { head with Prompt = endTold }
          "short", { head with Prompt = swap size "50 to 80 words" }
          "hot", { head with Temperature = 1.3f }
          "people", { head with Prompt = people }
          "all", { head with Prompt = swap "warm, vivid prose" "warm, plain prose" >> people >> endTold >> byRequest; After = lengthLine } ]

let request (arm: Arm) (turn: Turn) =
    let parts = narratorParts turn
    Prompts.narrateUser parts.Slice turn.Page.Input parts.Beat parts.Facts (if arm.Worn then parts.Worn else [])
    + arm.After turn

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

    let tell (arm: Arm) (turn: Turn) =
        task {
            let agent = Llm.agent client "narrator" (arm.Prompt Prompts.narrator) arm.Temperature

            // As `Pipeline.narrate`: a text at the cap or an empty one is no page, and a lone leading "thought" is dropped.
            let! items = Llm.stream agent (request arm turn) CancellationToken.None |> TaskSeq.toListAsync

            let text =
                items
                |> List.choose (function
                    | Llm.Delta(text, _) -> Some text
                    | _ -> None)
                |> String.Concat
                |> _.Trim()

            let text =
                if text = "thought" || text.StartsWith "thought\n" then text.Substring(7).Trim() else text

            let capped = items |> List.exists _.IsCapped
            return if capped || text = "" then None else Some text
        }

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
                let! text = tell arms[name] turn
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
