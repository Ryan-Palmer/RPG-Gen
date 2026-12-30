// #585, no model: the saved pages, off a fight, on which the answer heals a hero with a potion of the heroes' own.
// Usage, after a build of Eval, from this folder: dotnet fsi count.fsx > ../../.run/potions.tsv
#load "../story-bugs/saved.fsx"

open System.IO
open System.Collections.Generic
open RPGGen.Core
open RPGGen.Eval

let seen = HashSet<string>()
let clean (text: string) = text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")

let stories =
    seq {
        for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
            if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                match StoryJudge.readStories folder with
                | Ok found ->
                    for story in found do
                        Path.GetFileName folder, story
                | Error _ -> ()
    }

for run, story in stories do
    for turn in Saved.turns (run, story) do
        let page, world = turn.Page, turn.Before

        if seen.Add(string page.Number + page.Narration) && page.Round.IsNone then
            match PotionKept.asked world page.Input page.Requested with
            | [] -> ()
            | hurt ->
                let names = hurt |> List.map (fun hero -> $"{hero.Name} ({hero.Life})") |> String.concat ", "
                printfn "%s" (String.concat "\t" [ run; string turn.Story; string page.Number; names; clean page.Input; clean page.Beat ])

eprintfn $"{seen.Count} pages"
