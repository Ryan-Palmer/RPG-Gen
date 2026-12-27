// After a night event the clock stands in the night (#338). How often the player's next line or the page says it is morning, and whether the day limit (#444) then still closes. No model.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261222"

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= from)
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let morning (text: string) = Regex.IsMatch(text, @"\b(morning|dawn|daybreak|sunrise)\b", RegexOptions.IgnoreCase)

let inNight =
    turns
    |> List.filter (fun turn ->
        World.nightLeft turn.Before > 0
        && turn.Earlier |> List.tryLast |> Option.exists (fun page -> page.Events |> List.exists _.IsNightTold))

let slept = turns |> List.filter (fun turn -> turn.Page.Events |> List.exists _.IsLongRestEnded)
printfn $"{turns.Length} turn pages, {slept.Length} long rests; first pages after a night event: {inNight.Length}"
let said = inNight |> List.filter (fun turn -> morning turn.Page.Input || morning turn.Page.Narration)
printfn $"  the line or the page says morning while the clock is in the night: {said.Length}"
for turn in said do
    let closed = turn.Page.Actions |> List.exists (fun action -> action.Kind = NoRoll "they would not tell it today")
    printfn $"  {turn.Run} {turn.Story} p{turn.Page.Number} clock {World.minutes turn.Before.Clock % 1440 / 60}h left {World.nightLeft turn.Before} closed {closed} | {turn.Page.Input}"

