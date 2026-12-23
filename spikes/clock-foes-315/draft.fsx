// #315: the plotter's own clocks on a set's situations, asked as play asks (NotebookPrompts.plotUser, Schema.plan,
// Notebook.merge). Writes a run folder: outcomes.jsonl (each clock and who it says comes) and read.md, the same clocks
// for the blind readers without that answer, in an order that says nothing.
// Usage: dotnet fsi spikes/clock-foes-315/draft.fsx <tune|blind> <repeats> <label> [<variant>]
//        dotnet fsi spikes/clock-foes-315/draft.fsx <tune|blind> check     (no model: every request is built)
#load "situations.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Situations

let args = fsi.CommandLineArgs |> Array.skip 1
let cases = load args[0]

/// Tuning only: "first" asks who comes before the steps are written; "kinds" lists the kinds in the request; "head" is
/// the plotter before #315, with no word of who comes, to compare the rest of the plan with.
let variant = if args.Length > 3 then args[3].Split '+' |> Set.ofArray else Set.empty

/// The plan without `Comes`, as the plotter wrote it before #315.
type HeadClock = { Name: string; Owner: OwnerId; Wants: string; Steps: string list; Pace: ClockPace }
type HeadPlan = { Secrets: Plot.Secret list; Clocks: HeadClock list; Scene: Plot.Scene }

let headPlotter =
    let from, until = NotebookPrompts.plotter.IndexOf " Comes: who comes", NotebookPrompts.plotter.IndexOf " Pace: Fast, Steady"
    if from < 0 || until < from then failwith "the plotter's words on who comes have moved"
    NotebookPrompts.plotter.Remove(from, until - from)

let schemaFor (world: World) =
    let text = Schema.plan world
    if variant.Contains "head" then
        let root = JsonNode.Parse(text)
        let clock = root["properties"].["Clocks"].["items"]
        clock["properties"].AsObject().Remove "Comes" |> ignore
        clock["required"] <- JsonArray([| for name in [ "Name"; "Owner"; "Wants"; "Steps"; "Pace" ] -> JsonValue.Create name :> JsonNode |])
        root.ToJsonString()
    elif not (variant.Contains "first") then text
    else
        let root = JsonNode.Parse(text)
        let clock = root["properties"].["Clocks"].["items"]
        let properties = clock["properties"].AsObject()
        let order = [ "Name"; "Owner"; "Wants"; "Comes"; "Steps"; "Pace" ]
        let held = order |> List.map (fun name -> let node = properties[name] in properties.Remove name |> ignore; name, node)
        for name, node in held do properties.Add(name, node)
        clock["required"] <- JsonArray([| for name in order -> JsonValue.Create name :> JsonNode |])
        root.ToJsonString()

let request (case: Case) =
    let world = Evolve.ofPages case.Pages
    let prompt = NotebookPrompts.plotUser world case.Pages case.Wanted case.LastScene
    let kinds = Dangers.kinds world |> String.concat ", "
    world, (if variant.Contains "kinds" then prompt.Replace("- Clocks: one new clock.", $"- Clocks: one new clock. The kinds of creature a new foe can be: {kinds}.") else prompt)

if args[1] = "check" then
    for case in cases do
        let world, prompt = request case
        if not (prompt.Contains "Clocks: one new clock") then failwith $"{case.Id}: no clock asked for"
        schemaFor world |> ignore
        printfn "%-44s pages %2d  running %d  people %d  prompt %d chars" case.Id case.Pages.Length (Notebook.runningClocks world.Notebook).Length (World.present world).Length prompt.Length
    printfn "%d cases" cases.Length
    exit 0

let repeats, label = int args[1], args[2]
let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
Directory.CreateDirectory folder |> ignore
let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let headAgent = Llm.agent (Llm.chatClient engine.Http engine.Settings) "plotter" headPlotter 0.8f

