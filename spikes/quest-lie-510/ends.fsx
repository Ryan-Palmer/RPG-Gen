/// #510: every ordinary quest that ended well in a saved story, and what the log knew of it then: the things and people that its goal names.
/// No model.   dotnet fsi ends.fsx <report>      the words go to the report only
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Story = { Scenario: string; Seed: int; Page: Page }

let tryRead text : 'a option = try Json.deserialize text |> Result.toOption with _ -> None

let stories =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path && (File.ReadAllText path).Contains "\"QuestEnded\"" then
              let lines = File.ReadLines path |> Seq.filter ((<>) "") |> Seq.choose (fun text -> (tryRead text: Story option)) |> Seq.toList

              for (scenario, seed), story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  $"{Path.GetFileName run} {scenario} s{seed}", story |> List.map _.Page |> List.distinctBy _.Number

      for file in Directory.GetFiles("I:/Repos/RPGGen/stories", "*.jsonl", SearchOption.AllDirectories) do
          let pages = File.ReadLines file |> Seq.filter ((<>) "") |> Seq.choose (fun text -> (tryRead text: Page option)) |> Seq.toList
          if not pages.IsEmpty then "played " + Path.GetFileName(Path.GetDirectoryName file), pages ]

let where (world: World) (item: Item) =
    let tag = if item.Tags.Contains "destroyed" then "destroyed " elif item.Tags.Contains "hidden" then "hidden " else ""

    match Denials.holderOf world Set.empty (Id.item item.Id) with
    | Some who when List.contains who world.Party -> $"{tag}the party ({Id.character who})"
    | Some who -> $"{tag}{Id.character who}"
    | None -> $"{tag}%A{item.Holder}"

let ends =
    [ for name, pages in stories do
          let worlds = pages |> List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty

          for index, page in List.indexed pages do
              for event in page.Events do
                  match event with
                  | QuestEnded(id, Completed outcome) when not (World.isJob worlds[index] id) ->
                      let before, after = worlds[index], worlds[index + 1]

                      match World.tryQuest id before |> Option.orElse (World.tryQuest id after) with
                      | None -> ()
                      | Some quest ->
                          let started = pages |> List.tryFindIndex (fun page -> page.Events |> List.exists (function QuestStarted found -> found.Id = id | _ -> false))
                          name, page, quest, outcome, started, before, after, List.take index pages
                  | _ -> () ]

let distinct = ends |> List.distinctBy (fun (_, page, quest, _, _, _, _, _) -> quest.Goal, page.Input, page.Beat)

let named (world: World) quest =
    world.Characters.Values |> Seq.filter (fun person -> not (List.contains person.Id world.Party) && QuestPaid.names quest person) |> Seq.toList

let isMet (pages: Page list) (world: World) (person: Character) =
    List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty pages @ [ world ]
    |> List.exists (fun world -> World.present world |> List.exists (fun other -> other.Id = person.Id))

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for number, (name, page, quest, outcome, started, before, after, earlier) in List.indexed distinct do
          $"## {number + 1}. {name} p{page.Number} (begun p{started}, {page.Events |> List.filter _.IsQuestEnded |> List.length} ended) at {World.placeName before before.PartyLocation}"
          $"GOAL: {quest.Goal}"
          for note in quest.Notes do $"  note: {note}"
          for item in QuestPaid.named after quest do $"  THING {item.Name}: before {before.Items.TryFind item.Id |> Option.map (where before)}; after {where after item}"
          for person in named after quest do
              $"  PERSON {person.Name}: %A{person.Life}, met {isMet earlier after person}, here {World.present after |> List.exists (fun other -> other.Id = person.Id)}, attitude %A{person.Attitude}"
          for past in earlier |> List.skip (max 0 (earlier.Length - 6)) do $"  p{past.Number}: {past.Summary}"
          $"IN: {page.Input}"
          $"BEAT: {page.Beat}"
          $"OUTCOME: {outcome}"
          "" ]
)

printfn "stories with an end or played: %d; ends %d, different %d; goal names a thing %d, a person %d, neither %d"
    stories.Length ends.Length distinct.Length
    (distinct |> List.filter (fun (_, _, quest, _, _, _, after, _) -> not (QuestPaid.named after quest).IsEmpty) |> List.length)
    (distinct |> List.filter (fun (_, _, quest, _, _, _, after, _) -> not (named after quest).IsEmpty) |> List.length)
    (distinct |> List.filter (fun (_, _, quest, _, _, _, after, _) -> (QuestPaid.named after quest).IsEmpty && (named after quest).IsEmpty) |> List.length)
