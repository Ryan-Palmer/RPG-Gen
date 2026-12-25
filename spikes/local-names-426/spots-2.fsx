#r "../../.run/eval-426b/RPGGen.Core.dll"
#r "../../.run/eval-426b/RPGGen.Engine.dll"
#r "../../.run/eval-426b/RPGGen.Eval.dll"
open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// #426, the second set: 24 spots from stories that the first did not use, with somebody who can answer and a hero who can
/// ask, and the 24 ordinary turns: the same rule, other stories, the line that was played next. Prints no line.
let runs = "I:/Repos/RPGGen/evals/runs"
let used = Directory.GetFiles("evals/scenarios/asks") |> Array.map (File.ReadAllText >> fun text -> let json = System.Text.Json.JsonDocument.Parse(text).RootElement.GetProperty "from" in json.GetProperty("Run").GetString(), json.GetProperty("Scenario").GetString(), json.GetProperty("Seed").GetInt32()) |> Set.ofArray
let order (text: string) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("426b " + text)))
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
        if String.Compare(run, "20261222") > 0 && String.Compare(run, "20261224-2115") < 0 && File.Exists file && Directory.Exists(Path.Combine(folder, "stories")) && not (run.Contains "head") && not (run.Contains "roads") then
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
                        [ for count in 2 .. min 9 (pages.Length - 1) do
                            let now = List.truncate count pages
                            let now = List.truncate (count - 1) now @ [ { (List.last now) with Plotted = None; Arced = None } ]
                            let world = Evolve.ofPages now
                            if world.Combat.IsNone && world.Arc.IsSome && world.Party |> List.exists (fun id -> Sheet.canAct world.Characters[id]) && not (speakers (PlayersView.world now world)).IsEmpty then
                                let seen = PlayersView.seen now "" world
                                let hubs = seen.Unknown |> Set.filter (isOpen world seen) |> Set.map (fun place -> world.Locations[place].Name)
                                (List.last now).Number, hubs ]
                    // One spot a story: the first by the hash, of the pages with a hub if it has any.
                    let withHub = spots |> List.filter (snd >> Set.isEmpty >> not)
                    match (if withHub.IsEmpty then spots else withHub) |> List.sortBy (fun (page, _) -> order $"{run}{scenario}{seed}{page}") with
                    | (page, hubs) :: _ -> run, scenario, seed, page, hubs, opening
                    | [] -> () ]
    |> List.sortBy (fun (run, scenario, seed, page, _, _) -> order $"{run} {scenario} {seed} {page}")
/// `taken`: spots of another set, whose stories are left out.
let picked taken wanted count =
    candidates
    |> List.filter (fun (run, scenario, seed, _, hubs, _) ->
        hubs.IsEmpty <> wanted && not (taken |> List.exists (fun (other, name, number, _, _, _) -> (other, name, number) = (run, scenario, seed))))
    |> List.fold (fun chosen (_, scenario, _, _, hubs, opening as spot) ->
        let same test = chosen |> List.filter test |> List.length
        if chosen.Length < count
           && same (fun (_, other, _, _, _, _) -> other = scenario) < 2
           && same (fun (_, _, _, _, _, other) -> other = opening) < 5
           && same (fun (_, _, _, _, other, _) -> not (Set.intersect other hubs).IsEmpty) < 2 then chosen @ [ spot ] else chosen) []
let asks = picked [] true 12 @ picked [] false 12
let plain = picked asks true 12 @ picked asks false 12
printfn "%d candidate stories; asks %d, ordinary %d" candidates.Length asks.Length plain.Length
let shuffled = asks |> List.sortBy (fun (run, scenario, seed, _, _, _) -> order $"again {run} {scenario} {seed}")
let packet = StringBuilder()
for index, (run, scenario, seed, page, hubs, opening) in List.indexed shuffled do
    let key = $"ask-{index + 25}"
    printfn "%s %s %s s%d p%d hub %b" key run[9..] scenario seed page (not hubs.IsEmpty)
    let pages = Runner.startPages (Directory.GetCurrentDirectory()) { Name = key; Opening = opening; Setup = []; Player = Runner.Scripted []; From = Some { Run = run; Scenario = scenario; Seed = seed; Page = page } }
    let world = Evolve.ofPages pages
    let heroes = world.Party |> List.map (fun id -> world.Characters[id].Name) |> String.concat ", "
    let people = speakers (PlayersView.world pages world) |> List.map _.Name |> String.concat ", "
    packet.Append($"## {key}\nHeroes: {heroes}\nPeople here who can answer: {people}\n\nThe page before:\n\n").Append((List.last pages).Narration).Append("\n\n") |> ignore
    File.WriteAllText($".run/asks426b/{key}.start.json", Json.serialize {| Run = run; Scenario = scenario; Seed = seed; Page = page; Opening = opening |})
File.WriteAllText(".run/asks426b/packet.md", packet.ToString())
Directory.CreateDirectory "evals/scenarios/asks-plain" |> ignore
let written = Text.Json.JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
for index, (run, scenario, seed, page, _, opening) in List.indexed plain do
    let next =
        File.ReadLines $"{runs}/{run}/pages.jsonl"
        |> Seq.pick (fun line -> match Json.deserialize<Scorecard.SavedPage> line with Ok saved when saved.Scenario = scenario && saved.Seed = seed && saved.Page.Number = page + 1 -> Some saved.Page.Input | _ -> None)
    let set = {| from = {| Page = page; Run = run; Scenario = scenario; Seed = seed |}; opening = opening; script = [ next ] |}
    File.WriteAllText($"evals/scenarios/asks-plain/plain-{index + 1:D2}.json", Text.Json.JsonSerializer.Serialize(set, written) + "\n")
