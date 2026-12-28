// The 13 hung threads of reading 4, page by page, for a reader who says where the players follow the sign (#383). No model.
//   dotnet fsi spikes/signs-383/follow.fsx <runs folder> <threads.tsv> <out folder>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs

let dice (world: World) (page: Page) =
    page.Rolls
    |> List.choose (function
        | Checked(who, what, _, _, won) when List.contains who world.Party ->
            let result = if won then "won" else "lost"
            Some $"{world.Characters[who].Name} {what} {result}"
        | _ -> None)
    |> String.concat "; "

let blocks =
    [ for index, line in File.ReadAllLines args[2] |> Array.filter (fun line -> line.StartsWith "new") |> Array.indexed do
          let row = line.Split '\t'
          let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[1], row[1])) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = row[2] && story.Seed = int row[3])
          let turns = Saved.turns (row[1], story) |> List.filter (fun turn -> turn.Page.Number >= int row[4] - 1 && turn.Page.Number <= int row[5])
          [ $"## T{index + 1:D2}: {row[6]}"
            for turn in turns do
                let isFight = turn.Before.Combat.IsSome || turn.After.Combat.IsSome
                let fight = if isFight then ", IN A FIGHT" else ""
                $"[T{index + 1:D2}-p{turn.Page.Number}] at {World.placeName turn.After turn.After.PartyLocation}{fight}"
                $"  THE PLAYER: {turn.Page.Input}"
                $"  DICE: {dice turn.Before turn.Page}"
                $"  CAME OF IT: {turn.Page.Beat}"
            "" ] ]

for index, part in blocks |> List.splitInto 2 |> List.indexed do
    File.WriteAllLines(Path.Combine(args[3], $"follow-{index + 1}.md"), List.concat part)
printfn $"{blocks.Length}"
