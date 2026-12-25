// #492's 49 cases (docs/design/dangers.md section 15), each a scenario that plays on from a saved page: 9 to word the
// line (evals/scenarios/guard-tune/) and 40 for the gate, run once (evals/scenarios/guard-gate/).
// The rule: the saved stories since 22 December in which a person's warning came, their first, on a page with another
// after it that is no round page; a story whose pages up to the warning are those of an earlier run counts once. In order
// of run and story, 9 spread evenly (of n, numbers k*n/9) are for the wording, and 40 of the rest, spread evenly, the gate.
// It starts on the page of the warning, whose plot step both arms ask again. The player is the bot, cooperative and
// passive in turn. Reads no story aloud: prints counts only.
// Usage, after a build of RPGGen.slnx: dotnet fsi spikes/guard-speaks-492/cases.fsx
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = Path.Combine(__SOURCE_DIRECTORY__, "..", "..")
let runs = "I:/Repos/RPGGen/evals/runs"

type Case =
    { Run: string; Scenario: string; Seed: int; Page: int; Block: string; Before: string list }

/// The page of a story's first warning, when the one who gives it is a person with a stat block.
let warned (pages: Page list) =
    pages
    |> List.tryPick (fun page ->
        page.Plotted
        |> Option.bind _.Danger
        |> Option.bind (fun danger ->
            match danger.Stage with
            | DangerStage.Warned on when on = page.Number ->
                let world = pages |> List.filter (fun earlier -> earlier.Number <= on) |> Evolve.ofPages
                world.Characters.TryFind danger.Foe |> Option.filter Creatures.isPerson |> Option.bind _.StatBlock |> Option.map (fun block -> on, block)
            | _ -> None))
    |> Option.filter (fun (on, _) -> pages |> List.exists (fun page -> page.Number = on + 1 && page.Round.IsNone))

let read =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.filter (fun folder -> Path.GetFileName folder >= "20261222" && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.map (fun folder -> Path.GetFileName folder, Images.readSet (Path.Combine(folder, "pages.jsonl")))
    |> Array.toList

let cases =
    read
    |> List.collect (fun (run, set) ->
        match set with
        | Error _ -> []
        | Ok stories ->
            [ for scenario, seed, pages in stories do
                  // Whole stories only: a run that played on from a page keeps the pages before it.
                  match pages with
                  | first :: _ when first.Number = 0 && pages |> List.mapi (fun index page -> page.Number = index) |> List.forall id ->
                      match warned pages with
                      | Some(on, block) ->
                          { Run = run; Scenario = scenario; Seed = seed; Page = on; Block = string block
                            Before = pages |> List.filter (fun page -> page.Number <= on) |> List.map _.Narration }
                      | None -> ()
                  | _ -> () ])
    |> List.distinctBy _.Before
    |> List.sortBy (fun case -> case.Run, case.Scenario, case.Seed)

let spread count (from: Case list) = [ for index in 0 .. count - 1 -> from[index * from.Length / count] ]
let counts (from: Case list) = from |> List.countBy _.Block |> List.sortByDescending snd |> List.map (fun (block, count) -> $"{block} {count}") |> String.concat ", "

printfn "runs %d, not readable by this build %d; cases %d: %s" read.Length (read |> List.filter (snd >> Result.isError) |> List.length) cases.Length (counts cases)

let tune = spread 9 cases
let gate = cases |> List.except tune |> spread 40

let write set (picked: Case list) =
    let folder = Path.Combine(root, "evals", "scenarios", set)
    Directory.CreateDirectory folder |> ignore

    for index, case in List.indexed picked do
        // The opening is not written again: any name the samples know will do for a story that is in none of them.
        let opening = case.Scenario.Split('-')[0]

        let scenario =
            {| opening = (if Samples.scenarioOpenings.ContainsKey opening then opening else "bell")
               persona = (if index % 2 = 0 then "cooperative" else "passive")
               turns = 4
               from = {| Run = case.Run; Scenario = case.Scenario; Seed = case.Seed; Page = case.Page |} |}

        let text = JsonSerializer.Serialize(scenario, JsonSerializerOptions(WriteIndented = true))
        File.WriteAllText(Path.Combine(folder, $"guard-{index + 1:D2}.json"), text.Replace("\r\n", "\n") + "\n")

    printfn "%s: %d (%s), distinct %d" set picked.Length (counts picked) (List.distinct picked).Length

if cases.Length >= 49 then
    write "guard-tune" tune
    write "guard-gate" gate
