// Plays saved pages again from the Resolver on, with the page's own acts and dice (#552, walk-stays.md section 9). NEEDS THE GPU: only
// through .run/gpu.sh. It runs in the build it stands in, so the head arm is this file in a folder with v2's code.
//   dotnet fsi spikes/walk-stays-552/ends-play.fsx <list.json> <out.jsonl> [<kind>=<count>,...]
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let list, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let counts = fsi.CommandLineArgs |> Array.tryItem 3 |> Option.map (fun text -> [ for part in text.Split ',' -> part.Split('=')[0], int (part.Split('=')[1]) ])
let items = [ for item in JsonDocument.Parse(File.ReadAllText list).RootElement.EnumerateArray() -> let text (name: string) = item.GetProperty(name).GetString() |> string in {| Id = text "Id"; Kind = text "Kind"; Run = text "Run"; Story = text "Story"; Number = item.GetProperty("Number").GetInt32() |} ]
let chosen =
    match counts with
    | None -> items
    | Some counts -> counts |> List.collect (fun (kind, count) -> items |> List.filter (fun item -> item.Kind = kind) |> List.truncate count)
let d20s (page: Page) =
    page.Rolls |> List.collect (function Checked(_, _, _, roll, _) -> roll.Faces | Contested(_, roll, _, opposing, _) -> roll.Faces @ opposing.Faces | Attacked(_, _, _, roll, _, _, _, _) -> roll.Faces | _ -> [])
let engine = { Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults with Notebook = true }
let mode = (ModelGuard.detect "the pages").Result
let whole = Diagnostics.Stopwatch.StartNew()
for run, wanted in chosen |> List.groupBy _.Run do
    let stories = StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> Result.defaultWith failwith
    for item in wanted do
        let story = stories |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = item.Story)
        let earlier = story.Pages |> List.filter (fun page -> page.Number < item.Number)
        let page = story.Pages |> List.find (fun page -> page.Number = item.Number)
        let before = Evolve.ofPages earlier
        // A page with no d20 gets one face of every die, as `harvest` does.
        let dice = match d20s page with [] -> [ 1 ] | dice -> dice
        let mechanics = Mechanics.run (Rng.fixedRolls dice) before page.Actions
        let clock = Diagnostics.Stopwatch.StartNew()
        let step =
            try (Resolve.resolveWith None None None None None None false None None Encounter.defaultTier engine before mechanics earlier page.Input page.Actions (Rng.forPageMixed 552UL item.Number) ignore CancellationToken.None).Result
            with error -> Error error.Message
        let name (place: LocationId) = World.placeName before place
        let line =
            match step with
            | Error error -> Json.serialize {| Id = item.Id; Kind = item.Kind; Error = error |}
            | Ok step ->
                Json.serialize
                    {| Id = item.Id; Kind = item.Kind; Input = page.Input
                       Here = name before.PartyLocation
                       Party = World.heroes before |> List.map _.Name
                       Near = before.Locations.Keys |> Seq.filter (fun place -> place <> before.PartyLocation && Road.isNear earlier before place) |> Seq.map name |> List.ofSeq
                       Answer = step.Resolution
                       FirstOps = step.FirstOps
                       MovedTo = step.Events |> List.tryPick (function PartyMoved(place, _) -> Some(World.placeName step.World place) | _ -> None)
                       Reached = step.KeptSettleCalls |> List.exists (fun call -> call.Agent = "reachmoved")
                       Apart = step.KeptSettleCalls |> List.exists (fun call -> call.Agent = "reachapart")
                       MoveMade = step.MoveMade; MoveChecks = step.MoveChecks.Length
                       Rejected = step.First.Rejected.Length; Repaired = step.Repaired
                       Resolve = step.ResolveCall.Seconds; Tokens = step.ResolveCall.OutputTokens; Seconds = clock.Elapsed.TotalSeconds |}
        File.AppendAllText(out, line + "\n")
printfn $"done: {chosen.Length} pages in {whole.Elapsed.TotalMinutes:F1} min, %A{mode}"
