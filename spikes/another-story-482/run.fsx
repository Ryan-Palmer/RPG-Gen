// #482: makes the plans (docs/design/another-story.md § 4). The arc's shape only.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/another-story-482/run.fsx <runs folder> <dry | step1 | step2 <T | K> <minutes>>
//   dry: no model, prints one request of each kind.  step1: T and K on the six used worlds, told of one and of four saved plans.
//   step2: on the 8 new worlds, story 1, then stories 2 to 5 in the way given and 2 to 4 as today. The fifth stories come last
//   and are left out once the minutes are used.
#load "common.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

let runs, mode = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let worldOf (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok setup -> Evolve.fold Evolve.empty setup
    | Error problems -> failwith $"%A{problems}"

let today (world: World) = ArcPrompts.spineUser None world [] world.Locations[world.PartyLocation]

if mode = "dry" then
    for id, spec in usedWorlds @ newWorlds do printfn $"{id}: {(today (worldOf spec)).Length} characters"
    let id, spec = usedWorlds.Head
    let stories = savedPlans runs id
    printfn $"{today (worldOf spec)}{toldBlock stories}\n\n--------{kindBlock (pickKind id [])}"
    for id, _ in usedWorlds do printfn $"{id}: {(savedPlans runs id).Length} saved plans, {(toldBlock (savedPlans runs id)).Length} characters"
else
    let live = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let folder = Path.Combine(runs, RunsRoot.runId $"""482-{String.concat "-" (Array.truncate 2 fsi.CommandLineArgs[2..])}""")
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded live))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let writer = ArcStep.writer (Shared.create http Llm.defaults)
    let ct = CancellationToken.None
    let whole = Diagnostics.Stopwatch.StartNew()

    /// A told story's kinds: a YES in either order, as a sequel asks it (ArcStep.oldThreats).
    let kindsOf (arc: Arc) =
        Sequel.threats
        |> List.filter (fun threat ->
            (writer.Odds "threatcheck" ArcPrompts.threatRule (ArcPrompts.threatQuestion arc threat) ct).GetAwaiter().GetResult()
            |> List.exists (fun order -> Odds.allAtLeast 0.5 [ "YES"; "NO" ] "YES" [ order ]))

    let plan (id: string) (spec: Setup.OpeningSpec) (arm: string) (story: int) (told: int) (kind: string option) (block: string) =
        (ModelGuard.ensure (ModelGuard.live live) $"before {id} {arm} {story}").GetAwaiter().GetResult()
        let world = worldOf spec
        let clock = Diagnostics.Stopwatch.StartNew()
        let arc = (ArcStep.twice writer.Spine (StoryArc.ofSpine world world.PartyLocation 0) (today world + block) ct).GetAwaiter().GetResult()
        let draft =
            { World = id; Arm = arm; Story = story; Told = told; Kind = kind; Block = block; Seconds = clock.Elapsed.TotalSeconds
              Arc = Result.toOption arc
              Error = (match arc with Error error -> Some error | Ok _ -> None) }
        File.AppendAllLines(Path.Combine(folder, "drafts.jsonl"), [ Json.serialize draft ])
        printfn $"{whole.Elapsed.TotalMinutes:F1} min: {id} {arm} {story}, {draft.Seconds:F1} s"
        draft

    if mode = "step1" then
        for id, spec in usedWorlds do
            let stories = savedPlans runs id
            let kinds = stories |> List.map kindsOf
            for told in [ 1; 4 ] do
                plan id spec "T" (told + 1) told None (toldBlock (List.truncate told stories)) |> ignore
                let kind = pickKind $"{id}{told}" (kinds |> List.truncate told |> List.concat)
                plan id spec "K" (told + 1) told (Some kind) (kindBlock kind) |> ignore
    else
        let way, minutes = fsi.CommandLineArgs[3], float fsi.CommandLineArgs[4]

        /// The next story of a row in the way under test. `had`: the kinds so far (K).
        let next id spec (row: Draft list, had: string list) =
            let told = row |> List.choose _.Arc
            let story = row.Length + 1
            if way = "T" then
                row @ [ plan id spec "T" story told.Length None (toldBlock told) ], had
            else
                let kind = pickKind $"{id}{story}" had
                row @ [ plan id spec "K" story told.Length (Some kind) (kindBlock kind) ], had @ [ kind ]

        let rows =
            [ for id, spec in newWorlds do
                  let first = plan id spec "H" 1 0 None ""
                  let had = if way = "K" then first.Arc |> Option.map kindsOf |> Option.defaultValue [] else []
                  let row =
                      [ 2..4 ]
                      |> List.fold
                          (fun row story ->
                              plan id spec "H" story 0 None "" |> ignore
                              next id spec row)
                          ([ first ], had)
                  id, spec, row ]

        for id, spec, row in rows do
            if whole.Elapsed.TotalMinutes < minutes - 0.4 then next id spec row |> ignore else printfn $"{id}: no fifth story, the time is used"
    printfn $"written: {folder}, {whole.Elapsed.TotalMinutes:F1} min"
