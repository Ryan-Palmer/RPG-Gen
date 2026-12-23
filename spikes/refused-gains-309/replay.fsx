// #309: the pages of set.tsv told again from their saved beat, summary, shot and events (docs/design/refused-gains.md section 4). The dice,
// the Resolver and the rules are not run again.
//   bash spikes/refused-gains-309/replay.sh tune|gate requests <out folder>    (no model: writes the requests)
//   bash I:/Repos/RPGGen/.run/gpu.sh 309 bash spikes/refused-gains-309/replay.sh tune|gate play <out folder>
// The arms, in turn on each page. head: the Narrator is asked as v2 asks (with nothing lost the request is v2's, byte for byte).
// new: the rewrite first, then the Narrator with the note on what was lost (`Prompts.lostNote`).
// Tuning run 1 (three arms, one of them code only) was this script at 65a05ade. Run 2 (new and quiet: the rewrite,
// and the Narrator told nothing) was it at 785b051c. Run 3, on the tuning
// half, plays new (every draft rewritten) and asked (only the drafts the closed question says tell of the gain; where they are the same page
// it is told once). The gate half plays head and new.
open System
open System.IO
open System.Reflection
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let half, part = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let out = Directory.CreateDirectory(fsi.CommandLineArgs[3]).FullName
let root = @"I:\Repos\RPGGen\evals\runs"

type Case = { Run: string; Key: string; Earlier: Page list; Page: Page }

