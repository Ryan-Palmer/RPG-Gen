/// #582: over saved stories, does anything the book shows still hold a stranger's name? And what does the rule cost? No model.
///   dotnet fsi spikes/unnamed-582/leaks.fsx <first run>
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let first = fsi.CommandLineArgs[1]
let ofStory (run: string, story: StoryJudge.Story) =
    [ for turn in Saved.turns (run, story) do
          let pages = turn.Earlier @ [ turn.Page ]
          let strangers = Strangers.ofPages pages
          if not strangers.Called.IsEmpty then
              let header = { LogVersion = 1; Id = "x"; Title = "x"; Seed = 1UL; Created = DateTimeOffset.UnixEpoch; Parent = None; Style = None; Difficulty = None; Follows = None }
              let stored: Store.Story = { Header = header; Pages = pages }
              let view = StoryView.ofStory stored
              // The page's own words and the player's are as they are.
              let bare = { view with Pages = view.Pages |> List.map (fun page -> { page with Narration = ""; Input = "" }); Journal = view.Journal |> List.map (fun entry -> { entry with Input = "" }) }
              let sent = Json.serialize bare + Json.serialize (Commands.completions (Strangers.known pages turn.After))
              // Sentences that name somebody read of before, on pages without them, are as they should be.
              for name in strangers.Names do
                  for found in name.Written.Matches sent do
                      yield $"{run} {story.Scenario}/{story.Seed} p{turn.Page.Number}", name.Told, sent.Substring(max 0 (found.Index - 90), min 200 (sent.Length - max 0 (found.Index - 90))) ]

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.Parallel.collect (fun run ->
        match (try StoryJudge.readStories run with error -> Error error.Message) with
        | Ok found -> found |> List.collect (fun story -> ofStory (Path.GetFileName run, story)) |> List.toArray
        | Error _ -> [||])
let untold = all |> Array.filter (fun (_, isTold, _) -> not isTold)
printfn $"names in what the book shows: {untold.Length} never read; {all.Length - untold.Length} read before"
for where, isTold, words in Array.append (Array.truncate 12 untold) (all |> Array.filter (fun (_, isTold, _) -> isTold) |> Array.distinctBy (fun (where, _, _) -> where) |> Array.truncate 25) do printfn $"{isTold} {where}: {words}"
