// #574: the pages whose line sends the whole party away and whose log has nobody move (both readers), for two more blind readers, and what stood in
// the way by the log. No model.
//   dotnet fsi spikes/swallowed-walk-574/silent.fsx <runs folder> <folder of draw.fsx> <file of ids>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let wanted = File.ReadAllLines fsi.CommandLineArgs[3] |> Set.ofArray
let rows = File.ReadAllLines(Path.Combine(folder, "ids.tsv")) |> Array.map (_.Split('\t')) |> List.ofArray |> List.filter (fun row -> wanted.Contains row[0])

let found =
    [ for (run, name), rows in rows |> List.groupBy (fun row -> row[1], row[2]) do
          let story = StoryJudge.readStories (Path.Combine(runs, run)) |> Result.defaultWith failwith |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)
          let turns = Saved.turns (run, story)
          for row in rows do row[0], turns |> List.find (fun turn -> turn.Page.Number = int row[3]) ]
    |> List.sortBy fst

let block (id, turn: Saved.Turn) =
    let last = (List.last turn.Earlier).Narration.Trim()
    let place = turn.Before.Locations[turn.Before.PartyLocation]
    $"## {id}\nThey are at: {place.Name} ({place.Description})\nThe page before ends: …{last.Substring(max 0 (last.Length - 400))}\nTHE PLAYER WRITES: {turn.Page.Input}\nTHE PAGE THAT ANSWERS:\n{turn.Page.Narration}\n"
File.WriteAllText(Path.Combine(folder, "silent.md"), found |> List.map block |> String.concat "\n")

let held (id, turn: Saved.Turn) =
    let world, pages, page = turn.Before, turn.Earlier, turn.Page
    let isBody =
        function
        | Checked(who, (SkillCheck(Athletics | Acrobatics | Survival) | AbilityCheck(Strength | Dexterity | Constitution) | SavingThrow(Strength | Dexterity | Constitution)), _, _, false) -> List.contains who world.Party
        | Contested(who, _, _, _, false) -> List.contains who world.Party
        | _ -> false
    let rolls = page.Rolls |> List.choose (function Checked(who, check, _, _, isWon) when List.contains who world.Party -> Some(sprintf "%A%s" check (if isWon then "+" else "-")) | _ -> None) |> String.concat ","
    let flag name isSo = if isSo then name else "-"
    [ id; flag "foe" (not (Road.enemiesAt world world.PartyLocation).IsEmpty); flag "danger" (Dangers.live pages world).IsSome; flag "captors" (not (Road.captors pages).IsEmpty); flag "body" (page.Rolls |> List.exists isBody); flag "stopped" (page.Events |> List.exists _.IsGoalRefused); rolls ]
    |> String.concat "\t"
File.WriteAllLines(Path.Combine(folder, "held.tsv"), found |> List.map held)
printfn $"{found.Length} pages"
