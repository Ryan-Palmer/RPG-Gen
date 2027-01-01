/// Each page of a run of lead.fsx: what its dice say about whoever stands there, and whether the job's goal was met (docs/design/won-told-lost.md).
/// It prints words of the stories: send its output to .run/. No model.
/// dotnet fsi spikes/won-told-lost/replay.fsx <stories folder> <out of lead.fsx forks>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1
let root = Store.StoriesRoot(Path.GetFullPath args[0])

for line in File.ReadAllLines args[1] do
    let found = Regex.Match(line, @"^== (.+) \((\S+)\)")

    if found.Success then
        match Store.load root found.Groups[2].Value with
        | Error error -> printfn "== %s: %A" found.Groups[1].Value error
        | Ok story ->
            let page = List.last story.Pages
            let past = story.Pages |> List.truncate (story.Pages.Length - 1)
            let world = Evolve.ofPages past
            let speaker = JobVisit.speaker world past page.Rolls
            let events = Evolve.pageEvents page

            let stands =
                match speaker with
                | Some speaker when speaker.GivesWay -> "GIVESWAY"
                | Some speaker when speaker.IsLast -> "STOPS"
                | Some _ -> "FIRST"
                | None -> "nobody"

            let dice =
                page.Rolls
                |> List.choose (function
                    | Checked(who, check, dc, dice, won) -> Some $"{Id.character who} %A{check} {dice.Total} against {dc}: {won}"
                    | _ -> None)
                |> String.concat "; "

            let acts = page.Actions |> List.map (fun act -> $"{Id.character act.Actor}: {act.Intent}") |> String.concat "; "
            let met = events |> List.exists (fun event -> event.IsQuestEnded || event.IsItemTransferred)
            let refused = page.Rejected @ defaultArg page.FirstRejected [] |> List.exists (_.Errors >> List.exists (fun error -> error.Contains "stands in the way: the goal"))

            printfn "== %s | %s | goal or thing moved %b | refused %b | repaired %b\nTYPED %s\nTRIED %s\nDICE %s\nPAGE %s\n"
                found.Groups[1].Value stands met refused page.Repaired page.Input acts dice page.Narration
