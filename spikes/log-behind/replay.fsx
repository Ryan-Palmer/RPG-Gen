// #573 built: the app's own Beside over the same saved stories, with the answers of the run (no model).
//   dotnet fsi spikes/log-behind/replay.fsx <folder with set-*.json>
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let folder = fsi.CommandLineArgs[1]
type Answer = { id: string; odds: Map<string, float> option list }
/// (run, story, page, name) -> is the person with the heroes, by the app's own rule, and the words that were asked about
let answered =
    [ for set, file in [ "read", "tuned"; "unread", "unread"; "rest", "rest" ] do
          let odds = File.ReadAllLines $"spikes/log-behind/{file}.jsonl" |> Array.map (Json.deserialize<Answer> >> Result.defaultWith failwith >> fun answer -> answer.id, answer.odds) |> Map.ofArray
          for item in (JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, $"set-{set}.json")))).RootElement.EnumerateArray() do
              let text (name: string) = item.GetProperty(name).GetString() |> string
              let toLetters order found =
                  List.zip Beside.letters order
                  |> List.map (fun (letter, where) -> letter, Map.find (match where with Beside.Where.With -> "with" | Beside.Where.Apart -> "apart" | Beside.Where.Told -> "told") found)
                  |> Map.ofList
              let answers = List.zip Beside.orders odds[text "Id"] |> List.map (fun (order, found) -> order, found |> Option.map (toLetters order))
              (text "Run", text "Story", item.GetProperty("Page").GetInt32(), text "Who"), (Beside.isWith answers, text "Heroes") ]
    |> Map.ofList
let mutable asked, moves, notInRun, otherHeroes = Set.empty, [], 0, 0
for run in answered.Keys |> Seq.map (fun (run, _, _, _) -> run) |> Seq.distinct do
    match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
    | Error _ -> ()
    | Ok found ->
        for one in found do
            let story = $"{one.Scenario}/{one.Seed}"
            let pages = Array.ofList one.Pages
            for index in 1 .. pages.Length - 1 do
                if answered.Keys |> Seq.exists (fun (r, s, page, _) -> r = run && s = story && page = pages[index].Number) then
                    let read = one.Pages |> List.truncate (index + 1)
                    let world = Evolve.ofPages read
                    for person in Beside.asked read do
                        let key = run, story, pages[index].Number, person.Name
                        match answered.TryFind key with
                        | None -> notInRun <- notInRun + 1
                        | Some(isWith, heroes) ->
                            asked <- asked.Add key
                            if (world.Party |> List.map (fun id -> world.Characters[id].Name) |> Names.joinAnd) <> heroes then otherHeroes <- otherHeroes + 1
                            if isWith then moves <- (key, person, read, List.skip (index + 1) one.Pages, world) :: moves
printfn $"asked in the run {answered.Count}; by the app {asked.Count}, and {notInRun} more; the heroes' names differ on {otherHeroes}; moves {moves.Length} (in the run {answered.Values |> Seq.filter fst |> Seq.length})"
let changed = ResizeArray()
let mutable freed, freedStories, givers, traders, captors, paid = Set.empty, Set.empty, 0, 0, 0, 0
for (run, story, page, name), person, read, later, world in moves do
    let move = CharacterMoved(person.Id, world.PartyLocation)
    let last = List.last read
    let withMove = List.truncate (read.Length - 1) read @ [ { last with Arced = Some(move :: Option.defaultValue [] last.Arced) } ]
    let after, before = Evolve.ofPages (withMove @ later), Evolve.ofPages (read @ later)
    // All but where the person is.
    let strip (world: World) = { world with Characters = world.Characters.Remove person.Id }
    if strip after <> strip before then changed.Add $"{run} {story} p{page} {name}"
    let gone (world: World) = world.Characters[person.Id] |> fun who -> { who with Location = LocationId "" }
    if gone after <> gone before then changed.Add $"{run} {story} p{page} {name}: the person"
    if JobPayment.after read <> JobPayment.after withMove then paid <- paid + 1
    let here = Evolve.fold world [ move ]
    for beat in StoryArc.atParty world do
        if not (StoryArc.awaited world read beat).IsEmpty && (StoryArc.awaited here read beat).IsEmpty then
            freed <- freed.Add(run, story, beat.Key)
            freedStories <- freedStories.Add(run, story)
    if world.Shops.ContainsKey person.Id then traders <- traders + 1
    if (Road.captors read) <> (Road.captors withMove) then captors <- captors + 1
printfn $"stories whose end differs in anything but the person's place: {changed.Count}; payments after the page that differ {paid}; captors {captors}; shopkeepers moved {traders}; events that wait no more {freed.Count} in {freedStories.Count} stories"
changed |> Seq.truncate 10 |> Seq.iter (printfn "%s")
