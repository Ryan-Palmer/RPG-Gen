// #564, docs/design/act-lost.md section 4: last pages of stories whose last act is lost, played once by this build. LM Studio with Gemma.
// dotnet fsi spikes/act-lost-564/last-pages.fsx <out folder> <skip> <count> [--dry]
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let out, skip, count, dry = args[1], int args[2], int args[3], Array.contains "--dry" args
let lines = [ "We talk over what has happened and decide what to do now."; "Is it over? Have we done what we came here for?" ]

/// A story with its act in play made the last one, and lost.
let lastAct (pages: Page list) =
    let world = Evolve.ofPages pages
    match world.Arc |> Option.filter _.Closed.IsNone, world.Arc |> Option.bind StoryArc.current with
    | Some arc, Some act when world.Combat.IsNone && world.Serving.IsNone && not (World.allDown world) && not (World.partyDead world) ->
        let beats = StoryArc.beatsOf act.Number arc
        let died = beats |> List.exists (fun beat -> beat.Turn && beat.Lost.IsSome)
        if not died then None else
        let last = List.last pages
        let short = ArcDrafted { arc with Acts = arc.Acts |> List.filter (fun other -> other.Number <= act.Number) }
        let gone = beats |> List.filter StoryArc.waiting |> List.map (fun beat -> BeatGone(beat.Key, last.Number))
        let arced = (last.Arced |> Option.defaultValue []) @ (short :: gone)
        let lost = List.take (pages.Length - 1) pages @ [ { last with Arced = Some arced } ]
        let ended = NewTurn.ended (Evolve.ofPages lost) last.Number
        let ready = List.take (pages.Length - 1) pages @ [ { last with Arced = Some(arced @ ended) } ]
        let world = Evolve.ofPages ready
        if StoryArc.closing world then Some(gone.IsEmpty, ready) else None
    | _ -> None

let found =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun f -> Path.GetFileName f >= "20261217") |> Array.sort do
          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              let pages = story.Pages |> List.ofSeq |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
              if pages.Length > 5 then
                  match (try lastAct pages with _ -> None) with
                  | Some(isStuck, ready) -> isStuck, folder, story.Scenario, story.Seed, ready
                  | None -> () ]
    // The stuck ones first; one of each scenario.
    |> List.sortBy (fun (isStuck, folder, _, _, _) -> not isStuck, folder)
    |> List.distinctBy (fun (_, _, scenario, _, _) -> scenario)

printfn "%d stories" found.Length
for stuck, folder, scenario, seed, ready in found do printfn "  %b %s %s/%d %d pages" stuck (Path.GetFileName folder) scenario seed ready.Length

let play () =
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = { Shared.create http Llm.defaults with Notebook = true }
    let clock = Diagnostics.Stopwatch.StartNew()
    Directory.CreateDirectory out |> ignore
    for index, (_, folder, scenario, seed, ready) in found |> List.skip skip |> List.truncate count |> List.indexed do
        if clock.Elapsed.TotalSeconds > 150.0 then printfn "stopped by the clock before %s" scenario
        else
            let line = lines[index % 2]
            ArcPrompts.noteLines (Evolve.ofPages ready) ready.Length |> List.iter (printfn "NOTE %s")
            let story = Store.load (Store.StoriesRoot(Path.Combine(folder, "stories"))) $"{scenario}-s{seed}" |> Result.defaultWith (fun error -> failwithf "%A" error)
            match (Pipeline.turnOrAsk engine story.Header ready (Shared.PlayerTurn.first line) ignore CancellationToken.None).Result with
            | Ok(Shared.Turned.Written page) ->
                let world = Evolve.ofPages ready
                let arc = world.Arc.Value
                let text =
                    [ yield $"# Page set {skip + index + 1}"
                      yield "\n## The story so far (what the players read, one summary a page, then the last two pages in full)\n"
                      for page in ready do yield $"- Page {page.Number}: {page.Summary}"
                      for page in ready |> List.skip (max 0 (ready.Length - 2)) do yield $"\n### Page {page.Number} in full\n\n{page.Narration}"
                      yield "\n## What the plan holds that the players have NOT been told (for question 2)\n"
                      yield $"- The plan: {arc.Throughline}"
                      for secret in world.Notebook.Secrets |> List.filter (Notebook.earned >> not) do yield $"- {secret.Truth}"
                      for beat in arc.Beats |> List.filter _.Reached.IsNone do yield $"- An event that did not happen: {beat.What}"
                      for entry in arc.Cast do yield $"- {entry.Name}: {entry.Role}"
                      yield $"\nThe question that the whole story asked: {arc.Ending}"
                      yield $"\n## THE LAST PAGE, to be judged\n\nThe players typed: \"{line}\"\n\n{page.Narration}" ]
                File.WriteAllText(Path.Combine(out, $"set-{skip + index + 1}.md"), String.concat "\n" text)
                File.AppendAllText(Path.Combine(out, "beats.txt"), $"{scenario}\nBEAT {page.Beat}\nSUMMARY {page.Summary}\n\n")
                printfn "%s: written, %.0f s so far" scenario clock.Elapsed.TotalSeconds
            | other -> printfn "%s: no page, %.300A" scenario other

if not dry then play ()
