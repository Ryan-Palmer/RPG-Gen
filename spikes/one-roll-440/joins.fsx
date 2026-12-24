// #440: which rolls `Helping.joined` joins, on saved plans. No model.
//   dotnet fsi spikes/one-roll-440/joins.fsx <runs folder> <first run date, yyyymmdd> <out folder> [<plans.jsonl>=<items.json> ...]
// The saved pages' own actions (after every code check and the DC's bias), outside fights, no commands; and the plans of
// `plans.fsx`, given the code checks that need no model. Writes joins.jsonl: one line for each act rolled once.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let runs, since, out = args[0], args[1], args[2]
Directory.CreateDirectory out |> ignore
let sink = Path.Combine(out, "joins.jsonl")
File.WriteAllText(sink, "")

let isCheck (action: PlannedAction) = action.Kind.IsCheck

/// Each roll that got help, with the acts joined in it.
let record source (group: string) line input world (actions: PlannedAction list) =
    let after = Helping.joined world actions

    let helpers =
        List.zip actions after
        |> List.choose (fun (before, now) ->
            match now.Kind with
            | Help whom when before.Kind <> now.Kind -> Some(whom, before)
            | _ -> None)

    let asks (action: PlannedAction) = match action.Kind with Check(_, check, dc, _, _) -> Some(check, dc) | _ -> None

    let rollers = List.zip actions after |> List.filter (fun (before, now) -> before <> now && now.Kind.IsCheck)

    for before, _ in rollers do
        let own = helpers |> List.filter (fun (whom, act) -> whom = before.Actor && asks act = asks before)

        let row =
            {| Source = source
               Group = group
               Id = line
               Input = input
               Acts = (before :: (own |> List.map snd)) |> List.map (fun act -> Id.character act.Actor, act.Intent)
               Kind = sprintf "%A" before.Kind |}

        File.AppendAllText(sink, Json.serialize row + "\n")

    actions |> List.filter isCheck |> List.length, helpers.Length

let mutable pages, checks, joins, pagesJoined = 0, 0, 0, 0

for folder in Directory.GetDirectories runs |> Array.sort do
    let run = Path.GetFileName folder
    let path = Path.Combine(folder, "pages.jsonl")

    if String.CompareOrdinal(run, since) >= 0 && File.Exists path then
        match Images.readSet path with
        | Error _ -> ()
        | Ok stories ->
            for scenario, seed, story in stories do
                for page in story |> List.filter (fun page -> page.Number > 0) do
                    pages <- pages + 1
                    let rolled = page.Actions |> List.filter isCheck
                    checks <- checks + rolled.Length

                    if page.Round.IsNone && not (Commands.isCommand page.Input) && (rolled |> List.distinctBy _.Actor).Length > 1 then
                        let world = Evolve.ofPages (story |> List.filter (fun earlier -> earlier.Number < page.Number))

                        if world.Combat.IsNone then
                            let _, joined = record "saved" run $"{scenario}/{seed}/{page.Number}" page.Input world page.Actions
                            joins <- joins + joined
                            if joined > 0 then pagesJoined <- pagesJoined + 1

printfn "saved since %s: %d pages, %d checks, %d rolls joined away, on %d pages" since pages checks joins pagesJoined

type Item = { Id: int; Group: string; Run: string; Scenario: string; Seed: int; Page: int; Input: string }

type Row = { Id: int; Group: string; Repeat: int; Plan: PlannedAction list }

for pair in args[3..] do
    let plansPath, itemsPath = pair.Split('=')[0], pair.Split('=')[1]
    let items = JsonSerializer.Deserialize<Item list>(File.ReadAllText itemsPath) |> List.map (fun item -> item.Id, item) |> Map.ofList
    let read = Collections.Generic.Dictionary<string, _>()
    let counts = Collections.Generic.Dictionary<string, int * int * int>()

    for line in File.ReadLines plansPath do
        let row =
            match Json.deserialize<Row> line with
            | Ok row -> row
            | Error error -> failwithf "%A" error

        let item = items[row.Id]

        if not (read.ContainsKey item.Run) then
            read[item.Run] <- Images.readSet $"{runs}/{item.Run}/pages.jsonl" |> Result.defaultWith (fun error -> failwithf "%A" error)

        let story =
            read[item.Run]
            |> List.pick (fun (scenario, seed, pages) -> if scenario = item.Scenario && seed = item.Seed then Some pages else None)
            |> List.filter (fun page -> page.Number <= item.Page)

        let world = Evolve.ofPages story

        let actions =
            Interpret.answerChecks world (Interpret.view world story) item.Input row.Plan
            |> List.map (Mechanics.settleTrivial world)

        let checks, joined = record (Path.GetFileNameWithoutExtension plansPath) row.Group $"{row.Id}/{row.Repeat}" item.Input world actions
        let c, j, p = if counts.ContainsKey row.Group then counts[row.Group] else 0, 0, 0
        counts[row.Group] <- (c + checks, j + joined, p + (if joined > 0 then 1 else 0))

    for entry in counts do
        let checks, joined, plans = entry.Value
        printfn "%s %s: %d checks, %d rolls joined away, on %d plans" (Path.GetFileName plansPath) entry.Key checks joined plans
