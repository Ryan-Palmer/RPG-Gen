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
              // A JSON key is no name ("Actor", of the Frantic Actor).
              let sent = Json.serialize bare + Json.serialize (Commands.completions (Strangers.known pages turn.After)) |> _.Replace("\"Actor\":", "")
              // Sentences that name somebody read of before, on pages without them, are as they should be.
              let shown = Strangers.known pages turn.After
              for name in strangers.Names do
                  // Somebody else whom the player knows by that very name.
                  let isShared = shown.Characters.Values |> Seq.exists (fun person -> name.Written.IsMatch person.Name)
                  for found in name.Written.Matches sent do
                      yield $"{run} {story.Scenario}/{story.Seed} p{turn.Page.Number}", name.Told, isShared, sent.Substring(max 0 (found.Index - 90), min 200 (sent.Length - max 0 (found.Index - 90))) ]

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.Parallel.collect (fun run ->
        match (try StoryJudge.readStories run with error -> Error error.Message) with
        | Ok found -> found |> List.collect (fun story -> ofStory (Path.GetFileName run, story)) |> List.toArray
        | Error _ -> [||])
for isTold, label in [ false, "never read"; true, "read before" ] do
    let hits = all |> Array.filter (fun (_, told, _, _) -> told = isTold)
    let own = hits |> Array.filter (fun (_, _, isShared, _) -> not isShared)
    printfn $"{label}: {hits.Length}, of them {hits.Length - own.Length} the name of somebody else whom the player knows"
    for where, _, _, words in own |> Array.distinctBy (fun (where, _, _, words) -> where.Split(" p")[0], words.Substring(0, min 60 words.Length)) |> Array.truncate 40 do printfn $"  {where}: {words}"
