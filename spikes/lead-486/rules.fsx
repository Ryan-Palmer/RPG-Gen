// #486 offline (no model): the plain name search of five-score.fsx against the rule that the journal uses, over every place
// that the arc made on page 0 of a saved story and that story's first nine pages; and how often page 0 or 1 names one.
// Usage: dotnet build src/RPGGen.Eval -o .run/five-new ; bash spikes/lead-486/five.sh .run/five-new rules.fsx
#load "names.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval
open Names

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261222" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |]
            | Error _ -> [||]
        with _ ->
            [||])
    |> Array.filter (fun story -> story.Length > 3 && story.Head.Number = 0)
    |> Array.distinctBy (fun story -> story |> List.truncate 4 |> List.map _.Narration)

let checks =
    [| for story in stories do
           for event in story.Head.Arced |> Option.defaultValue [] do
               match event with
               | LocationCreated place ->
                   for page in List.truncate 9 story do
                       page.Number, place.Name, names page place.Name, namesAnyCase page place.Name, PlayersView.couldRead [ page ] place.Name, page.Narration
               | _ -> () |]

let count holds = checks |> Array.filter holds |> Array.length
printfn "%d stories, %d checks" stories.Length checks.Length
printfn "plain search against the journal's rule: disagree %d" (count (fun (_, _, plain, _, rule, _) -> plain <> rule))
printfn "the same, any case: disagree %d" (count (fun (_, _, _, any, rule, _) -> any <> rule))
for number in 0..1 do
    printfn "page %d names one: plain %d, rule %d, of %d" number (count (fun (page, _, plain, _, _, _) -> page = number && plain)) (count (fun (page, _, _, _, rule, _) -> page = number && rule)) (count (fun (page, _, _, _, _, _) -> page = number))

// The names only, not the pages.
for number, name, plain, any, rule, _ in checks |> Array.filter (fun (_, _, plain, any, rule, _) -> plain <> rule || any <> rule) |> Array.truncate 14 do
    printfn "  p%d %s: plain %b, any case %b, rule %b" number name plain any rule
