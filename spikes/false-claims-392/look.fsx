/// #392: a few pages whole, with the sheets, dice and ops, and what earlier pages said of the thing. No model.
/// dotnet fsi spikes/false-claims-392/look.fsx <run> <scenario/seed> <page> <pattern> ...
#load "../story-bugs/saved.fsx"

open System.Text.RegularExpressions
open RPGGen.Core

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()
let stories = Saved.stories "I:/Repos/RPGGen/evals/runs" |> List.ofSeq

for ask in fsi.CommandLineArgs |> Array.skip 1 |> Array.chunkBySize 4 do
    match ask with
    | [| run; story; number; pattern |] ->
        let turns = stories |> List.filter (fun (name, found) -> name = run && $"{found.Scenario}/{found.Seed}" = story) |> List.collect Saved.turns
        match turns |> List.tryFind (fun turn -> turn.Page.Number = int number) with
        | None -> printfn "=== %s %s p%s: not found" run story number
        | Some turn ->
            printfn "=== %s %s p%s\nIN %s" run story number (clean turn.Page.Input)
            for action in turn.Page.Actions do printfn "ACT %s | %s | %s" (string action.Actor) (clean action.Intent) (clean (string action.Kind))
            for roll in turn.Page.Rolls do printfn "ROLL %s" (clean (string roll))
            printfn "EVENTS %s\nBEAT %s\nPAGE %s" (clean (string (Evolve.pageEvents turn.Page |> List.map string)) |> fun text -> text.Substring(0, min 900 text.Length)) (clean turn.Page.Beat) (clean turn.Page.Narration)
            for page in turn.Earlier do
                for sentence in Regex.Split(clean page.Narration, @"(?<=[.!?])\s+") do
                    if Regex.IsMatch(sentence, pattern, RegexOptions.IgnoreCase) then printfn "  p%d: %s" page.Number sentence
    | _ -> ()
