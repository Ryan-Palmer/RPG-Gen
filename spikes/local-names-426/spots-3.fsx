#r "../../.run/eval-426c/RPGGen.Core.dll"
#r "../../.run/eval-426c/RPGGen.Engine.dll"
#r "../../.run/eval-426c/RPGGen.Eval.dll"
open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// #426, the last set: 12 spots from the stories of `asks-start` (played on v2 with #484's places) and 12 from stories that
/// no set has used. dotnet fsi spikes/local-names-426/spots-3.fsx <run folder of asks-start>. Prints no line.
let startRun = fsi.CommandLineArgs[1]
let runs = "I:/Repos/RPGGen/evals/runs"
let used = ([ "asks"; "asks2"; "asks-plain" ] |> List.toArray |> Array.collect (fun set -> Directory.GetFiles $"evals/scenarios/{set}")) |> Array.map (File.ReadAllText >> fun text -> let json = System.Text.Json.JsonDocument.Parse(text).RootElement.GetProperty "from" in json.GetProperty("Run").GetString(), json.GetProperty("Scenario").GetString(), json.GetProperty("Seed").GetInt32()) |> Set.ofArray
let order (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("426c " + text)))
let isOpen (world: World) (seen: PlayersView.Seen) (place: LocationId) =
    world.Hubs.TryFind place = Some true
    && not ((PlayersView.unfound world Set.empty).Contains place)
    && not (world.Notebook.Secrets |> List.exists (fun secret -> not (Notebook.earned secret) && PlayersView.mayTell (EntityRef.Location place, world.Locations[place].Name) secret.Truth))
let speakers (world: World) =
    PlayersView.present world
    |> List.filter (fun person -> not (List.contains person.Id world.Party) && person.Attitude <> Hostile && person.Pronouns <> Some Pronouns.It && Sheet.canAct person)
let candidates =
    [ for folder in Directory.GetDirectories(runs, "2026122*") do
        let run = Path.GetFileName folder
        let file = Path.Combine(folder, "pages.jsonl")
        if (run = startRun || (String.Compare(run, "20261222") > 0 && String.Compare(run, "20261224-2115") < 0)) && File.Exists file && Directory.Exists(Path.Combine(folder, "stories")) && not (run.Contains "head") && not (run.Contains "roads") then
            let stories =
                try
                    File.ReadLines file
                    |> Seq.choose (fun line -> match Json.deserialize<Scorecard.SavedPage> line with Ok page -> Some page | _ -> None)
                    |> Seq.toList |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
                with _ -> []
            for (scenario, seed), story in stories do
                let opening = scenario.Split('-')[0]
                if Samples.scenarioOpenings.ContainsKey opening && not (used.Contains(run, scenario, seed)) then
                    let pages = story |> List.map _.Page
                    let spots =
                        [ for count in 2 .. (if run = startRun then pages.Length else min 9 (pages.Length - 1)) do
                            let now = List.truncate count pages
                            let now = List.truncate (count - 1) now @ [ { (List.last now) with Plotted = None; Arced = None } ]
                            let world = Evolve.ofPages now
                            if world.Combat.IsNone && world.Arc.IsSome && world.Party |> List.exists (fun id -> Sheet.canAct world.Characters[id]) && not (speakers (PlayersView.world now world)).IsEmpty then
                                let seen = PlayersView.seen now "" world
                                let hubs = seen.Unknown |> Set.filter (isOpen world seen) |> Set.map (fun place -> world.Locations[place].Name)
                                (List.last now).Number, hubs ]
                    // One spot a story, two from a new one: the first by the hash, of the pages with a hub if it has any.
                    let withHub = spots |> List.filter (snd >> Set.isEmpty >> not)
                    for page, hubs in (if withHub.IsEmpty then spots else withHub) |> List.sortBy (fun (page, _) -> order $"{run}{scenario}{seed}{page}") |> List.truncate (if run = startRun then 2 else 1) do
                        run, scenario, seed, page, hubs, opening ]
    |> List.sortBy (fun (run, scenario, seed, page, _, _) -> order $"{run} {scenario} {seed} {page}")
let picked isNew wanted count =
    candidates
    |> List.filter (fun (run, _, _, _, hubs, _) -> (run = startRun) = isNew && hubs.IsEmpty <> wanted)
    |> List.fold (fun chosen (_, scenario, _, _, hubs, opening as spot) ->
        let same test = chosen |> List.filter test |> List.length
        if chosen.Length < count
           && (isNew
               || (same (fun (_, other, _, _, _, _) -> other = scenario) < 2
                   && same (fun (_, _, _, _, _, other) -> other = opening) < 5
                   && same (fun (_, _, _, _, other, _) -> not (Set.intersect other hubs).IsEmpty) < 3)) then chosen @ [ spot ] else chosen) []
/// No start story has a hub that the players do not know (the arc writer used the opening's places), so the old half holds them.
let fresh = picked true true 12 @ picked true false 12 |> List.truncate 12
let freshHubs = fresh |> List.filter (fun (_, _, _, _, hubs, _) -> not hubs.IsEmpty) |> List.length
let oldCount = 24 - fresh.Length
let oldHubs = max (oldCount / 2) (8 - freshHubs)
let asks = fresh @ picked false true oldHubs @ picked false false (oldCount - oldHubs)
printfn "%d candidate stories; new %d (%d with a hub), old %d" candidates.Length fresh.Length freshHubs (asks.Length - fresh.Length)
let shuffled = asks |> List.sortBy (fun (run, scenario, seed, page, _, _) -> order $"again {run} {scenario} {seed} {page}")
let packet = StringBuilder()
for index, (run, scenario, seed, page, hubs, opening) in List.indexed shuffled do
    let key = $"ask-{index + 49}"
    printfn "%s %s %s s%d p%d hub %b" key run[9..] scenario seed page (not hubs.IsEmpty)
    let pages = Runner.startPages (Directory.GetCurrentDirectory()) { Name = key; Opening = opening; Setup = []; Player = Runner.Scripted []; From = Some { Run = run; Scenario = scenario; Seed = seed; Page = page } }
    let world = Evolve.ofPages pages
    let heroes = world.Party |> List.map (fun id -> world.Characters[id].Name) |> String.concat ", "
    let people = speakers (PlayersView.world pages world) |> List.map _.Name |> String.concat ", "
    packet.Append($"## {key}\nHeroes: {heroes}\nPeople here who can answer: {people}\n\nThe page before:\n\n").Append((List.last pages).Narration).Append("\n\n") |> ignore
    File.WriteAllText($".run/asks426d/{key}.start.json", Json.serialize {| Run = run; Scenario = scenario; Seed = seed; Page = page; Opening = opening |})
File.WriteAllText(".run/asks426d/packet.md", packet.ToString())
