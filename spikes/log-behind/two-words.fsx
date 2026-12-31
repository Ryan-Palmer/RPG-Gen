/// The two words of docs/design/log-behind-2.md section 5 on saved pages: every line with "wait" or "gate" in it that code walks. No model.
///   dotnet fsi spikes/log-behind/two-words.fsx <runs> <first stamp>      its output is story text: keep it in .run
#load "../story-bugs/saved.fsx"

open System
open System.Text.RegularExpressions
open RPGGen.Core

let runs, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, first) >= 0 && Char.IsDigit run[0])
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Before.Combat.IsNone && Regex.IsMatch(turn.Page.Input, @"\b(waits?|gates?|gateway)\b", RegexOptions.IgnoreCase))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Before.PartyLocation)
    |> List.ofSeq

printfn $"{turns.Length} lines"

for turn in turns do
    let walk = PartyMove.walkFor turn.Earlier turn.Before turn.Page.Input
    let ends = PartyMove.endsAt turn.Earlier turn.Before turn.Page.Input

    if walk.IsSome || ends.IsSome then
        let name = Option.map (World.placeName turn.Before) >> Option.defaultValue "-"
        let went = turn.Page.Events |> List.choose (function PartyMoved(toward, _) -> Some toward | _ -> None) |> List.tryLast
        printfn $"walk {name walk} | ends {name ends} | the log then {name (went |> Option.filter turn.Before.Locations.ContainsKey)} | {turn.Page.Input}"
