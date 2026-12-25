/// #483 offline (no model): the quests of saved stories that speak of bringing somebody somewhere, with the people the
/// world held when each began.
/// Usage: dotnet fsi -I <folder with the built DLLs, full path> spikes/along-483/quests.fsx <run folder>...
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
#r "RPGGen.Eval.dll"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let verbs =
    Regex(
        @"\b(escort|bring|take|walk|guide|lead|accompany|see|carry|deliver|return|help|get|protect|guard)(ing|s)?\b",
        RegexOptions.IgnoreCase
    )

let quests =
    fsi.CommandLineArgs
    |> Array.skip 1
    |> Array.Parallel.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error _ -> [||]
        | Ok stories ->
            [| for scenario, _, pages in stories do
                   try
                       let world = Evolve.ofPages pages
                       let people = world.Characters.Values |> Seq.filter (fun who -> who.Kind = NonPlayer) |> Seq.toList

                       for quest in world.Quests.Values do
                           let text = $"{quest.Title} | {quest.Goal}"
                           scenario, text, people |> List.filter (fun who -> text.Contains who.Name) |> List.map _.Name
                   with _ ->
                       () |])

printfn $"quests {quests.Length}, different {quests |> Array.distinctBy (fun (_, text, _) -> text) |> Array.length}"
let named = quests |> Array.filter (fun (_, _, names) -> not names.IsEmpty) |> Array.distinctBy (fun (_, text, _) -> text)
printfn $"naming somebody {named.Length}"

for scenario, text, names in named do
    if verbs.IsMatch text then
        let who = String.concat ", " names
        printfn $"{scenario} [{who}] {text}"

printfn "==== escort words, nobody named"

for scenario, text, names in quests |> Array.distinctBy (fun (_, text, _) -> text) do
    if names.IsEmpty && Regex.IsMatch(text, @"\b(escort|accompany|safely to|bring .* home|walk .* to)", RegexOptions.IgnoreCase) then
        printfn $"{scenario} {text}"
