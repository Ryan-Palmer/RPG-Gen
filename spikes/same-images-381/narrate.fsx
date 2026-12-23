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

let chosen =
    let turns =
        load runs (Path.Combine(__SOURCE_DIRECTORY__, "..", "story-reading", "key.json"))
        |> List.filter (fun turn -> isTurn turn && turn.Page.Beat <> "" && standing turn)

    turns
    |> List.groupBy _.Before.Bible.Title
    |> List.sortBy fst
    |> List.collect (fun (_, turns) ->
        let random = Random 381

        let tuneStories, gateStories =
            turns |> List.map _.Source.Code |> List.distinct |> List.sort |> List.randomShuffleWith random
            |> fun codes -> List.splitAt (codes.Length * 2 / 5) codes

        let stories, count = if set = "tune" then tuneStories, 24 else gateStories, 40

        turns
        |> List.filter (fun turn -> List.contains turn.Source.Code stories)
        |> List.sortBy (fun turn -> turn.Source.Code, turn.Number)
        |> List.randomSampleWith random count)

// ---------- the arms ----------

let swap (from: string) (into: string) (text: string) =
    if text.Contains from then text.Replace(from, into) else failwith $"not in the prompt: {from}"

let senses = "Add sight, sound, smell and feeling. "
let size = "90 to 160 words"
let ending = "End on a moment that invites the next deed, without asking a question."

let people =
    swap "warm, vivid prose" "warm, plain prose"
    >> swap
        senses
        "Follow the people: what they do, say, want and feel. Most of the page is deeds and what comes of them; the place gets one detail at most, one that matters to a deed. "

let endTold =
    swap ending "End when the beat is told, on what a person has just done, said or learned. Do not ask a question."

let byRequest = swap $"third person, {size}, no headings" "third person, as long as the request says, no headings"

let news (turn: Turn) = turn.Page.Events |> List.filter Pacing.substantive |> List.length

let lengthLine (turn: Turn) =
    match news turn with
    | 0 -> "\n\nLength: 50 to 80 words."
    | 1 -> "\n\nLength: 80 to 110 words."
    | _ -> "\n\nLength: 110 to 150 words."

type Arm =
    { Prompt: string -> string
      Temperature: float32
      Slice: Turn -> string
      Worn: bool
      After: Turn -> string }

let head =
    { Prompt = id
      Temperature = 0.9f
      Slice = fun turn -> (narratorParts turn).Slice
      Worn = true
      After = fun _ -> "" }

/// Only who is here and how they look: no world, weather, places, lore or story so far.
let small (turn: Turn) =
    [ for id in turn.After.Party @ (World.present turn.After |> List.map _.Id) |> List.distinct do
          let person = turn.After.Characters[id]
          $"- {person.Name}{Slice.bracket person.Pronouns}" ]
    |> String.concat "\n"
    |> fun lines -> $"PEOPLE:\n{lines}\n"

let arms =
    Map
        [ "head", head
          "head2", head
          "nosense", { head with Prompt = swap senses "" } // the line only taken out
          "noworn", { head with Worn = false }
          "small", { head with Slice = small }
          "short", { head with Prompt = swap size "50 to 80 words" }
          "hot", { head with Temperature = 1.3f }
          "people", { head with Prompt = people }
          "all", { head with Prompt = people >> endTold >> byRequest; After = lengthLine } ]

let request (arm: Arm) (turn: Turn) =
    let parts = narratorParts turn
    Prompts.narrateUser (arm.Slice turn) turn.Page.Input parts.Beat parts.Facts (if arm.Worn then parts.Worn else [])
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

    printfn "  heavy %s, rhythm %s, salt %s" (share @"\bheav(y|ier|ily)") (share "rhythm") (share @"\b(salt|brine)")

report "saved" (chosen |> List.map (fun turn -> turn, turn.Page.Narration))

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

            let! parts =
                Llm.stream agent (request arm turn) CancellationToken.None
                |> TaskSeq.choose (function
                    | Llm.Delta(text, _) -> Some text
                    | _ -> None)
                |> TaskSeq.toListAsync

            return turn, (String.Concat parts).Trim()
        }

    // Arms interleaved page by page, so a change in the machine falls on all of them alike.
    // One request at a time: in eval mode the queue gives the model's other place to another run.
    let gate = new SemaphoreSlim 1

    let told =
        [ for turn in chosen do
              for name in wanted do
                  task {
                      do! gate.WaitAsync()

                      try
                          let! turn, text = tell arms[name] turn
                          return name, turn, text
                      finally
                          gate.Release() |> ignore
                  } ]
        |> Task.WhenAll
        |> _.Result
        |> Array.toList

    for name, rows in told |> List.groupBy (fun (name, _, _) -> name) do
        rows
        |> List.map (fun (_, turn, text) ->
            Json.serialize
                {| Story = turn.Source.Code
                   Number = turn.Number
                   World = turn.Before.Bible.Title
                   Input = turn.Page.Input
                   Beat = turn.Page.Beat
                   Facts = (narratorParts turn).Facts
                   Text = text |})
        |> fun lines -> File.WriteAllLines(Path.Combine(out.FullName, name + ".jsonl"), lines)

        report name (rows |> List.map (fun (_, turn, text) -> turn, text))

    printfn $"{out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the probe (its result is not valid)").Wait()
