// #211 step 1 (docs/design/story-arc.md §11): the arc writer before the opening, through the real prompts, schemas,
// checks and opening (Pipeline.openingWith). For each scenario opening and repeat: whether the arc passed code's checks
// on the first try (one call each of spine, detail and routes) or after the retry, the call counts and seconds, the
// arc, and the opening page written from it. Needs LM Studio with Gemma in play mode; nothing is stored as a story.
// dotnet build src/RPGGen.Eval, then: dotnet fsi spikes/phase7/arc_draft.fsx [repeats=3] [out=spikes/phase7/arc_draft.md]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.OpenAI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.OpenAI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/OpenAI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let repeats = args |> Array.tryHead |> Option.map int |> Option.defaultValue 3

let out =
    args
    |> Array.tryItem 1
    |> Option.defaultValue (Path.Combine(__SOURCE_DIRECTORY__, "arc_draft.md"))

let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let engine = Shared.create http Llm.defaults

/// The real writer, counting each call and its seconds.
let counted () =
    let calls = Collections.Concurrent.ConcurrentQueue<string * float>()
    let notes = Collections.Concurrent.ConcurrentQueue<string>()
    let real = ArcStep.writer engine

    let timed name (work: unit -> Threading.Tasks.Task<'result>) =
        task {
            let clock = Stopwatch.StartNew()
            let! result = work ()
            calls.Enqueue(name, clock.Elapsed.TotalSeconds)
            return result
        }

    calls,
    notes,
    { real with
        Noted = notes.Enqueue
        Spine = fun prompt ct -> timed "spine" (fun () -> real.Spine prompt ct)
        Detail = fun prompt ct -> timed "detail" (fun () -> real.Detail prompt ct)
        Routes = fun beats sites prompt ct -> timed "routes" (fun () -> real.Routes beats sites prompt ct) }

let lines = Collections.Generic.List<string>()
let allNotes = Collections.Generic.List<string>()
let say (line: string) = lines.Add line; printfn "%s" line

let results =
    [ for name in [ "bell"; "compass"; "greyhollow" ] do
          for repeat in 1..repeats do
              let calls, notes, writer = counted ()
              let clock = Stopwatch.StartNew()

              let page =
                  (Pipeline.openingWith (Some writer) engine Samples.openings[name] ignore CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()

              let seconds = clock.Elapsed.TotalSeconds
              let made = calls |> Seq.toList
              let count call = made |> List.filter (fst >> (=) call) |> List.length

              match page with
              | Error error ->
                  say $"## {name} {repeat}: OPENING FAILED: {error}"
                  yield name, repeat, false, false, seconds
              | Ok page ->
                  let world = Evolve.fold Evolve.empty page.Events
                  let arc = world.Arc
                  let detailed = arc |> Option.exists (fun arc -> arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Detailed))
                  let passed = detailed && arc |> Option.exists (StoryArc.problems >> List.isEmpty)
                  let first = passed && count "spine" = 1 && count "detail" = 1 && count "routes" = 1
                  say $"## {name} {repeat}"
                  say ""

                  say
                      $"""Checks: {(if passed then "pass" else "FAIL")} ({(if first then "first try" else "after retry or failed")}); calls spine {count "spine"}, detail {count "detail"}, routes {count "routes"}; arc calls {made |> List.sumBy snd:F1} s; opening {seconds:F1} s"""

                  say $"""Draft checks: {(if notes.IsEmpty then "none fired" else String.Join(", ", notes))}"""
                  allNotes.AddRange notes
                  say ""

                  match arc with
                  | Some arc when not passed ->
                      for problem in StoryArc.problems arc do
                          say $"Problem: {problem}"

                      if not detailed then say "Problem: act 1 not detailed"
                  | _ -> ()

                  match arc with
                  | Some arc ->
                      say "```"
                      say (ArcPrompts.arcText arc)
                      say $"OPENING SITUATION: {arc.Opening.Situation}"
                      say "ROUTES (act 1):"

                      for beat in StoryArc.beatsOf 1 arc do
                          for route in beat.Routes do
                              let site =
                                  route.Via
                                  |> Option.bind (fun key -> StoryArc.tryCast key arc)
                                  |> Option.map _.Name
                                  |> Option.defaultValue "anywhere"

                              say $"- [{StoryArc.beatKey beat.Key}] {route.Text} ({site})"

                      say "```"
                  | None -> say "(no arc)"

                  say ""
                  say "Opening page:"
                  say ""
                  say page.Narration
                  say ""
                  yield name, repeat, passed, first, (made |> List.sumBy snd) ]

let passed = results |> List.filter (fun (_, _, passed, _, _) -> passed) |> List.length
let first = results |> List.filter (fun (_, _, _, first, _) -> first) |> List.length
let times = results |> List.map (fun (_, _, _, _, seconds) -> seconds) |> List.sort
let p50 = if times.IsEmpty then 0.0 else times[times.Length / 2]
let slowest = if times.IsEmpty then 0.0 else List.max times

let summary =
    $"Summary: {passed} of {results.Length} pass code's checks ({first} on the first try); arc calls p50 {p50:F1} s, max {slowest:F1} s. Mark (§11 step 1): 8 of 9 pass the checks."

say summary

for kind in [ "onePlace"; "situation"; "underWay" ] do
    let count word = allNotes |> Seq.filter ((=) $"{kind} {word}") |> Seq.length
    say $"""Check {kind}: fired {count "fired"}, fixed by the redraft {count "fixed"}, kept failing {count "kept"}"""
File.WriteAllLines(out, lines)
