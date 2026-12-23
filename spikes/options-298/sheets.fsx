// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/options-298/sheets.fsx <run folder>[,<run folder>] <sheets folder> <key folder>`.
// No model. The blind readers' sheets of a run with the controls mixed in (docs/design/options-panel.md section 7), and,
// in another folder, the key. Prints counts only.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let run, sheets, keys = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
[ sheets; keys ] |> List.iter (Directory.CreateDirectory >> ignore)

let outcomes =
    run.Split ','
    |> Array.toList
    |> List.collect (fun folder ->
        Jsonl.read<OptionSet.Outcome>(Path.Combine(folder, "outcomes.jsonl")) |> Result.defaultWith failwith)

/// The items in an order no reader can guess: by the hash of a name with the run's.
let shuffled (name: 'item -> string) (items: 'item list) =
    items |> List.sortBy (fun item -> Rng.hashText $"298 {Path.GetFileName run} {name item}")

let story (item: OptionSet.Item) =
    [ "options"; "ask" ]
    |> List.tryPick (fun folder ->
        OptionSet.storyAt (Store.StoriesRoot(Path.Combine(repo, "evals", folder))) item |> Result.toOption)
    |> Option.defaultWith (fun () -> failwith (OptionSet.id item))

/// A set of options shown together, and where they came from.
type Panel = { Source: string; Options: string list }

let controls = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "evals", "options", "controls.json"))).RootElement
let words (node: JsonElement) = [ for entry in node.EnumerateArray() -> string (entry.GetString()) ]
let text (node: JsonElement) (name: string) = string (node.GetProperty(name).GetString())

let itemOf (node: JsonElement) : OptionSet.Item =
    { Story = text node "story"
      Page = node.GetProperty("page").GetInt32() }

let judged =
    outcomes
    |> List.groupBy _.Item
    |> List.map (fun (item, arms) ->
        item, arms |> List.map (fun arm -> { Source = string arm.Arm; Options = arm.Options |> List.map _.Words }))

let playerControls =
    [ for page in controls.GetProperty("players").EnumerateArray() ->
          itemOf page,
          [ for panel in page.GetProperty("panels").EnumerateArray() ->
                { Source = text panel "kind"; Options = words (panel.GetProperty "options") } ] ]

// The players' sheet: what the players know, then each page's two panels in a random order.
let playerPages = judged @ playerControls |> shuffled (fst >> OptionSet.id) |> List.indexed

let playerSheet, playerKey =
    playerPages
    |> List.map (fun (index, (item, panels)) ->
        let page = $"P{index + 1:D2}"
        let panels = panels |> shuffled (fun panel -> $"{OptionSet.id item} {panel.Source}") |> List.indexed

        [ $"# {page}"
          ""
          Suggest.known (StoryView.ofStory (story item))
          for number, panel in panels do
              ""
              $"Panel {page}.{number + 1}"
              yield! panel.Options |> List.mapi (fun option words -> $"- {page}.{number + 1}.{option + 1} {words}")
          "" ],
        [ for number, panel in panels -> $"{page}.{number + 1}\t{OptionSet.id item}\t{panel.Source}\t{panel.Options.Length}" ])
    |> List.unzip

File.WriteAllLines(Path.Combine(sheets, "players.md"), List.concat playerSheet)
File.WriteAllLines(Path.Combine(keys, "players.tsv"), List.concat playerKey)

// The DM's sheet: what the pages have shown, the DM's notes, then every option of the page in a random order.
let notes (story: Store.Story) =
    let world = story.World
    let hidden = PlayersView.unrevealed story.Pages "" world

    [ for secret in world.Notebook.Secrets do
          if secret.EarnedOn.IsNone then
              yield $"- Secret: {secret.Truth}"
      for KeyValue(who, wants) in world.Notebook.Agendas -> $"- {world.Characters[who].Name} wants: {wants}"
      for KeyValue(key, value) in world.Facts -> $"- Fact: {key} = {value}"
      for lore in world.Lore -> $"- Lore: {lore}"
      match world.Arc with
      | Some arc ->
          yield $"- The whole story: {arc.Throughline}"

          for entry in arc.Cast do
              let known = StoryArc.entityOf entry |> Option.exists (hidden.Contains >> not)
              let role = if known then "in the story now" else "the players have not met or heard of it"
              yield $"- {entry.Name} ({role}): {entry.Role}"
      | None -> () ]

let dmPages =
    [ for item, panels in judged ->
          item, [ for panel in panels do for index, words in List.indexed panel.Options -> $"{panel.Source} {index + 1}", words ]
      for page in controls.GetProperty("leaks").EnumerateArray() ->
          itemOf page, ("leak", text page "leak") :: (words (page.GetProperty "clean") |> List.map (fun words -> "clean", words)) ]
    |> shuffled (fst >> OptionSet.id)
    |> List.indexed

let dmSheet, dmKey =
    dmPages
    |> List.map (fun (index, (item, options)) ->
        let page = $"D{index + 1:D2}"
        let story = story item
        let options = options |> shuffled (fun (source, words) -> $"{OptionSet.id item} {source} {words}") |> List.indexed

        [ $"# {page}"
          ""
          "WHAT THE PLAYERS HAVE READ (one line a page, then the newest pages in full):"
          yield! story.Pages |> List.map (fun page -> $"- {page.Summary}")
          yield! story.Pages |> List.skip (max 0 (story.Pages.Length - 4)) |> List.collect (fun page -> [ ""; page.Narration ])
          ""
          "THE DM'S NOTES (the players have not seen them; some of it may be on the pages already):"
          yield! notes story
          ""
          "OPTIONS:"
          yield! options |> List.map (fun (number, (_, words)) -> $"- {page}.{number + 1} {words}")
          "" ],
        [ for number, (source, _) in options -> $"{page}.{number + 1}\t{OptionSet.id item}\t{source}" ])
    |> List.unzip

File.WriteAllLines(Path.Combine(sheets, "dm.md"), List.concat dmSheet)
File.WriteAllLines(Path.Combine(keys, "dm.tsv"), List.concat dmKey)

// The played sheet: each option and the page it made.
let played =
    [ for outcome in outcomes do
          for option in outcome.Options do
              match option.Played with
              | Some page -> $"{OptionSet.id outcome.Item}\t{outcome.Arm}\t{option.Kind}\t{page.Refused.IsSome}", option.Words, page.Narration
              | None -> () ]
    |> shuffled (fun (source, words, _) -> source + words)
    |> List.indexed

File.WriteAllLines(
    Path.Combine(sheets, "played.md"),
    played |> List.collect (fun (index, (_, words, narration)) -> [ $"# T{index + 1:D3}"; ""; $"THE PLAYER CHOSE: {words}"; ""; narration; "" ])
)

File.WriteAllLines(Path.Combine(keys, "played.tsv"), played |> List.map (fun (index, (source, _, _)) -> $"T{index + 1:D3}\t{source}"))
printfn "players %d pages, dm %d pages, played %d turns" playerPages.Length dmPages.Length played.Length
