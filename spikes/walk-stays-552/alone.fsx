// The items of a set on which some living hero has no act of their own, so code does not ask: evals/arrivals/<set>-alone.txt. Prints the count only. No model.
//   dotnet fsi spikes/walk-stays-552/alone.fsx <tune or gate>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
let argument index otherwise = fsi.CommandLineArgs |> Array.tryItem index |> Option.defaultValue otherwise
let isTune = argument 1 "tune" = "tune"
/// The whole name in any case, or one of its naming words as the name writes it.
let names (name: string) (line: string) =
    let bare = System.Text.RegularExpressions.Regex.Replace(name, @"^(the|an?)\s+", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
    Cues.hasWord (bare.ToLowerInvariant()) (line.ToLowerInvariant()) || PlayersView.named name line
let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> (Path.GetFileName folder >= "20261220") = isTune && Path.GetFileName folder < "20261227-1950")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect (fun story -> let turns = Saved.turns story |> List.ofSeq in turns |> List.map (fun turn -> turn, turns |> List.map _.Page |> List.filter (fun page -> page.Number < turn.Page.Number)))
    |> Seq.distinctBy (fun (turn, _) -> turn.Page.Input, turn.Page.Narration)
    |> Seq.filter (fun (turn, _) -> turn.Page.Number > 0 && turn.Page.Round.IsNone && turn.Before.Combat.IsNone && not (System.String.IsNullOrWhiteSpace turn.Page.Input))
    |> List.ofSeq
type Item = { Id: string; Page: string; Place: string; Who: string }
let set = if isTune then "tune" else "gate"
let items = System.Text.Json.JsonSerializer.Deserialize<Item list>(File.ReadAllText $"evals/arrivals/{set}.json", RPGGen.Engine.Json.options)
let byPage = turns |> List.map (fun (turn, _) -> $"{turn.Run} {turn.Story} {turn.Page.Number}", turn) |> Map.ofList
let alone =
    items
    |> List.filter (fun item ->
        let turn = byPage[item.Page]
        World.heroes turn.Before
        |> List.exists (fun hero -> hero.Life <> Dead && not (turn.Page.Actions |> List.exists (fun action -> action.Actor = hero.Id))))
    |> List.map _.Id
File.WriteAllText($"evals/arrivals/{set}-alone.txt", String.concat "\n" alone + "\n")
printfn "%s: %d of %d" set alone.Length items.Length
