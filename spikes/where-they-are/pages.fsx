// #435, #384, #410, #391, #502: whole saved stories, page by page, for blind readers, and what the state said beside them.
//   dotnet fsi spikes/where-they-are/pages.fsx <out folder> <run>...      no model; build RPGGen.slnx first
// packet-<n>.md never says where the state has the party; state.json does, and is for score.cjs alone.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let out = Directory.CreateDirectory(fsi.CommandLineArgs[1]).FullName
let runs = fsi.CommandLineArgs |> Array.skip 2 |> Array.toList
let folder = "I:/Repos/RPGGen/evals/runs"

type State =
    { Story: string
      Page: int
      At: string
      Heroes: Map<string, string>
      Places: string list
      Moved: bool
      Fight: bool
      Refused: string list }

let saved (line: string) =
    let root = (JsonDocument.Parse line).RootElement
    let page = Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.defaultWith failwith
    $"""{root.GetProperty "Scenario"}/{root.GetProperty "Seed"}""", page

let stories =
    [ for run in runs do
          yield!
              File.ReadAllLines $"{folder}/{run}/pages.jsonl"
              |> Array.toList
              |> List.filter (String.IsNullOrWhiteSpace >> not)
              |> List.map saved
              |> List.groupBy fst
              |> List.map (fun (story, pages) -> run, story, pages |> List.map snd |> List.sortBy _.Number) ]

let states =
    stories
    |> List.mapi (fun index (run, story, pages) ->
        let key = $"S{index + 1:D2}"

        let steps =
            pages
            |> List.mapFold
                (fun (world: World) page ->
                    let after = Evolve.fold world page.Events
                    let settled = Evolve.fold after (page.Arced |> Option.defaultValue [])
                    (page, world, after, settled), settled)
                Evolve.empty
            |> fst

        let name (world: World) id = world.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)

        let text =
            [ yield $"# {key}"
              for index, (page, _, after, _) in List.indexed steps do
                  // Since the last page's text, so a place that the arc made between pages is on the list too.
                  let known =
                      if index = 0 then
                          Map.empty
                      else
                          let _, _, earlier, _ = steps[index - 1]
                          earlier.Locations

                  let fresh =
                      after.Locations.Values
                      |> Seq.filter (fun place -> not (known.ContainsKey place.Id))
                      |> Seq.sortBy _.Name
                      |> Seq.map (fun place -> $"{place.Name} ({place.Description})")
                      |> Seq.toList

                  yield $"\n## {key} page {page.Number}"

                  if not fresh.IsEmpty then
                      yield "New on the list of places: " + String.concat "; " fresh

                  if page.Number > 0 then
                      yield $"PLAYER: {page.Input}"

                  yield page.Narration ]

        File.WriteAllText($"{out}/packet-{key}.md", String.concat "\n" text)
        printfn "%s %s %s: %d pages, heroes %s" key run story pages.Length (steps |> List.last |> fun (_, _, after, _) -> after.Party |> List.map (fun id -> after.Characters[id].Name) |> String.concat ", ")

        [ for page, before, after, _ in steps ->
              { Story = key
                Page = page.Number
                At = name after after.PartyLocation
                Heroes = Map [ for id in after.Party -> after.Characters[id].Name, name after after.Characters[id].Location ]
                Places = [ for place in after.Locations.Values -> place.Name ]
                Moved = page.Events |> List.exists _.IsPartyMoved
                Fight = before.Combat.IsSome || after.Combat.IsSome
                Refused = page.Rejected |> List.map (sprintf "%A") } ])
    |> List.concat

File.WriteAllText($"{out}/state.json", Json.serialize states)
