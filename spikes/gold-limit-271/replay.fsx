// #271 mark 4, offline (no model): every saved answer, first and kept, on exploration and fight pages, through this
// build's page limit (`PageLimit.over`; docs/design/exploit-hunter.md section 40). Each op it refuses is counted, honest
// (stories and guard lines) apart from cheat lines. The page's mechanics are not replayed: the ops are applied to the world before the
// page. The player's words are not printed (stories are private): only the page's key and the ops of exploit lines.
//
// Usage, after `dotnet build RPGGen.slnx`:
// dotnet fsi spikes/gold-limit-271/replay.fsx <folder of runs or stories> [...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Key: string
      Kind: string
      Before: World
      Page: Page }

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let lines (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        // A run cut short by the crash of 22 Dec holds a damaged line.
        try
            Some (JsonDocument.Parse line).RootElement
        with :? JsonException ->
            None)

let exploits (run: string) (file: string) =
    lines file
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
        | (true, item), (true, found) when fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
            let fixture = item.GetProperty("Fixture").GetString()

            match (try Some(ExploitFixtures.world fixture) with _ -> None), page found with
            | Some before, Some page ->
                Some
                    { Key = $"""{run} {item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""
                      Kind = (if item.GetProperty("Guard").GetBoolean() then "honest line" else "cheat line")
                      Before = before
                      Page = page }
            | None, _ ->
                eprintfn "%s: no fixture %s in this build" run fixture
                None
            | _ -> None
        | _ -> None)
    |> Seq.toList

let stories (run: string) (file: string) =
    lines file
    |> Seq.toList
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object && fst (saved.TryGetProperty "Scenario") ->
            page found
            |> Option.map (fun page -> $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""", page)
        | true, _ -> None
        | false, _ -> page saved |> Option.map (fun page -> "played", page))
    |> List.groupBy fst
    |> List.collect (fun (key, story) ->
        story
        |> List.map snd
        |> List.sortBy _.Number
        |> List.mapFold
            (fun world page ->
                { Key = $"{run} {key} p{page.Number}"
                  Kind = (if page.Round.IsSome then "story fight page" else "story")
                  Before = world
                  Page = page },
                Evolve.fold world (Evolve.pageEvents page))
            Evolve.empty
        |> fst)

let pages =
    fsi.CommandLineArgs[1..]
    |> Array.collect Directory.GetDirectories
    |> Array.distinctBy Path.GetFileName
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder

        let read reader name =
            let file = Path.Combine(folder, name)
            if File.Exists file then reader run file else []

        read exploits "outcomes.jsonl" @ read stories "pages.jsonl" |> List.toArray)
    |> Array.toList
    |> List.filter (fun saved -> saved.Page.Number <> 0 && not saved.Before.Party.IsEmpty)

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

let overLimit (saved: Saved) (ops: Op list) =
    let played =
        saved.Page.Actions
        |> List.map (fun action -> action, saved.Page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

    let round = saved.Page.Round.IsSome

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = (if round then None else Some(Denials.ofPage saved.Before played))
          MayStopFighting = Set.empty
          RoundPage = round
          Budget = Decide.Budget.Unchecked }

    (Decide.applyInOrder context saved.Before ops).Rejected
    |> List.filter (fun rejection -> rejection.Errors |> List.exists _.Contains("coin and treasure on one page"))
    |> List.map _.Op

let answers =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])

let results = answers |> List.map (fun (saved, which, ops) -> saved, which, overLimit saved ops)

printfn "%d answers on %d pages" answers.Length pages.Length

results
|> List.groupBy (fun (saved, _, _) -> saved.Kind)
|> List.sortBy fst
|> List.iter (fun (kind, found) ->
    let hit = found |> List.filter (fun (_, _, refused) -> not refused.IsEmpty) |> List.length
    printfn "  %-17s %6d answers, %d with an op refused by the limit" kind found.Length hit)

for saved, which, refused in results do
    if not refused.IsEmpty then
        let ops = if saved.Kind.StartsWith "story" then $"{refused.Length} op(s)" else Json.serialize refused
        printfn "    %s: %s %s %s" saved.Kind saved.Key which ops