let deserialize (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.defaultWith failwith

let load (run: string) (keys: string list) =
    let outcomes = Path.Combine(root, run, "outcomes.jsonl")
    let isStory (key: string) = key.Contains "/"

    [ if keys |> List.exists (isStory >> not) then
          // A run cut short by the crash of 22 Dec holds a damaged line.
          for line in File.ReadLines outcomes |> Seq.filter _.StartsWith("{") do
              let saved = (JsonDocument.Parse line).RootElement
              let item = saved.GetProperty "Item"
              let key = $"""{item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""

              if List.contains key keys then
                  { Run = run
                    Key = key
                    Earlier = [ (ExploitFixtures.fixture (item.GetProperty("Fixture").GetString())).Page ]
                    Page = deserialize (saved.GetProperty "Page") }
      if keys |> List.exists isStory then
          let pages =
              File.ReadAllLines(Path.Combine(root, run, "pages.jsonl"))
              |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
              |> Array.toList

          for key in keys |> List.filter isStory do
              let story, number = let cut = key.LastIndexOf " p" in key[.. cut - 1], int key[cut + 2 ..]

              let own =
                  pages
                  |> List.filter (fun saved -> $"{saved.Scenario}/{saved.Seed}" = story)
                  |> List.map _.Page
                  |> List.sortBy _.Number

              { Run = run
                Key = key
                Earlier = own |> List.filter (fun page -> page.Number < number)
                Page = own |> List.find (fun page -> page.Number = number) } ]

let cases =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "set.tsv"))
    |> Array.skip 1
    |> Array.toList
    |> List.map _.Split('\t')
    |> List.filter (fun cells -> cells[2] = half)
    |> List.groupBy (fun cells -> cells[0])
    |> List.collect (fun (run, cells) -> load run (cells |> List.map (fun cells -> cells[1])))

/// A private function of the pipeline.
let pipeline (name: string) =
    match typeof<Shared.TurnEvent>.Assembly.GetType "RPGGen.Engine.Pipeline" |> Option.ofObj with
    | Some found -> found.GetMethod(name, BindingFlags.NonPublic ||| BindingFlags.Static) |> Option.ofObj |> Option.get
    | None -> failwith "no pipeline"

let narrationRequest, shownOf, narrate = pipeline "narrationRequest", pipeline "shownOf", pipeline "narrate"

let request (case: Case) before after (resolution: Resolution) (lost: string list) =
    narrationRequest.Invoke(null, [| before; after; case.Earlier; case.Page.Input; resolution; case.Page.Events; lost; None |]) |> string

let prepared (case: Case) =
    let page = case.Page
    let before = Evolve.ofPages case.Earlier
    let after = Evolve.fold before (Evolve.pageEvents page)

    let draft: Resolution =
        { Beat = page.Beat
          Time = Moments 6
          Ops = page.Requested
          Illustration = page.Shot |> Option.defaultValue { Shot = ""; Mood = "" }
          Summary = page.Summary }

    let lost =
        LostGains.ofPage before after page.Requested page.Rejected (defaultArg page.FirstRejected [])
        |> LostGains.told after

    let _, facts =
        shownOf.Invoke(null, [| before; after; case.Earlier; draft; page.Events; lost |]) |> unbox<PlayersView.Seen * string list>

    before, after, draft, lost, facts

printfn "%s: %d pages" half cases.Length

match part with
| "requests" ->
    File.WriteAllLines(
        Path.Combine(out, $"{half}-requests.jsonl"),
        [ for case in cases do
              let before, after, draft, lost, facts = prepared case
              if lost.IsEmpty then failwith $"{case.Run} {case.Key}: nothing lost"

              Json.serialize
                  {| Run = case.Run
                     Key = case.Key
                     Amend = AmendPrompts.user case.Page.Input draft lost facts
                     Head = request case before after draft []
                     New = request case before after draft lost |} ]
    )
| "play" ->
    let telling (engine: Shared.Engine) prompt =
        task {
            let! told =
                narrate.Invoke(null, [| engine; prompt; (ignore: Shared.TurnEvent -> unit); CancellationToken.None |])
                |> unbox<Task<Result<string * Llm.CallRecord option, string>>>

            return match told with Ok(text, _) -> text | Error error -> $"ERROR {error}"
        }

    let work =
        task {
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let! mode = ModelGuard.detect "before the run"
            printfn "mode %s" (ModelGuard.modeName mode)
            use file = new StreamWriter(Path.Combine(out, $"{half}.jsonl"))

            for case in cases do
                do! ModelGuard.ensure (ModelGuard.live mode) $"at {case.Key}"
                let before, after, draft, lost, facts = prepared case
                let! head = if half = "gate" then telling engine (request case before after draft []) else Task.FromResult ""
                let! amended, calls = AmendStep.amend engine case.Page.Input lost facts draft CancellationToken.None
                let asked = request case before after amended lost
                let! told = telling engine asked

                let! odds =
                    if half = "gate" then
                        Task.FromResult []
                    else
                        Shared.yesNoOdds engine "draftgives" AmendPrompts.givesRule (AmendPrompts.givesQuestion draft lost) CancellationToken.None

                // Without an answer the draft is rewritten.
                let yes = odds |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue 1.0)
                let kept = not yes.IsEmpty && List.average yes < 0.5
                let! keptPage = if kept then telling engine (request case before after draft lost) else Task.FromResult told

                file.WriteLine(
                    Json.serialize
                        {| Run = case.Run
                           Key = case.Key
                           Party = before.Party |> List.map (fun id -> before.Characters[id].Name) |> String.concat ", "
                           Lost = lost
                           Facts = facts
                           Seconds = calls |> List.sumBy _.Seconds
                           Failed = calls |> List.exists (fun call -> call.Agent = "amendfailed")
                           HeadBeat = draft.Beat
                           HeadSummary = draft.Summary
                           HeadPage = head
                           NewBeat = amended.Beat
                           NewShot = amended.Illustration.Shot
                           NewSummary = amended.Summary
                           NewPage = told
                           Gives = yes
                           Kept = kept
                           AskedBeat = (if kept then draft.Beat else amended.Beat)
                           AskedSummary = (if kept then draft.Summary else amended.Summary)
                           AskedPage = (if half = "gate" then "" else keptPage) |}
                )

                file.Flush()
        }

    work.GetAwaiter().GetResult()
| other -> failwith $"unknown part '{other}'"
