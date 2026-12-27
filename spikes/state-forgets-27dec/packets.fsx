// #527: whole saved stories for blind readers (who leaves on which page) and, apart, what the log did. No model.
//   dotnet fsi spikes/state-forgets-27dec/packets.fsx <out folder>
// Page text goes to the out folder only, never into the repository.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName

/// The count once more: whole stories of the builds of 27 December, 16 pages or more, with somebody beside the party on at least 10 pages.
let runs =
    [ "20261227-161437-hunt-bot"
      "20261227-202640-campaign-made-1"
      "20261227-203523-campaign-made-2"
      "20261227-204347-campaign-made-3"
      "20261227-210118-again-new-bell-1"
      "20261227-211035-again-new-compass-1"
      "20261227-212215-again-new-bell-2"
      "20261227-213152-again-new-compass-2"
      "20261227-214833-again-new-bell-3" ]

let storyKey (root: JsonElement) =
    match root.TryGetProperty "Scenario" with
    | true, scenario -> $"""{scenario}/{root.GetProperty "Seed"}"""
    | _ -> string (root.GetProperty "Key")

let read run =
    File.ReadAllLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Array.toList
    |> List.filter (fun line -> line.Contains "\"Page\":{")
    |> List.choose (fun line ->
        let root = (JsonDocument.Parse line).RootElement

        try
            Some(storyKey root, Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.defaultWith failwith)
        with _ ->
            None)
    |> List.groupBy fst
    |> List.map (fun (story, rows) -> $"{run}:{story}", rows |> List.map snd |> List.sortBy _.Number)

let peopleAt (world: World) =
    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Kind = NonPlayer && person.Joined.IsNone && person.Life = Alive && person.Location = world.PartyLocation)
    |> Seq.toList

let names people = people |> List.map (fun (person: Character) -> person.Name) |> String.concat ", "

let stories =
    [ for story, pages in runs |> List.collect read do
          // A page that this build cannot read would leave a hole: the story ends before it.
          let pages = pages |> List.indexed |> List.takeWhile (fun (index, page) -> page.Number = index) |> List.map snd
          let states = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty |> List.tail
          let withPeople = states |> List.filter (peopleAt >> List.isEmpty >> not) |> List.length
          if withPeople >= 10 && pages.Length >= 16 then story, List.zip pages states ]
    |> List.toArray

Random(527).Shuffle stories

let packet index (_, rows: (Page * World) list) =
    let begun = snd rows.Head
    let heroes = begun.Party |> List.map (fun who -> begun.Characters[who].Name) |> String.concat ", "

    let page ((page: Page), world) =
        let listed = names (peopleAt world)
        $"\n## Page {page.Number}\nPLAYER: {page.Input.Trim()}\nPAGE: {page.Narration.Trim()}\nBESIDE THE HEROES, BY THE BOOK'S LIST: {listed}\n"

    $"\n# STORY S{index + 1:D2} (heroes: {heroes})\n" + (rows |> List.map page |> String.concat "")

let did index (story, rows: (Page * World) list) =
    [ for (_, before), (page, after) in List.pairwise rows do
          let moves =
              page.Requested
              |> List.filter _.IsMoveCharacter
              |> List.map (sprintf "%A")
              |> String.concat " ; "

          let moved = page.Events |> List.filter _.IsCharacterMoved |> List.map (sprintf "%A") |> String.concat " ; "

          $"S{index + 1:D2}\t{page.Number}\t{story}\tround={page.Round}\tbefore={names (peopleAt before)}\tafter={names (peopleAt after)}\tparty {before.PartyLocation}->{after.PartyLocation}\tasked={moves}\tmoved={moved}\tBEAT={page.Beat}"
              .ReplaceLineEndings " " ]

let packets = stories |> Array.toList |> List.mapi packet

for part, texts in packets |> List.splitInto 2 |> List.indexed do
    File.WriteAllText($"{out}/packet-{part + 1}.md", String.concat "\n" texts)

File.WriteAllLines($"{out}/did.tsv", stories |> Array.toList |> List.mapi did |> List.concat)
printfn "%d stories, %d pages, %d with people" stories.Length (stories |> Array.sumBy (fun (_, rows) -> rows.Length)) (stories |> Array.sumBy (fun (_, rows) -> rows |> List.filter (snd >> peopleAt >> List.isEmpty >> not) |> List.length))
