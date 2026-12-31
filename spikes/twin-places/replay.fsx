// Which saved pages made a place with the name of a known one, and which of them today's rules would still make. No model.
// The answer's own ops go through `Decide` again, in the world before the page. Build first.
//   dotnet fsi spikes/twin-places/replay.fsx <runs, or the app's stories> [<details, in .run>]
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core

let context: Decide.Context = Decide.unchecked (Rng.seeded 1UL)

/// How many ways lie between two places; None where no way leads.
let steps (world: World) (from: LocationId) (toward: LocationId) =
    let rec go count seen edge =
        if Set.contains toward edge then Some count
        elif Set.isEmpty edge then None
        else
            let seen = Set.union seen edge

            let next =
                edge
                |> Seq.collect (fun place -> world.Locations.TryFind place |> Option.map _.Exits |> Option.defaultValue [] |> List.map _.To)
                |> Set.ofSeq

            go (count + 1) seen (Set.difference next seen)

    go 0 Set.empty (Set.singleton from)

type Twin = { Turn: Saved.Turn; Made: NewLocation; Known: Location; Joint: LocationId option; Steps: int option; World: World }

/// The ops one by one, each in the world that the ones before it left: every new place whose name was there already.
let twinsOf (turn: Saved.Turn) =
    let folder (world: World, found) op =
        let after, events, _ = Decide.applyOps context world [ op ]

        let twin =
            match op with
            | CreateLocation spec when events |> List.exists _.IsLocationCreated ->
                let joint =
                    match spec.ConnectTo with
                    | None -> Some world.PartyLocation
                    | Some(Place "here") -> Some world.PartyLocation
                    | Some(Place id) -> Some(LocationId(id.Trim().ToLowerInvariant()))

                world.Locations.Values
                |> Seq.filter (fun place -> Slug.samePlace place.Name spec.Name)
                |> Seq.map (fun known ->
                    { Turn = turn; Made = spec; Known = known; Joint = joint; World = world
                      Steps = joint |> Option.bind (fun joint -> steps world joint known.Id) })
                |> Seq.sortBy (fun twin -> twin.Steps |> Option.defaultValue 999)
                |> Seq.tryHead
            | _ -> None

        after, found @ Option.toList twin

    // Code's own signs ("a trail ran off toward the Fish Market") join two known places before the answer is judged.
    let joined =
        turn.Page.Events
        |> List.takeWhile (_.IsLocationCreated >> not)
        |> List.filter (function
            | ExitAdded(from, way) -> turn.Before.Locations.ContainsKey from && turn.Before.Locations.ContainsKey way.To
            | _ -> false)

    // Fight worlds refuse every entering; the fight is not the question here.
    turn.Page.Requested |> List.fold folder (Evolve.fold { turn.Before with Combat = None } joined, []) |> snd

/// The app's own stories, one folder each; a run's folder holds no story of that kind.
let played (root: string) =
    Directory.GetDirectories root
    |> Seq.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Seq.choose (fun folder ->
        match RPGGen.Engine.Store.loadWith ignore (RPGGen.Engine.Store.StoriesRoot root) (Path.GetFileName folder) with
        | Ok story ->
            let saved: RPGGen.Eval.StoryJudge.Story = { Scenario = Path.GetFileName folder; Seed = 0; Pages = story.Pages }
            Some("00000000", saved)
        | Error _ -> None)

let turns =
    (let root = fsi.CommandLineArgs[1]
     if Path.GetFileName root = "stories" then played root else Saved.stories root)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let old same =
    turns
    |> List.filter (fun turn ->
        turn.Page.Events
        |> List.exists (function
            | LocationCreated place -> turn.Before.Locations.Values |> Seq.exists (fun known -> same known.Name place.Name)
            | _ -> false))

let made = turns |> List.sumBy (fun turn -> turn.Page.Events |> List.filter _.IsLocationCreated |> List.length)
printfn $"{turns.Length} different turn pages; {made} places made"
let saved = old Slug.samePlace
printfn $"pages that made a twin, as saved: {(old StoryArc.sameName).Length} by the name as written, {saved.Length} but for 'the'"
let twins = turns |> List.collect twinsOf
printfn $"today's rules, the same answers: {twins.Length} twins on {(twins |> List.distinctBy (fun twin -> twin.Turn.Run, twin.Turn.Story, twin.Turn.Page.Number)).Length} pages"
let day (turn: Saved.Turn) = turn.Run.Substring(0, 8)
let perDay = saved |> List.countBy day |> Map.ofList
let now = twins |> List.countBy (_.Turn >> day) |> Map.ofList
for date in Seq.append perDay.Keys now.Keys |> Seq.distinct |> Seq.sort do
    printfn "  %s saved %3d today %3d" date (perDay.TryFind date |> Option.defaultValue 0) (now.TryFind date |> Option.defaultValue 0)
printfn "ways between the joint and the known one:"
for steps, some in twins |> List.groupBy _.Steps |> List.sortBy fst do
    printfn "  %A: %d, entered %d" steps some.Length (some |> List.filter _.Made.PartyEntersNow |> List.length)

match Array.tryItem 2 fsi.CommandLineArgs with
| Some path ->
    File.WriteAllLines(path,
        [ for twin in twins do
              let name = Option.map (World.placeName twin.World) >> Option.defaultValue "-"
              $"## {twin.Turn.Run} {twin.Turn.Story} p{twin.Turn.Page.Number} steps {twin.Steps} enters {twin.Made.PartyEntersNow} party at {World.placeName twin.World twin.World.PartyLocation}"
              $"IN: {twin.Turn.Page.Input}"
              $"KNOWN {twin.Known.Name} [{Id.location twin.Known.Id}] beside " + (twin.Known.Exits |> List.map (fun way -> World.placeName twin.World way.To) |> String.concat ", ") + $": {twin.Known.Description}"
              $"MADE {twin.Made.Name} joined to {name twin.Joint}: {twin.Made.Description}"
              $"BEAT: {twin.Turn.Page.Beat}"
              "" ])
| None -> ()
