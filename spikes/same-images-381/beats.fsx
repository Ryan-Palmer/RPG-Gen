// Run 1b (#381): the Resolver writes the saved turns again, with today's beat line or another, and the Narrator tells each beat.
// The Resolver step is the app's own (`Resolve.resolveWith`: its notes, its repair and its side questions), on the page's own dice.
//   dotnet fsi spikes/same-images-381/beats.fsx dry <set> <beats> <tellers>           (no model: pages kept, the prompt changed)
//   dotnet fsi spikes/same-images-381/beats.fsx play <set> <beats> <tellers> <label>  (through the GPU queue)
// Set `known`: the 28 pages of #393 that went against the page before (last-page-known.json), three times each.
// Beats: names of `beats`; tellers: names of `Arms.arms`. Each pair is written to <beat>-<teller>.jsonl.
#load "arms.fsx"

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
let wanted, tellers = fsi.CommandLineArgs[3].Split ',' |> List.ofArray, fsi.CommandLineArgs[4].Split ',' |> List.ofArray

let beatLine = "Write the Beat first: two to four plain sentences saying what happens, including how people react."

let beats =
    Map
        [ "today", id
          "today2", id
          "deeds",
          swap
              beatLine
              "Write the Beat first: two to four plain sentences saying who does what, who answers and how it turns out, with no\nscenery."
          // #393: today's words, with more of the last page in both requests.
          "lastbeat", id
          "lastparagraph", id
          "lastpage", id
          "notes",
          swap
              beatLine
              "Write the Beat first, as notes for the storyteller: two to four short sentences saying who does what, what comes of\nit, and what people do or say in return. The storyteller adds the place, the sounds and the weather, so leave those to\nthe storyteller. Stop when the action is settled." ]

/// The last page's text after its line in the story so far, for the Resolver and the Narrator alike.
let withLast (beat: string) (turn: Turn) =
    match beat, List.tryLast turn.Previous with
    | ("lastbeat" | "lastparagraph" | "lastpage"), Some last ->
        let paragraphs = last.Narration.Split([| "\n\n"; "\r\n\r\n" |], StringSplitOptions.RemoveEmptyEntries)

        let text =
            match beat with
            | "lastbeat" when last.Beat <> "" -> last.Beat
            | "lastpage" -> last.Narration
            | _ -> Array.last paragraphs

        let told = $"\nWhat happened on page {last.Number}, just before this one: {text.Trim()}"

        // The slice ends its story so far with the summary, or with the chronicle when that is newer.
        let shown =
            match last.Chronicle with
            | Some chronicle -> { last with Chronicle = Some { chronicle with WholeStory = chronicle.WholeStory + told } }
            | None -> { last with Summary = last.Summary + told }

        { turn with Previous = List.truncate (turn.Previous.Length - 1) turn.Previous @ [ shown ] }
    | _ -> turn

// ---------- the page's own dice ----------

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
type Known =
    { Id: string
      Run: string
      Scenario: string
      Seed: int
      Page: int }

let known () =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "last-page-known.json"))
    |> Json.deserialize<Known list>
    |> orFail
    |> List.map (fun row ->
        let source =
            { Code = row.Id; Group = "Known"; Run = row.Run; Scenario = row.Scenario; Seed = row.Seed; Pages = 0 }

        let story =
            StoryJudge.readStories (Path.Combine(runs, row.Run))
            |> orFail
            |> List.find (fun story -> story.Scenario = row.Scenario && story.Seed = row.Seed)

        turnsOf source story.Pages |> List.find (fun turn -> turn.Number = row.Page))

let pages = if set = "known" then known () else pagesOf set
let repeats = if set = "known" then 3 else 1

let chosen =
    pages
    |> List.filter (fun turn ->
        let _, _, mechanics = mechanicsOf turn
        let length = mechanics.Rolls.Length
        turn.Page.Rolls.Length >= length && List.truncate length turn.Page.Rolls = mechanics.Rolls)

