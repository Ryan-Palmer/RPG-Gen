// #327 run 1 (docs/design/world-first.md section 9): H, today's spine request, against S, the same request with a short roll by code:
// threat, stake, whose plan it is, and six named people. Six worlds without a main quest from the player, 8 plans each in each arm;
// and S on the six typed briefs, once each. The app's own writer, checks and one retry (ArcStep.twice, StoryArc.ofSpine).
// Writes evals/runs/<stamp>-327-run1/: drafts.jsonl. pack.fsx makes the readers' files from it.
// After run 1 the roll gives the plan's owner to all three acts, with a second person who helps or hinders them.
// tune: S alone on run 1's six worlds. final: H and S on the six new worlds of worlds2.json, and S on the briefs.
// Run 1 itself is this file at c46e6743.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/world-first-327/run1.fsx <dry | tune | final | smoke>
//   dry: no model, prints every world's rolls and one S request. smoke: one plan of each arm, on a sample world.
#load "../refs.fsx"
#load "tables.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let mode = fsi.CommandLineArgs[1]
let text (name: string) (node: JsonNode) = (nonNull node[name]).ToString()
let samples = [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ]
let heroes = samples |> List.collect (snd >> _.Party)

let worldsOf (file: string) =
    [ for node in (nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file))))).AsArray() |> Seq.choose Option.ofObj do
          text "Id" node,
          { Samples.compass with
              Bible =
                  { Title = text "Title" node; Genre = text "Genre" node; Tone = text "Tone" node; Magic = text "Magic" node
                    Limits = text "Limits" node; ArtStyle = text "ArtStyle" node }
              StartName = text "StartName" node
              StartDescription = text "StartDescription" node
              StartVisual = text "StartVisual" node
              Weather = text "Weather" node
              Party =
                  [ for hero in (nonNull node["Party"]).AsArray() |> Seq.choose Option.ofObj do
                        let like = heroes |> List.find (fun known -> known.Class = text "Class" hero)
                        { like with
                            Name = text "Name" hero; Concept = text "Concept" hero
                            Visual = text "Visual" hero; Description = text "Description" hero } ] } ]

let made = worldsOf "worlds.json"
let fresh = worldsOf "worlds2.json"

/// `Setup.opening` gives the world of the opening page.
let worldOf (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok setup -> Evolve.fold Evolve.empty setup
    | Error problems -> failwith $"%A{problems}"

let briefs =
    [ for item in (nonNull (JsonNode.Parse(File.ReadAllText "evals/briefs/typed.json"))).AsArray() |> Seq.choose Option.ofObj do
          let brief = Json.deserialize<QuestBrief> ((nonNull item["Brief"]).ToJsonString()) |> Result.defaultWith failwith
          let spec = samples |> List.find (fst >> (=) (text "Opening" item)) |> snd
          text "Id" item, { spec with Brief = Some brief } ]

/// The roll, by world and repeat. Threats and stakes go round from a shuffled start, so 8 plans of a world have 8 threats.
let roll (id: string) (repeat: int) : Tables.Roll = Tables.roll id repeat

let rolledLines (world: World) (rolled: Tables.Roll) =
    let owner = rolled.People.Head
    let person (who: Tables.Person) = $"  - {who.Name} ({who.Pronouns}), {who.Trade}"
    [ yield "ALREADY SETTLED FOR THIS STORY (build it on these; the world's own rules come first):"
      if world.Brief.IsNone then
          yield $"- The danger is {rolled.Threat}. What is at stake is {rolled.Stake}. Where a party member already has a quest, this danger is what stands in its way."
          let second = rolled.People[1]
          yield $"- The plan behind it is {owner.Name}'s, from the first act to the last: {owner.Name} owns the front of all three acts."
          yield (if rolled.Helps then $"- {second.Name} helps {owner.Name} with it." else $"- {second.Name} stands in {owner.Name}'s way.")
      let others = if world.Brief.IsSome then "Beside those the player asked for, name" else "Name"
      yield $"- The people of the story. Put each one the story needs in the Cast by this exact name, with these pronouns and this trade. {others} no other person; a nameless crowd or a creature may be added."
      yield! rolled.People |> List.map person ]
    |> String.concat "\n"

let request (arm: string) (world: World) (rolled: Tables.Roll) =
    let head = ArcPrompts.spineUser None world [] world.Locations[world.PartyLocation]
    match arm with
    | "H" -> head
    | _ ->
        let at = head.IndexOf "WRITE NOW:"
        head.Substring(0, at) + rolledLines world rolled + "\n\n" + head.Substring at

let jobs =
    let worlds, arms = if mode = "final" then fresh, [ "H"; "S" ] else samples @ made, [ "S" ]
    [ for repeat in 1..8 do
          for id, spec in worlds do
              for arm in arms -> id, repeat, arm, spec
      if mode = "final" then
          for id, spec in briefs -> id, 1, "S", spec ]

if mode = "dry" then
    for id, spec in samples @ made @ fresh @ briefs do
        let world = worldOf spec
        for repeat in 1..(if spec.Brief.IsSome then 1 else 8) do
            let rolled = roll id repeat
            let people = rolled.People |> List.map (fun who -> $"{who.Name} ({who.Pronouns}) {who.Trade}") |> String.concat "; "
            printfn $"{id} {repeat}: {rolled.Threat} | {rolled.Stake} | {people}"
        request "H" world (roll id 1) |> ignore
    let id, spec = made.Head
    printfn "%s" (request "S" (worldOf spec) (roll id 1))
    printfn $"{jobs.Length} plans"
else
    let live = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder root, RunsRoot.runId $"327-{mode}")
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded live))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let writer = ArcStep.writer (Shared.create http Llm.defaults)
    let ct = CancellationToken.None

    for id, repeat, arm, spec in (if mode = "smoke" then List.truncate 2 jobs else jobs) do
        (ModelGuard.ensure (ModelGuard.live live) $"before {id} {repeat}").GetAwaiter().GetResult()
        let world = worldOf spec
        let rolled = roll id repeat
        let clock = Diagnostics.Stopwatch.StartNew()
        let arc =
            (ArcStep.twice writer.Spine (StoryArc.ofSpine world world.PartyLocation 0) (request arm world rolled) ct).GetAwaiter().GetResult()
        let line =
            {| World = id; Repeat = repeat; Arm = arm; Seconds = clock.Elapsed.TotalSeconds
               Rolled = (if arm = "S" then rolled.People |> List.map _.Name else [])
               Arc = Result.toOption arc
               Error = (match arc with Error error -> Some error | Ok _ -> None) |}
        File.AppendAllLines(Path.Combine(folder, "drafts.jsonl"), [ Json.serialize line ])
        printfn $"{DateTime.Now.ToLongTimeString()} {id} {repeat} {arm} {clock.Elapsed.TotalSeconds:F1} s"
    printfn $"written: {folder}"
