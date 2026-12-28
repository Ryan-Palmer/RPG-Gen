// #568: the paper fit. For each page of a set: the page before, the player's line, and the line that code hands over for
// each lost look. No model.   dotnet fsi spikes/lost-look-568/fit.fsx <runs folder> <set> > .run/lost568/fit-<set>.md
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, set' = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows =
    File.ReadAllLines "spikes/lost-look-568/sets.tsv"
    |> Array.choose (fun line -> match line.Split '\t' with [| set; "lost"; run; story; number |] when set = set' -> Some(run, story, int number) | _ -> None)

for index, (run, name, number) in Array.indexed rows do
    let story =
        StoryJudge.readStories (Path.Combine(runs, run))
        |> Result.defaultWith failwith
        |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = name)
    let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = number)
    let place = turn.Before.Locations[turn.Before.PartyLocation]
    printfn $"## F{index + 1:D2}\n\nTHE PLACE: {place.Name}: {place.Description}\n\nTHE PAGE BEFORE:\n{(List.last turn.Earlier).Narration}\n\nTHE PLAYER WROTE:\n{turn.Page.Input}\n"
    turn.Page.Actions
    |> List.choose (fun action ->
        LostLook.lackOf turn.Before action
        |> Option.filter (fun _ -> Denials.failedLook turn.Before.Party action.Actor turn.Page.Rolls)
        |> Option.map (fun lack -> action, lack))
    |> List.iteri (fun place (action, lack) ->
        let letter = "abcdef"[place]
        printfn $"LOOK {letter}: {action.Intent}\nTHE LINE: {LostLook.words turn.Earlier.Length place lack}\n")
