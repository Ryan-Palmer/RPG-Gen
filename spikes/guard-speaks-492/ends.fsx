// #492 mark 3 (docs/design/dangers.md section 15): how each danger ended in a run of the guard cases. No model.
// Usage, after a build of RPGGen.slnx: dotnet fsi spikes/guard-speaks-492/ends.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

/// The odds the answer question gave on a page, each order as asked.
let answers (run: string) (scenario: string) (seed: int) =
    let file = Path.Combine(runs, run, "stories", $"{scenario}-s{seed}", "calls.jsonl")

    [ for line in File.ReadLines file do
          if line.Contains "\"answercheck\"" then
              use call = JsonDocument.Parse line

              let odds =
                  call.RootElement.GetProperty("Odds").GetString().Split(", ")
                  |> Array.map (fun word ->
                      let parts = word.Split ' '
                      parts[0], System.Double.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture))
                  |> Map.ofArray

              call.RootElement.GetProperty("Number").GetInt32(), Some odds ]
    |> List.groupBy fst
    |> List.map (fun (number, asked) -> number, asked |> List.map snd)
    |> Map.ofList

let stageOf (page: Page) = page.Plotted |> Option.bind _.Danger |> Option.map _.Stage

let ending (asked: Map<int, Map<string, float> option list>) (pages: Page list) =
    let warnedOn =
        pages
        |> List.tryPick (fun page ->
            match stageOf page with
            | Some(DangerStage.Warned on) when on = page.Number -> Some on
            | _ -> None)

    match warnedOn with
    | None -> "no warning"
    | Some on ->
        let later = pages |> List.filter (fun page -> page.Number > on)
        let overOn = later |> List.tryFind (fun page -> stageOf page |> Option.exists _.IsOver)
        let fightOn = later |> List.tryFind (fun page -> page.Events |> List.exists _.IsFightBegan)

        match fightOn, overOn with
        // A fight that opens after the danger was over is not the danger's.
        | Some _, None -> "fight"
        | Some fight, Some over when fight.Number <= over.Number -> "fight"
        | _, Some over ->
            let world = pages |> List.filter (fun page -> page.Number <= over.Number) |> Evolve.ofPages

            let gone =
                world.Notebook.Danger
                |> Option.bind (fun danger -> world.Characters.TryFind danger.Foe)
                |> Option.forall (fun foe -> not (Dangers.mayThreaten foe) || foe.Location <> world.PartyLocation)

            let before = pages |> List.find (fun page -> page.Number = over.Number - 1) |> stageOf

            // Play asks whether the party dealt with the foe only while the danger can go on.
            match asked.TryFind over.Number, before with
            | _ when gone -> "stopped"
            | None, _ -> "let go"
            | Some _, _ when over.Events |> List.exists _.IsLongRestEnded -> "let go"
            | Some odds, _ when not (Dangers.unanswered odds) -> "stopped"
            // Surely not dealt with, and over all the same after the answer page: a won roll against the foe.
            | Some _, Some(DangerStage.Warned _) -> "stopped"
            | _ -> "waited out"
        | None, None -> "still open"

/// Mark 2: the pages after the warning on which a fight began from an attack in the plan of the party's own turn. The
/// blind reader says of each whether the player wrote an attack.
let ownAttacks (pages: Page list) =
    match pages |> List.tryFind (fun page -> (stageOf page).IsSome) with
    | None -> []
    | Some warned ->
        [ for page in pages do
              if page.Number > warned.Number && page.Events |> List.exists _.IsFightBegan then
                  match page.Interpreted with
                  | Some plan when plan.Answer |> List.exists _.Kind.IsAttack -> page.Number
                  | _ -> () ]

for run in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
    | Error error -> printfn $"{run}: {error}"
    | Ok stories ->
        let ends =
            [ for scenario, seed, pages in stories -> $"{scenario}-s{seed}", ending (answers run scenario seed) pages ]

        printfn "%s" run

        for how, which in ends |> List.groupBy snd |> List.sortBy fst do
            printfn "  %-11s %2d  %s" how which.Length (which |> List.map fst |> String.concat " ")

        printfn "  fights begun by an attack in the party's own plan (did the player write it?):"

        for scenario, seed, pages in stories do
            for number in ownAttacks pages do
                let page = pages |> List.find (fun page -> page.Number = number)
                printfn $"    {scenario}-s{seed} p{number}: {page.Input}"
