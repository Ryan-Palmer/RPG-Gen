/// #290, no model: what the chronicler was given and wrote after a party death. An entry replaces the page summaries in "story
/// so far", so a death it leaves out is gone. Prints the sentences of each story's entries that name a dead member.
///   dotnet fsi spikes/untold-deaths-290/chronicle.fsx
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let deathWord = Regex(@"\b(dead|dies|died|death|killed|slain|corpse|body|perished|succumb\w*|lifeless|lost his life|lost her life)\b", RegexOptions.IgnoreCase)
let sentences (text: string) = Regex.Split(text, @"(?<=[.!?])\s+") |> Array.toList

let rows =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.toList
    |> List.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            ((Evolve.empty, []), lines |> List.map _.Page |> List.sortBy _.Number)
            ||> List.fold (fun (world, found) page ->
                let after = Evolve.fold world (Evolve.pageEvents page)
                let dead = after.Party |> List.choose after.Characters.TryFind |> List.filter (fun who -> who.Life = Dead)

                after,
                found
                @ [ match page.Chronicle with
                    | Some entry ->
                        for who in dead ->
                            $"{Path.GetFileName folder}/{scenario}-s{seed} p{page.Number} {who.Name}",
                            sentences entry.WholeStory |> List.filter (fun text -> text.Contains who.Name)
                    | None -> () ])
            |> snd))

let says (_, named: string list) = named |> List.exists deathWord.IsMatch
printfn $"entries written with a dead member: {rows.Length}; a sentence naming them has a death word: {rows |> List.filter says |> List.length}"
for name, named in rows do
    printfn "%s [%b]: %s" name (says (name, named)) (named |> List.rev |> List.truncate 2 |> List.rev |> String.concat " ")
