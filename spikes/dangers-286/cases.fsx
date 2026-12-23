// #286 part B's 40 cases (evals/scenarios/dangers/), each a scenario that plays on from a saved page.
// The rule, committed before it was run: standoffs-since-18dec.json holds one stand-off a story, picked by code
// (pickpages.fsx), none from the threat gate. Keep those the build would ask the threat question about on their own
// page. In the file's order (by run and story), take 40 spread evenly: of n kept, numbers k*n/40 for k = 0..39.
// The player is the bot, cooperative and passive in turn.
// Usage: dotnet fsi spikes/dangers-286/cases.fsx
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let runs = "I:/Repos/RPGGen/evals/runs"
let wanted = 40

type Case = { Story: string; Page: int; Pages: int }

let raw =
    match Json.deserialize<Case list> (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "standoffs-since-18dec.json"))) with
    | Ok cases -> cases
    | Error error -> failwith error

let stories =
    raw
    |> List.map (fun case -> case.Story.Split('/')[0])
    |> List.distinct
    |> List.toArray
    |> Array.Parallel.collect (fun run ->
        match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
        | Error error -> failwith error
        | Ok set -> [| for name, seed, pages in set -> $"{run}/{name}-s{seed}", pages |])
    |> Map.ofArray

/// The question the first plot step of the run will ask: the last page without its plot step, then the notebook moved.
let asked (case: Case) =
    let pages = stories[case.Story] |> List.filter (fun page -> page.Number <= case.Page)
    let ending plotted = List.truncate (pages.Length - 1) pages @ [ { List.last pages with Plotted = plotted; Arced = None } ]
    Dangers.question (ending (Some(Notebook.advance (ending None) Notebook.noAnswers)))

let kept = raw |> List.filter (fun case -> match asked case with Some(Dangers.Threatens _) -> true | _ -> false)
let picked = [ for k in 0 .. wanted - 1 -> kept[k * kept.Length / wanted] ]
let folder = Path.Combine(root, "evals", "scenarios", "dangers")
Directory.CreateDirectory folder |> ignore

for index, case in List.indexed picked do
    let run, rest = case.Story.Split('/')[0], case.Story.Split('/')[1]
    let cut = rest.LastIndexOf "-s"
    let name = rest.Substring(0, cut)

    let scenario =
        {| opening = name.Split('-')[0]
           persona = (if index % 2 = 0 then "cooperative" else "passive")
           turns = 6
           from = {| Run = run; Scenario = name; Seed = int (rest.Substring(cut + 2)); Page = case.Page |} |}

    let text = JsonSerializer.Serialize(scenario, JsonSerializerOptions(WriteIndented = true))
    File.WriteAllText(Path.Combine(folder, $"foe-{index + 1:D2}.json"), text.Replace("\r\n", "\n") + "\n")

printfn "stand-offs %d, kept %d, picked %d (distinct %d)" raw.Length kept.Length picked.Length (List.distinct picked).Length