let plan (world: World) (prompt: string) : Result<Plot.Plan, string> =
    if variant.Contains "head" then
        let result, _, _ = (Llm.runJson<HeadPlan> headAgent "plan" (schemaFor world) prompt CancellationToken.None).GetAwaiter().GetResult()
        result
        |> Result.map (fun plan ->
            { Secrets = plan.Secrets
              Scene = plan.Scene
              Clocks =
                [ for clock in plan.Clocks ->
                      { Name = clock.Name; Owner = clock.Owner; Wants = clock.Wants; Steps = clock.Steps; Pace = clock.Pace
                        Comes = Arrival.Nobody NoFoe.Sign } ] })
    else
        let result, _, _ = (Llm.runJson<Plot.Plan> engine.Plotter "plan" (schemaFor world) prompt CancellationToken.None).GetAwaiter().GetResult()
        result

let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()

type Row = { Key: string; Case: string; Repeat: int; Seconds: float; Problem: string; Place: string; Clock: ProgressClock option; Foes: bool; Said: string; Plan: Plot.Plan option }

let rows =
    [ for repeat in 1..repeats do
          for case in cases do
              (ModelGuard.ensure (ModelGuard.live mode) "before a plan").GetAwaiter().GetResult()
              let world, prompt = request case
              let watch = Diagnostics.Stopwatch.StartNew()
              let result = plan world prompt
              let clock, problem =
                  match result with
                  | Error error -> None, error.Split('\n')[0]
                  | Ok plan ->
                      let merged = Notebook.merge world (List.last case.Pages).Number case.Wanted [] plan world.Notebook
                      (merged.Clocks |> List.skip world.Notebook.Clocks.Length |> List.tryHead), ""
              let row =
                  { Key = ""; Case = case.Id; Repeat = repeat; Seconds = Math.Round(watch.Elapsed.TotalSeconds, 2); Problem = problem
                    Place = world.Locations[world.PartyLocation].Name; Clock = clock
                    Plan = Result.toOption result
                    Foes = clock |> Option.bind _.Comes |> Option.exists (fun comes -> not comes.IsNobody)
                    Said =
                      match clock |> Option.bind _.Comes with
                      | Some(Arrival.Someone who) -> $"{world.Characters[who].Name} (already in the story, {world.Characters[who].Attitude})"
                      | Some(Arrival.NewFoe foe) -> let (FoeKind kind) = foe.Kind in $"{foe.Name} (new, {kind}): {foe.Look}"
                      | Some(Arrival.Nobody why) -> $"nobody ({why})"
                      | None -> "-" }
              printfn "r%d %-44s %5.1fs %s" repeat case.Id row.Seconds (if problem = "" then row.Said else problem)
              yield row, world ]

// The readers' order: by a hash of the clock's words.
let shuffled =
    rows
    |> List.filter (fun (row, _) -> row.Clock.IsSome)
    |> List.sortBy (fun (row, _) -> Rng.seeded (uint64 (row.Clock.Value.Name + String.concat "" row.Clock.Value.Steps |> Seq.fold (fun hash letter -> hash * 31UL + uint64 letter) 7UL)) |> string)
    |> List.mapi (fun index (row, world) -> { row with Key = $"k{index + 1:D3}" }, world)

for row in (shuffled |> List.map fst) @ (rows |> List.map fst |> List.filter _.Clock.IsNone) do
    Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) row

File.WriteAllLines(
    Path.Combine(folder, "read.md"),
    [ for row, world in shuffled do
          let clock = row.Clock.Value
          let party = world.Party |> List.map (fun id -> world.Characters[id].Name) |> String.concat ", "
          let others = World.present world |> List.filter (fun one -> one.Kind = NonPlayer) |> List.map (fun one -> $"{one.Name} ({one.Concept})")
          let owner = clock.Owner |> Option.map (fun who -> world.Characters[who].Name) |> Option.defaultValue "nobody"
          yield $"## {row.Key}: {clock.Name}"
          let present = if others.IsEmpty then "no one" else String.concat "; " others
          yield $"The party ({party}) is at {row.Place}. With them: {present}. The plan's owner: {owner}."
          yield! clock.Steps |> List.mapi (fun index step -> $"{index + 1}. {step}")
          yield "" ])

let made = rows |> List.map fst
printfn "%d plans, %d with a clock, %d that bring someone; median %.1f s" made.Length shuffled.Length (made |> List.filter _.Foes |> List.length) (Stats.median (made |> List.map _.Seconds))
printfn "commit %s variant %s; written: %s" BuildStamp.current.Commit (String.concat "+" variant) folder
