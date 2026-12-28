// #383: the pages of the hung dangers with nobody in the log: what in the plan could bring the thing, and why it does not
// come, by code. The event of a thing is one that names it (the thread's words) or needs its cast entry (the thread's name,
// which is my label). No model. Build first.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"
let has (pattern: string) (text: string) = pattern <> "-" && Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

let rows =
    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "threads.tsv")) |> Array.filter _.StartsWith("new") do
          let thread = line.Split '\t'
          let story =
              match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, thread[1])) with
              | Ok found -> found |> List.find (fun story -> story.Scenario = thread[2] && story.Seed = int thread[3])
              | Error error -> failwith $"{error}"
          for turn in Saved.turns (thread[1], story) do
              let number = turn.Page.Number
              let world = turn.After
              if number >= int thread[4] && number <= int thread[5] then
                  match world.Arc with
                  | None -> ()
                  | Some arc ->
                      let isMade =
                          world.Characters.Values |> Seq.exists (fun one -> one.Life = Alive && has thread[7] one.Name)
                      let entries = arc.Cast |> List.filter (fun entry -> has thread[7] entry.Name) |> List.map _.Key
                      let about =
                          arc.Beats
                          |> List.filter (fun beat -> has thread[8] beat.What || beat.Needs |> List.exists (fun key -> List.contains key entries))
                      let act = StoryArc.current arc |> Option.map _.Number |> Option.defaultValue 0
                      let mayCome = StoryArc.atParty world
                      let waiting = about |> List.filter (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone)
                      let why =
                          if isMade then "in the log"
                          elif waiting |> List.exists (fun beat -> mayCome |> List.exists (fun one -> one.Key = beat.Key)) then "A its event may come where the party stands"
                          elif waiting |> List.exists (fun beat -> beat.Act = act && not beat.Turn && (StoryArc.placeOf arc beat).IsSome) then "B its event waits at another place"
                          elif waiting |> List.exists (fun beat -> beat.Act = act && beat.Turn) then "C its event is the turning point, not in reach"
                          elif waiting |> List.exists (fun beat -> beat.Act = act) then "D its event has no place"
                          elif waiting |> List.exists (fun beat -> beat.Act > act) then "E its event is of a later act"
                          elif not waiting.IsEmpty then "F its event is of an ended act"
                          elif about |> List.exists _.Reached.IsSome then "G its event was told, and nobody was made"
                          elif not entries.IsEmpty then "H only a name in the plan, no event"
                          elif world.Notebook.Secrets |> List.exists (fun secret -> has thread[8] secret.Truth || secret.Clues |> List.exists (fun clue -> has thread[8] clue.Text)) then "I only a clue or truth of the notebook"
                          else "J nothing"
                      let hostileHere =
                          world.Characters.Values
                          |> Seq.tryFind (fun one -> one.Life = Alive && has thread[7] one.Name && one.Attitude = Hostile && one.Location = world.PartyLocation)
                      thread[6], number, why, hostileHere |> Option.map (fun foe -> Encounter.xp foe, Dangers.limit world, Dangers.mayThreaten foe, Dangers.isCast world foe.Id, StoryArc.isSafe world) ]

for why, these in rows |> List.groupBy (fun (_, _, why, _) -> why) |> List.sortBy fst do
    let threads = these |> List.countBy (fun (name, _, _, _) -> name) |> List.map (fun (name, count) -> $"{name} {count}") |> String.concat ", "
    printfn "%3d  %s: %s" these.Length why threads

printfn "\nHostile, in the log, at the party's place (xp, limit, may threaten, story's own, safe place)"
for (name, fact), these in rows |> List.choose (fun (name, number, _, fact) -> fact |> Option.map (fun fact -> (name, fact), number)) |> List.groupBy fst do
    let pages = these |> List.map (snd >> string) |> String.concat " "
    printfn "  %s %A: pages %s" name fact pages
