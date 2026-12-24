// #415, offline and read-only: of the cases a reader marked, those whose person the world already holds in another place.
// Usage: dotnet fsi spikes/nobody-made-415/elsewhere.fsx <key.json> <case numbers, by commas> <folder of runs>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case = { case: int; Run: string; Scenario: string; Page: int; Input: string; Told: string }

let wanted = fsi.CommandLineArgs[2].Split ',' |> Array.map int |> Set.ofArray

let cases =
    match Json.deserialize<Case list> (File.ReadAllText fsi.CommandLineArgs[1]) with
    | Ok all -> all |> List.filter (fun one -> wanted.Contains one.case)
    | Error error -> failwith error

for one in cases do
    let stories =
        File.ReadLines(Path.Combine(fsi.CommandLineArgs[3], one.Run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.filter (fun saved -> saved.Scenario = one.Scenario)
        |> Seq.toList
        |> List.groupBy _.Seed
        |> List.map (fun (_, pages) -> pages |> List.map _.Page |> List.sortBy _.Number)

    let story = stories |> List.find (List.exists (fun page -> page.Input = one.Input && page.Narration = one.Told))
    let before = story |> List.filter (fun page -> page.Number < one.Page) |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    let text = one.Input + " " + one.Told

    let named =
        before.Characters.Values
        |> Seq.filter (fun who -> who.Kind = NonPlayer && who.Location <> before.PartyLocation)
        |> Seq.filter (fun who -> who.Name.Split ' ' |> Array.exists (fun part -> part.Length > 3 && Regex.IsMatch(text, $@"\b{Regex.Escape part}\b")))
        |> Seq.map _.Name
        |> String.concat ", "

    let all = before.Characters.Values |> Seq.filter (fun who -> who.Kind = NonPlayer) |> Seq.map _.Name |> String.concat ", "
    printfn "%d\t%s\tin the world: %s" one.case (if named = "" then "-" else named) all
