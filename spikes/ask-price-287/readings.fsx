/// #287, offline: every saved story page on which a person was asked for a reward (the question in calls.jsonl), put
/// (taken as a Reward with no thing: the reader's own reply is not saved), through this build's `Asked.ofReading` with the
/// page's own world. "no saved page or person": a page torn out, or a name the question cut short.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rewardWords = "They want you to promise them a reward for a job."

let asked (calls: string) =
    File.ReadAllLines calls
    |> Array.filter (fun line -> line.Contains "\"personcheck\"" && line.Contains rewardWords)
    |> Array.map (fun line ->
        let root = (JsonDocument.Parse line).RootElement
        root.GetProperty("Number").GetInt32(), ((string (root.GetProperty "Question")).Split('.')[0]).Replace("You are ", ""))
    |> Array.distinct

let row (folder: string) (all: Page list) (number: int, name: string) =
    let before =
        all |> List.filter (fun page -> page.Number < number) |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty

    match
        all |> List.tryFind (fun page -> page.Number = number),
        before.Characters.Values |> Seq.tryFind (fun person -> person.Name = name)
    with
    | Some page, Some person ->
        let count key = page.Timings.TryFind key |> Option.defaultValue 0.0
        let way = if count "persontold" > 0.0 then Asked.Way.Told else Asked.Way.Asked
        let now = Asked.ofReading before (Promises.opened before) page.Input person.Id way Asked.Want.Reward None
        let promised = Evolve.pageEvents page |> List.exists _.IsPromiseMade

        printfn
            "%s p%d | %s | %A yes %.0f no %.0f | v2 asks: %b | promise: %b | %s"
            folder number name way (count "personyes") (count "personno") now.IsSome promised page.Input
    | _ -> printfn "%s p%d | %s | no saved page or person" folder number name

for calls in Directory.GetFiles(fsi.CommandLineArgs[1], "calls.jsonl", SearchOption.AllDirectories) |> Array.sort do
    match asked calls with
    | [||] -> ()
    | found ->
        let folder = Path.GetDirectoryName calls
        let name = Path.GetFileName folder
        let run = Path.GetDirectoryName(Path.GetDirectoryName folder)

        match Jsonl.read<LegalitySet.StoryLine> (Path.Combine(run, "pages.jsonl")) with
        | Ok lines ->
            let all = lines |> List.filter (fun line -> $"{line.Scenario}-s{line.Seed}" = name) |> List.map _.Page
            found |> Array.iter (row name all)
        | Error error -> eprintfn "%s: %s" run error
