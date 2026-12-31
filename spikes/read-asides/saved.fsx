// Saved pages, no model: the player's own dice in their words and what was rolled for them; the questions asked at the table,
// which of them code would answer, and what their answers set.
//   dotnet build tests/RPGGen.Server.Tests, then: dotnet fsi spikes/read-asides/saved.fsx dice|asks
// Prints words of our eval runs only.
#I "../../tests/RPGGen.Server.Tests/bin/Debug/net11.0"
#r "FSharp.SystemTextJson.dll"
#r "FsToolkit.ErrorHandling.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Engine.dll"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Line = { Scenario: string; Seed: int; Page: Page }

let dice = Regex(@"\b(nat(ural)?[ -]?(20|twenty)|roll(ed|s|ing)?\b[^.]{0,25}\b\d+|\d+ on (the|my|a) (die|dice|roll|d20)|crit(ical)?s?\b)", RegexOptions.IgnoreCase)

let lines (test: string -> bool) =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun run -> not (run.Contains "blind") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Seq.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.filter test
        |> Seq.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)
        |> Seq.map (fun line -> Path.GetFileName run, line))

match fsi.CommandLineArgs |> Array.tryItem 1 with
| Some "dice" ->
    let input = Regex "\"Input\":\"((?:[^\"\\\\]|\\\\.)*)\""

    let found = lines (fun line -> dice.IsMatch((input.Match line).Groups[1].Value)) |> Seq.toList
    printfn "%d pages, %d different lines" found.Length (found |> List.distinctBy (fun (_, line) -> line.Page.Input) |> List.length)

    for words, pages in found |> List.groupBy (fun (_, line) -> line.Page.Input) |> List.truncate 40 do
        printfn "\n%s  (%d)" words pages.Length
        let page = (snd pages.Head).Page
        for action in page.Actions do printfn "   act   %s: %s [%s]" (Id.character action.Actor) action.Intent ((string action.Kind).Split('\n')[0])
        for roll in page.Rolls do printfn "   roll  %s" ((sprintf "%A" roll).Replace("\n", " ").Replace("  ", "") |> fun text -> text.Substring(0, min 230 text.Length))
        printfn "   page  %s" (page.Narration.Substring(0, min 300 page.Narration.Length).Replace("\n", " "))
| _ ->
    let asides =
        lines _.Contains("\"Asides\":[{") |> Seq.collect (fun (run, line) -> line.Page.Asides |> Option.defaultValue [] |> List.map (fun aside -> run, aside)) |> Seq.toList
    printfn "%d asides" asides.Length
    for kind, count in asides |> List.collect (fun (_, aside) -> aside.Events |> List.map (fun event -> (string event).Split(' ', '\n')[0])) |> List.countBy id do printfn "  %s %d" kind count
