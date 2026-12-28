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
              (text "Run", text "Story", item.GetProperty("Page").GetInt32(), text "Who"), (Beside.isWith answers, text "Heroes", $"{set}/" + text "Id") ]
    |> Map.ofList
type Found = { Key: string * string * int * string; IsWith: bool; SameHeroes: bool; Item: string; Person: Character; Read: Page list; Later: Page list; World: World }
let asked =
    [ for run in answered.Keys |> Seq.map (fun (run, _, _, _) -> run) |> Seq.distinct do
          match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
          | Error _ -> ()
          | Ok found ->
              for one in found do
                  let story = $"{one.Scenario}/{one.Seed}"
                  let numbers = answered.Keys |> Seq.choose (fun (other, name, page, _) -> if other = run && name = story then Some page else None) |> Set.ofSeq
                  for number in numbers do
                      let read = List.truncate (number + 1) one.Pages
                      let world = Evolve.ofPages read
                      for person in Beside.asked read do
                          match answered.TryFind(run, story, number, person.Name) with
                          | None -> printfn $"not in the run: {run} {story} p{number} {person.Name}"
                          | Some(isWith, heroes, item) ->
                              { Key = (run, story, number, person.Name); IsWith = isWith; Item = item; Person = person; Read = read; Later = List.skip (number + 1) one.Pages; World = world
                                SameHeroes = (world.Party |> List.map (fun id -> world.Characters[id].Name) |> Names.joinAnd) = heroes } ]
let moves = asked |> List.filter _.IsWith
printfn $"asked in the run {answered.Count}; by the app {asked.Length}; other heroes {asked |> List.filter (_.SameHeroes >> not) |> List.length}; moves {moves.Length} (in the run {answered.Values |> Seq.filter (fun (isWith, _, _) -> isWith) |> Seq.length})"
// Marks 1 and 2 again, for what the app asks.
let labels file = File.ReadAllLines $"spikes/log-behind/{file}.tsv" |> Array.map (fun line -> let parts = line.Split '\t' in parts[0], parts[1] = "WITH") |> Map.ofArray
let first, second = labels "unread-a", labels "unread-b"
let movedItems, askedItems = moves |> List.map _.Item |> Set.ofList, asked |> List.map _.Item |> Set.ofList
for name, wanted in [ "with the heroes", true; "not with them", false ] do
    let items = first |> Map.toList |> List.map fst |> List.filter (fun id -> first[id] = wanted && second[id] = wanted) |> List.map (fun id -> $"unread/{id}")
    let count (set: Set<string>) = items |> List.filter set.Contains |> List.length
    printfn $"unread, {name}: {items.Length}; asked {count askedItems}; moved {count movedItems}"
let effects =
    [ for found in moves do
          let move = CharacterMoved(found.Person.Id, found.World.PartyLocation)
          let last = List.last found.Read
          let withMove = List.truncate (found.Read.Length - 1) found.Read @ [ { last with Arced = Some(move :: Option.defaultValue [] last.Arced) } ]
          let after, before = Evolve.ofPages (withMove @ found.Later), Evolve.ofPages (found.Read @ found.Later)
          // All but where the person is.
          let bare (world: World) = { world with Characters = world.Characters |> Map.change found.Person.Id (Option.map (fun who -> { who with Location = LocationId "" })) }
          let here = Evolve.fold found.World [ move ]
          let run, story, _, _ = found.Key
          {| Differs = bare after <> bare before
             Pays = JobPayment.after found.Read <> JobPayment.after withMove
             Captors = Road.captors found.Read <> Road.captors withMove
             Keeper = found.World.Shops.ContainsKey found.Person.Id
             Namesake = found.World.Characters.Values |> Seq.exists (fun other -> other.Id <> found.Person.Id && other.Life <> Dead && Names.nameKey other.Name = Names.nameKey found.Person.Name)
             Danger = found.World.Notebook.Danger |> Option.exists (fun danger -> danger.Foe = found.Person.Id)
             Freed = [ for beat in StoryArc.atParty found.World do if not (StoryArc.awaited found.World found.Read beat).IsEmpty && (StoryArc.awaited here found.Read beat).IsEmpty then run, story, beat.Key ] |} ]
let count test = effects |> List.filter test |> List.length
let freed = effects |> List.collect _.Freed |> List.distinct
printfn $"anything but the person's place differs {count _.Differs}; payments {count _.Pays}; captors {count _.Captors}; a namesake lives {count _.Namesake}; the danger's foe {count _.Danger}; shopkeepers {count _.Keeper}; events that wait no more {freed.Length} in {freed |> List.distinctBy (fun (run, story, _) -> run, story) |> List.length} stories"
let pagesOf (some: Found list) = some |> List.map (fun found -> let run, story, page, _ = found.Key in run, story, page) |> List.distinct |> List.length
printfn $"pages asked {pagesOf asked}, pages that move somebody {pagesOf moves}"
