// #537: how many beaten foes are a band held as one body, and how many pages were written with an unmarked dead one elsewhere. No model.
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

/// By words, for a count only: a band's own word, "two of", or a last word in the plural.
let isBand (one: Character) =
    Regex.IsMatch(one.Name, @"\b(crew|gang|pack|band|swarm|patrol|mob|squad|group|horde|guards|men|twins)\b", RegexOptions.IgnoreCase)
    || Regex.IsMatch(one.Concept + " " + one.Visual, @"^(a |an |the )?(small |large |rough )?(crew|gang|pack|band|swarm|patrol|mob|squad|group|horde|pair) of", RegexOptions.IgnoreCase)
    || Regex.IsMatch(one.Name, @"[a-z]{3,}[^s'’u]s$")

let stories =
    Directory.GetDirectories runs
    |> Array.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> Array.filter File.Exists
    |> Array.Parallel.collect (fun file ->
        try
            match Images.readSet file with
            | Ok stories -> stories |> List.map (fun (_, _, pages) -> pages) |> List.filter (List.isEmpty >> not) |> List.toArray
            | Error _ -> [||]
        with _ -> [||])

let facts =
    stories
    |> Array.Parallel.collect (fun pages ->
        pages
        |> List.fold
            (fun (past, found) page ->
                let now = past @ [ page ]
                let world = Evolve.ofPages past
                let after = Evolve.ofPages now
                let dead (world: World) = world.Characters.Values |> Seq.filter (fun one -> one.Life = Dead && one.Kind = NonPlayer) |> Seq.toList

                let died =
                    if past.IsEmpty then [] else
                        let before = dead world |> List.map _.Id |> Set.ofList
                        dead after |> List.filter (fun one -> not (before.Contains one.Id)) |> List.map (fun one -> page.Narration, one.Name, isBand one)

                let elsewhere = not past.IsEmpty && page.Round.IsNone && dead world |> List.exists (fun one -> one.Location <> world.PartyLocation)
                now, (page.Narration, page.Round.IsNone, elsewhere, died) :: found)
            ([], [])
        |> snd
        |> List.toArray)
    |> Array.distinctBy (fun (text, _, _, _) -> text)

let died = facts |> Array.toList |> List.collect (fun (_, _, _, died) -> died)
let bands = died |> List.filter (fun (_, _, band) -> band) |> List.map (fun (_, name, _) -> name)
printfn $"different pages {facts.Length}; not of a round {facts |> Array.filter (fun (_, plain, _, _) -> plain) |> Array.length}; with a dead one elsewhere {facts |> Array.filter (fun (_, _, elsewhere, _) -> elsewhere) |> Array.length}"
printfn $"foes killed {died.Length}; bands {bands.Length}"
for band in bands do printfn "%s" band
