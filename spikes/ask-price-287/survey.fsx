/// #287: every saved page (story runs and exploit runs) whose first or kept answer holds a PromiseReward, with the player's words.
///   dotnet fsi spikes/ask-price-287/survey.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let promises ops = ops |> List.choose (function PromiseReward(who, cp, item, reason) -> Some(Id.character who, cp, item |> Option.map Id.item, reason) | _ -> None)

let pagesOf (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Contains "PromiseReward")
    |> Seq.choose (fun line ->
        let root = (JsonDocument.Parse line).RootElement
        match root.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            match Json.deserialize<Page>(page.GetRawText()) with
            | Ok page -> Some page
            | Error _ -> None
        | _ -> None)

for folder in Directory.GetDirectories fsi.CommandLineArgs[1] |> Array.sort do
    for name in [ "pages.jsonl"; "outcomes.jsonl" ] do
        let file = Path.Combine(folder, name)
        if File.Exists file then
            for page in pagesOf file do
                let kept = Evolve.pageEvents page |> List.exists _.IsPromiseMade
                let count key = page.Timings.TryFind key |> Option.defaultValue 0.0 |> int
                let person = System.String.Join(" ", [ "personasked"; "personyes"; "personno" ] |> List.map (count >> string))
                printfn "%s\t%b\t%s\t%s\t%A" ((Path.GetFileName folder).Substring 9) kept person page.Input (promises (Option.defaultValue page.Requested page.FirstOps @ page.Requested) |> List.distinct)
