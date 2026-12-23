// #272 slice 3: does the review's change to the list of jobs on offer touch the 144 saved H4/H5 turns? For each turn: the
// list is the one it was scored with, the job still stands after the page, and a yes makes the same events. It does not
// run the Resolver's drop (ResolveTests does). Offline; needs the runs in the main checkout.
// Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/side-quests-272/same-jobs.fsx
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = "I:/Repos/RPGGen/evals/runs/"
let situations = SideQuestSet.load "evals/side-quests/situations.json"
let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

let turns =
    [ for run, set in [ "20261222-153353-272-agree", "agree"; "20261222-163902-272-agree2", "agree2" ] do
          let lines = JobSets.lines $"evals/side-quests/{set}.json"

          for text in File.ReadLines(root + run + "/pages.jsonl") do
              let saved = JsonDocument.Parse(text).RootElement

              let page =
                  Json.deserialize<Page>(saved.GetProperty("Page").GetRawText())
                  |> Result.defaultWith failwith

              let key = saved.GetProperty("Key").GetString()
              let line = lines |> List.find (fun line -> line.Key = key)
              let situation = situations |> List.find (fun situation -> situation.Key = line.Situation)
              let world = JobSets.world situation
              let hook = SideQuestSet.hook world situation
              let opening = JobSets.openingPage template situation [ HooksSeeded(world.PartyLocation, 0, [ hook ]) ]
              let before = Evolve.ofPages [ opening ]
              let after = Evolve.ofPages [ opening; { page with Arced = None } ]

              let was =
                  page.Arced
                  |> Option.defaultValue []
                  |> List.filter (fun event -> event.IsHookTaken || event.IsQuestStarted)

              let now = if was |> List.exists _.IsHookTaken then SideQuests.take after 1 hook else []
              let same = SideQuests.offered before 1 = [ hook ] && SideQuests.stands after hook && was = now
              key, not was.IsEmpty, same ]

let count test = turns |> List.filter test |> List.length
printfn "%d turns, %d took the job, %d differ" turns.Length (count (fun (_, taken, _) -> taken)) (count (fun (_, _, same) -> not same))
