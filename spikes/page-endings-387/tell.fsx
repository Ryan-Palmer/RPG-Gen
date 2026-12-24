// Runs only with the first design's code, taken out on 24 December: check out 32b9c330 to use it.
// Saved turns told again, with the ending the Resolver chooses (#387) and without it. Both arms are one build: `head` offers no
// endings, and the requests are then today's.
//   dotnet fsi spikes/page-endings-387/tell.fsx dry <tune|gate> <arms>          (no model: the pages kept and one request)
//   dotnet fsi spikes/page-endings-387/tell.fsx play <tune|gate> <arms> <label>
// Arms: head, head2, new. Each is written to <arm>.jsonl in the run's folder.
#load "../same-images-381/arms.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common
open Arms

let part, set = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let wanted = fsi.CommandLineArgs[3].Split ',' |> List.ofArray

/// Saved before 22 December, a run has no story.json: its seed is the scenario's.
let headerOf (source: Source) : uint64 * StoryDifficulty option =
    let file = Path.Combine(runs, source.Run, "stories", $"{source.Scenario}-s{source.Seed}", "story.json")

    if File.Exists file then
        let header = File.ReadAllText file |> Json.deserialize<StoryHeader> |> orFail
        header.Seed, header.Difficulty
    else
        Rng.scenarioSeed source.Scenario source.Seed, None

let mechanicsOf (turn: Turn) =
    let seed, difficulty = headerOf turn.Source
    let rng = Rng.forPageMixed seed turn.Number
    difficulty, rng, Mechanics.runWith difficulty rng turn.Before turn.Page.Actions

/// Pages whose dice come out as saved: a ruling's answer or a changed rule since then can make others, and those are left out.
let chosen =
    pagesOf set
    |> List.filter (fun turn ->
        let _, _, mechanics = mechanicsOf turn
        let length = mechanics.Rolls.Length
        turn.Page.Rolls.Length >= length && List.truncate length turn.Page.Rolls = mechanics.Rolls)
    |> List.indexed

/// A saved page has no kind, so the limit on signs would never act: Sign is offered on every third page, the most play allows.
let offeredTo (arm: string) (index: int, turn: Turn) =
    match arm with
    | "new" ->
        let offered = Endings.offered turn.Previous turn.Before
        if index % 3 = 0 then offered else List.except [ PageEnd.Sign ] offered
    | "head"
    | "head2" -> []
    | other -> failwith $"no arm {other}"

let request (ending: PageEnding option) (turn: Turn) =
    let parts = narratorParts turn
    Prompts.narrateUser parts.Slice parts.Said parts.Beat parts.Facts parts.Worn
    + parts.Unable
    + Prompts.lastLineNote ending

for arm in wanted do
    let kinds = chosen |> List.map (offeredTo arm)
    printfn $"{arm}: {chosen.Length} pages; {kinds |> List.filter _.IsEmpty |> List.length} with no ending asked; Sign on offer on {kinds |> List.filter (List.contains PageEnd.Sign) |> List.length}"

if part = "dry" then
    let index, turn = chosen |> List.find (offeredTo "new" >> List.isEmpty >> not)
    printfn "%s" (Prompts.endingNote (offeredTo "new" (index, turn)))
    printfn "-----\n%s\n-----" Prompts.narratorToLine
    let line = { Ends = PageEnd.Find; Line = "It holds a key." }
    printfn "%s" (request (Some line) turn)
else
    let out =
        Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + fsi.CommandLineArgs[4]) |> Directory.CreateDirectory

    let mode = (ModelGuard.detect "before the probe").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let engine = Shared.create http Llm.defaults
    let clock = Diagnostics.Stopwatch.StartNew()

    let resolve (arm: string) (index: int, turn: Turn) =
        task {
            let difficulty, rng, mechanics = mechanicsOf turn

            let! step =
                Resolve.resolveWith
                    None
                    None
                    None
                    None
                    (offeredTo arm (index, turn))
                    (Encounter.tierFor difficulty)
                    engine
                    turn.Before
                    mechanics
                    turn.Previous
                    turn.Page.Input
                    turn.Page.Actions
                    rng
                    ignore
                    CancellationToken.None

            return
                step
                |> Result.map (fun step ->
                    let events = mechanics.Events @ step.Events

                    // The page as if the Resolver had written this one, so the Narrator's request is rebuilt from it.
                    step,
                    { turn with
                        After = Evolve.fold turn.Before events
                        Page =
                            { turn.Page with
                                Beat = step.Resolution.Beat
                                Summary = step.Resolution.Summary
                                Shot = Some step.Resolution.Illustration
                                Events = events } })
        }

    let tellPage (ending: PageEnding option) (turn: Turn) =
        task {
            let instructions = if ending.IsSome then Prompts.narratorToLine else Prompts.narrator
            let agent = Llm.agent client "narrator" instructions 0.9f
            let! items = Llm.stream agent (request ending turn) CancellationToken.None |> TaskSeq.toListAsync

            let text =
                items
                |> List.choose (function
                    | Llm.Delta(text, _) -> Some text
                    | _ -> None)
                |> String.Concat
                |> _.Trim()

            let text = if text.StartsWith "thought\n" then text.Substring(7).Trim() else text
            return if text = "" || items |> List.exists _.IsCapped then None else Some text
        }

    // Page by page, the arms one after the other, so a slow minute falls on all of them.
    [ for item in chosen do
          for arm in wanted -> arm, item ]
    |> TaskSeq.ofList
    |> TaskSeq.iterAsync (fun (arm, (index, turn)) ->
        task {
            match! resolve arm (index, turn) with
            | Error error -> printfn $"{arm} {turn.Source.Code} {turn.Number}: {error}"
            | Ok(step, page) ->
                let telling = Diagnostics.Stopwatch.StartNew()

                match! tellPage step.Resolution.Ending page with
                | None -> printfn $"{arm} {turn.Source.Code} {turn.Number}: not told"
                | Some text ->
                    File.AppendAllText(
                        Path.Combine(out.FullName, arm + ".jsonl"),
                        Json.serialize
                            {| Story = turn.Source.Code
                               Number = turn.Number
                               World = turn.Before.Bible.Title
                               Input = turn.Page.Input
                               Beat = page.Page.Beat
                               Facts = (narratorParts page).Facts
                               Offered = offeredTo arm (index, turn)
                               Ending = step.Resolution.Ending
                               Ops = step.FirstOps |> List.map (Json.serialize >> fun op -> op.Split('"')[1])
                               Rejected = step.First.Rejected.Length
                               Repaired = step.Repaired
                               ResolveSeconds = step.ResolveCall.Seconds
                               NarrateSeconds = telling.Elapsed.TotalSeconds
                               Text = text |}
                        + "\n"
                    )
        })
    |> _.Wait()

    printfn $"{clock.Elapsed.TotalMinutes:F1} minutes; {out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the probe (its result is not valid)").Wait()
