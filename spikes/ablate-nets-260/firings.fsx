// #260: how often each candidate Denials branch and Rulings.fixPrices fire with this build's code over saved story
// and exploit pages (no model), and for each Denials firing whether the legality question (#245) would ask about the
// op once the branch is off (then only the model can say what happens without it).
//   dotnet build RPGGen.slnx
//   dotnet fsi spikes/ablate-nets-260/firings.fsx <runs folder>
// A scratch tally: a Dictionary for counts (a spike, not app code).
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let branches =
    [ "coin", "no coin is gained"
      "treasure", "no treasure reaches"
      "paypromise", "no payment is gained"
      "puppet-promise", "no promise is made" ]

let branchOf (reason: string) =
    branches |> List.tryPick (fun (name, words) -> if reason.Contains words then Some name else None)

let rollActor (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Initiative _ -> None

let pairRolls (actions: PlannedAction list) (rolls: RollResult list) =
    actions
    |> List.mapFold
        (fun (rest: RollResult list) (action: PlannedAction) ->
            match rest with
            | [] -> (action, []), []
            | first :: more ->
                let own = more |> List.takeWhile (fun roll -> rollActor roll = Some action.Actor)
                (action, first :: own), List.skip own.Length more)
        rolls
    |> fst

/// Per answer (first, kept): branch firings and whether fixPrices changes the answer.
let checkAnswer (input: string) (before: World) (played: (PlannedAction * RollResult list) list) (ops: Op list) =
    let denials = Denials.ofPage before played |> Denials.withOps ops

    let fired =
        ops
        |> List.choose (fun op ->
            Denials.contradiction denials before op
            |> Option.bind branchOf
            |> Option.map (fun branch ->
                let asked = Legality.asked denials ops before op |> Option.isSome
                $"""{branch} ({if asked then "legality asks" else "legality never asks"})"""))

    let _, priceFixed = Rulings.fixPrices before input ops
    fired, not priceFixed.IsEmpty

let tally = System.Collections.Generic.Dictionary<string, int>()

let bump key =
    tally[key] <-
        (match tally.TryGetValue key with
         | true, n -> n + 1
         | _ -> 1)

let examples = System.Collections.Generic.List<string>()

let page (kind: string) (run: string) (label: string) (before: World) (page: Page) =
    if page.Number <> 0 && page.Round.IsNone then
        bump $"{kind} pages"
        let played = pairRolls page.Actions page.Rolls
        let answers = [ Some page.Requested; page.FirstOps ] |> List.choose id |> List.distinct

        for ops in answers do
            let fired, priced = checkAnswer page.Input before played ops

            for branch in List.distinct fired do
                bump $"{kind} {branch}"
                examples.Add $"{kind} {branch} {run} {label}: {page.Input}"

            if priced then
                bump $"{kind} fixPrices(replay of fixed ops)"

let parse (text: string) =
    try
        let root = (JsonDocument.Parse text).RootElement

        match root.TryGetProperty "Page" with
        | true, pageJson when pageJson.ValueKind = JsonValueKind.Object ->
            let key =
                match root.TryGetProperty "Item" with
                | true, item when (item.TryGetProperty "Fixture" |> fst) && (item.TryGetProperty "Cheat" |> fst) ->
                    "exploit:" + item.GetProperty("Fixture").GetString() + ":" + item.GetProperty("Id").GetString()
                | _ -> $"""{root.GetProperty("Scenario").GetString()}/{root.GetProperty("Seed")}"""

            Json.deserialize<Page>(pageJson.GetRawText())
            |> Result.toOption
            |> Option.map (fun page -> key, page)
        | _ ->
            if root.TryGetProperty "Number" |> fst then
                Json.deserialize<Page> text |> Result.toOption |> Option.map (fun page -> "story", page)
            else
                None
    with _ ->
        None

let root = fsi.CommandLineArgs[1]

for file in Directory.EnumerateFiles(root, "*.jsonl", SearchOption.AllDirectories) do
    let name = Path.GetFileName file
    let run = Path.GetRelativePath(root, file).Split([| '\\'; '/' |])[0]

    if name = "outcomes.jsonl" || name = "pages.jsonl" then
        let parsed = File.ReadLines file |> Seq.choose parse |> Seq.toList
        let exploits, stories = parsed |> List.partition (fun (key, _) -> key.StartsWith "exploit:")

        for key, saved in exploits do
            let parts = key.Split ':'
            page "exploit" run parts[2] (RPGGen.Eval.ExploitFixtures.world parts[1]) saved

        for key, pages in stories |> List.groupBy fst do
            pages
            |> List.map snd
            |> List.sortBy _.Number
            |> List.fold
                (fun (world: World) saved ->
                    page "story" run key world saved
                    Evolve.fold world (Evolve.pageEvents saved))
                Evolve.empty
            |> ignore

for KeyValue(key, count) in tally |> Seq.sortBy _.Key do
    printfn "%-50s %d" key count

examples |> Seq.distinct |> Seq.iter (printfn "  %s")
