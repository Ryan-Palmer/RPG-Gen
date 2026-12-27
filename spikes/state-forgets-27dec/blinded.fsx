// #495: did a light that went out leave a condition on a hero (Blinded), and was it still there later? No model.
//   Prints the heroes' conditions before each page, and what the page added or took off, from the page before the light goes out.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let pagesOf run scenario seed =
    File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Seq.filter _.Contains("\"Page\":{")
    |> Seq.map (fun line -> (JsonDocument.Parse line).RootElement)
    |> Seq.filter (fun root ->
        match root.TryGetProperty "Scenario", root.TryGetProperty "Seed" with
        | (true, name), (true, number) -> string name = scenario && string number = seed
        | _ -> false)
    |> Seq.choose (fun root -> Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.toOption)
    |> Seq.sortBy _.Number
    |> Seq.toList

for line in File.ReadAllLines ".run/lights-495/situations.tsv" do
    match line.Split '\t' with
    | [| run; scenario; seed; first; last; what |] ->
        let pages = pagesOf run scenario seed
        let worlds = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty
        printfn "== %s %s/%s out p%s to p%s %s" run scenario seed first last what

        for page, before in List.zip pages (List.take pages.Length worlds) do
            if page.Number >= int first && page.Number <= int last then
                let had = before.Party |> List.collect (fun id -> before.Characters[id].Conditions |> Seq.map (fun held -> $"{Id.character id}:%A{held}".ReplaceLineEndings " ") |> Seq.toList)

                let changed =
                    page.Events
                    |> List.choose (function
                        | ConditionAdded(who, condition, until) -> Some $"+{Id.character who}:{condition} until {until}"
                        | ConditionRemoved(who, condition) -> Some $"-{Id.character who}:{condition}"
                        | _ -> None)

                if not (had.IsEmpty && changed.IsEmpty) then printfn "   p%d had %A changed %A" page.Number had changed
    | _ -> ()
