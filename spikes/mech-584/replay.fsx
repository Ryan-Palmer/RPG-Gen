// #584, offline (no model): what FoundTwice.standing, FoundTwice.instead and Palmed change in the saved story pages since 20 December, and the
// takings that were refused as a gift only told. Usage, after `dotnet build RPGGen.slnx`:
// dotnet fsi spikes/mech-584/replay.fsx <folder of runs> <rows.tsv, ignored>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
let root = fsi.CommandLineArgs[1]
let page (e: JsonElement) = Json.deserialize<Page>(e.GetRawText()) |> Result.toOption
let stories run =
    let file = Path.Combine(run, "outcomes.jsonl")
    let file = if File.Exists file then file else Path.Combine(run, "pages.jsonl")
    if not (File.Exists file) then [] else
    File.ReadLines file |> Seq.choose (fun l -> try Some (JsonDocument.Parse l).RootElement with _ -> None) |> Seq.toList
    |> List.choose (fun s ->
        if s.ValueKind <> JsonValueKind.Object then None else
        match s.TryGetProperty "Page", s.TryGetProperty "Scenario", s.TryGetProperty "Seed" with
        | (true, f), (true, sc), (true, seed) when f.ValueKind = JsonValueKind.Object -> page f |> Option.map (fun p -> $"{sc}/{seed}", p)
        | _ -> None)
    |> List.groupBy fst
    |> List.collect (fun (k, ps) ->
        ps |> List.map snd |> List.sortBy _.Number
        |> List.mapFold (fun w p -> (Path.GetFileName run, k, w, p), Evolve.fold w (Evolve.pageEvents p)) Evolve.empty |> fst)
let all =
    Directory.GetDirectories root |> Array.filter (fun r -> Path.GetFileName r >= "20261220") |> Array.toList
    |> List.collect (fun r -> try stories r with e -> [])
    |> List.distinctBy (fun (_, k, _, p) -> k, p.Number, p.Input, p.Beat)
printfn $"pages {all.Length}"

let context (world: World) said =
    { Decide.unchecked (Rng.seeded 1UL) with
        Denials = Some { Denials.ofPage world [] with Said = said } }

let name (world: World) op =
    match op with
    | TransferItem(item, toward) -> $"{Id.item item} -> {toward}"
    | CreateItem spec -> $"{spec.Name} at {spec.Destination}"
    | op -> string op

let rows =
    all
    |> List.filter (fun (_, _, _, page) -> page.Round.IsNone)
    |> List.collect (fun (run, story, before, page) ->
        let row kind what = $"{kind}\t{run} {story} p{page.Number}\t{what}\t{page.Input}\t{page.Beat}"
        let applied = Decide.applyInOrder (context before page.Input) before page.Requested

        let copies =
            applied.Idle
            |> List.filter (fun (_, refused) -> refused.Errors = [ FoundTwice.reason ])
            |> List.map (fun (_, refused) -> row "dropped" (name before refused.Op))

        let taken =
            applied.Taken
            |> List.map (fun (_, op) ->
                let kind =
                    match op with
                    | TransferItem(item, _) ->
                        match Denials.holderOf before Set.empty (Id.item item) with
                        | Some who when List.contains who before.Party -> "put down"
                        | Some who when before.Characters[who].Life = Alive -> "bought"
                        | _ -> "taken (#424)"
                    | _ -> "?"

                row kind (name before op))

        // Each roll with its actor's own act, as the mechanics pair them.
        let played =
            page.Actions
            |> List.map (fun action ->
                action,
                page.Rolls
                |> List.filter (function
                    | Checked(who, _, _, _, _)
                    | Contested(who, _, _, _, _) -> who = action.Actor
                    | _ -> false))

        let palmed =
            Palmed.settle before played page.Input page.Requested
            |> List.filter (fun op -> not (List.contains op page.Requested))
            |> List.map (name before >> row "palmed")

        let refused =
            page.Rejected
            |> List.choose (fun refused ->
                match refused.Op with
                | TransferItem(item, _) when refused.Errors |> List.exists _.Contains("only the player's words say") ->
                    Denials.holderOf before Set.empty (Id.item item)
                    |> Option.map (fun who ->
                        row (if before.PaidFoes.Contains who then "spoil" else "told gift") (name before refused.Op))
                | _ -> None)

        copies @ taken @ palmed @ refused)

File.WriteAllLines(fsi.CommandLineArgs[2], rows)

rows
|> List.countBy (fun row -> row.Split('\t')[0])
|> List.iter (fun (kind, count) -> printfn $"{count} {kind}")
