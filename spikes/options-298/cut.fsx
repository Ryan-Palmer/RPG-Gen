// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/options-298/cut.fsx`. No model. Does a blind page hold only what had
// happened by then? Prints ids and counts: each frozen page equals the run's own, none is after the cut, and no name that
// a later page first created is in what the writers read.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let runs = RunsRoot.folder repo
let stories = Store.StoriesRoot(Path.Combine(repo, "evals", "options"))

let sources =
    [ yield Path.Combine(runs, "20261222-101011-249-m-dev-new")
      yield! Directory.GetDirectories(runs, "20261222-*-soak32-*") ]
    |> List.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<Harvest.RunLine> >> Result.toOption))
    |> List.groupBy (fun line -> $"{line.Scenario}-s{line.Seed}")
    |> List.map (fun (story, lines) -> story, lines |> List.map _.Page |> List.sortBy _.Number)
    |> Map.ofList

let names (pages: Page list) =
    let world = Evolve.ofPages pages

    Set.ofList
        [ for character in world.Characters.Values do
              yield character.Name
          for item in world.Items.Values do
              yield item.Name
          for place in world.Locations.Values do
              yield place.Name
          for quest in world.Quests.Values do
              yield quest.Title ]

let items = OptionSet.load (Path.Combine(repo, "evals", "labelled", "options-blind.json"))

let bad =
    items
    |> List.filter (fun item ->
        let story = OptionSet.storyAt stories item |> Result.defaultWith failwith
        let source = sources[item.Story]
        let before, later = source |> List.partition (fun page -> page.Number <= item.Page)
        let same = List.map Json.serialize before = List.map Json.serialize story.Pages
        let inOrder = (story.Pages |> List.map _.Number) = [ 0 .. item.Page ]
        let known = Suggest.known (StoryView.ofStory story)
        let fromLater = names source - names before |> Set.filter known.Contains
        printfn "%s: same as the run %b, pages 0 to %d %b, later pages %d, later names known %d" (OptionSet.id item) same item.Page inOrder later.Length fromLater.Count
        fromLater |> Set.iter (printfn "    %s")
        not same || not inOrder || not fromLater.IsEmpty)

printfn "%d pages, %d bad" items.Length bad.Length