printfn $"{chosen.Length} of {pages.Length} pages have their saved dice, from {chosen |> List.map _.Source.Code |> List.distinct |> List.length} stories"

for beat in wanted do
    beats[beat] Prompts.resolver |> ignore

for teller in tellers do
    arms[teller].Prompt Prompts.narrator |> ignore

if part = "dry" then
    printfn "%s" ((beats[wanted[0]] Prompts.resolver).Split "Op rules:" |> Array.head)

    for turn in pages |> List.except chosen do
        printfn "left out: %s %d" turn.Source.Code turn.Number

    let turn = withLast wanted[0] chosen.Head
    printfn "-----\n%s\n-----\n%s" (resolverSlice turn) (request arms[tellers[0]] turn)
else
    let out =
        Path.Combine(runs, DateTime.Now.ToString "yyyyMMdd-HHmmss" + "-" + fsi.CommandLineArgs[5]) |> Directory.CreateDirectory

    let mode = (ModelGuard.detect "before the probe").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let engine = Shared.create http Llm.defaults

    let resolve (beat: string) (turn: Turn) =
        task {
            let difficulty, rng, mechanics = mechanicsOf turn

            let engine =
                { engine with
                    Resolver = Llm.agent client "resolver" (beats[beat] Prompts.resolver) 0.4f }

            let! step =
                Resolve.resolveWith
                    None
                    None
                    None
                    None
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

    let write (name: string) (row: obj) =
        File.AppendAllText(Path.Combine(out.FullName, name), Json.serialize row + "\n")

    let told =
        [ for _ in 1..repeats do
              for turn in chosen do
                  for beat in wanted -> beat, withLast beat turn ]
        |> TaskSeq.ofList
        |> TaskSeq.mapAsync (fun (beat, turn) ->
            task {
                let! step = resolve beat turn

                match step with
                | Error error ->
                    printfn $"{turn.Source.Code} {turn.Number} {beat}: {error}"
                    return []
                | Ok(step, page) ->
                    let! texts =
                        tellers
                        |> TaskSeq.ofList
                        |> TaskSeq.mapAsync (fun teller ->
                            task {
                                let! text = tell client arms[teller] page

                                text
                                |> Option.iter (fun text ->
                                    write
                                        $"{beat}-{teller}.jsonl"
                                        {| Story = turn.Source.Code
                                           Number = turn.Number
                                           World = turn.Before.Bible.Title
                                           Input = turn.Page.Input
                                           Beat = page.Page.Beat
                                           Facts = (narratorParts page).Facts
                                           Ops = step.FirstOps |> List.map (Json.serialize >> fun op -> op.Split('"')[1])
                                           Rejected = step.First.Rejected.Length
                                           Repaired = step.Repaired
                                           Text = text |})

                                return teller, text
                            })
                        |> TaskSeq.toListAsync

                    return [ for teller, text in texts -> $"{beat}-{teller}", (page, text, step.FirstOps.Length, step.First.Rejected.Length) ]
            })
        |> TaskSeq.toListAsync
        |> _.Result
        |> List.concat

    for name, rows in told |> List.groupBy fst do
        let rows = rows |> List.map snd
        let pages = rows |> List.choose (fun (page, text, _, _) -> text |> Option.map (fun text -> page, text))

        pages
        |> List.map (fun (page, text) -> page.Before.Bible.Title, { page.Page with Narration = text })
        |> SamenessMetrics.sameness
        |> SamenessMetrics.line name
        |> printfn "%s"

        let mean value = rows |> List.averageBy value
        printfn $"  {rows.Length} pages, {rows.Length - pages.Length} not told; ops {mean (fun (_, _, ops, _) -> float ops):F2} a page, rejected {mean (fun (_, _, _, rejected) -> float rejected):F2}; beat {mean (fun (page, _, _, _) -> float (Text.words page.Page.Beat).Length):F0} words"

    printfn $"{out.FullName}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the probe (its result is not valid)").Wait()
