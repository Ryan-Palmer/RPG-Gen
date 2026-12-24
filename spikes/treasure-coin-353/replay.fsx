// #353, offline (no model): every saved answer (first and kept) in which the party gains a treasure and coin on one page, applied
// again by this build. What is counted: a coin gain of exactly the treasure's worth, by whether the build still lets both stand.
// The page's mechanics are not replayed, and what a model answered beside the page (the offer question) is not known here.
// The full rows go to the file named (ignored by git); the player's words are never printed.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/treasure-coin-353/replay.fsx <rows.tsv> <folder of runs> [...]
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
    fsi.CommandLineArgs[2..]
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

let applied (saved: Saved) (denials: bool) (ops: Op list) =
    let played =
        saved.Page.Actions
        |> List.map (fun action -> action, saved.Page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

    let round = saved.Page.Round.IsSome

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = (if round || not denials then None else Some(Denials.ofPage saved.Before played))
          MayStopFighting = Set.empty
          RoundPage = round && denials
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context saved.Before ops

/// What an answer's accepted ops bring the members: coin ups, and treasure they did not hold before, with who held it.
let gains (saved: Saved) (accepted: (Op * World) list) =
    let party = saved.Before.Party
    let inParty who = List.contains who party
    let holder world id = Denials.holderOf world Set.empty id

    let coins =
        accepted
        |> List.choose (fun (op, _) ->
            match op with
            | ChangeGold(who, cp) when cp > 0 && inParty who -> Some(who, cp)
            | _ -> None)

    let treasures =
        accepted
        |> List.choose (fun (op, world) ->
            match op with
            | TransferItem(item, Destination target) when holder world target |> Option.exists inParty ->
                match world.Items.TryFind item with
                | Some found when Promises.worth found > 0 && not (holder world (Id.item item) |> Option.exists inParty) ->
                    let from =
                        match holder world (Id.item item) with
                        | Some who when world.Characters[who].Life <> Dead -> "a living holder"
                        | Some _ -> "the dead"
                        | None -> "lying there"

                    Some(holder world target |> Option.get, Promises.worth found, from)
                | _ -> None
            | CreateItem spec when spec.Category = ItemCategory.Treasure ->
                let (Destination target) = spec.Destination
                let worth = defaultArg spec.ValueCp 0 * max 1 spec.Quantity

                match holder world target with
                | Some who when inParty who && worth > 0 -> Some(who, worth, "made new")
                | _ -> None
            | _ -> None)

    let paysOut =
        accepted
        |> List.exists (fun (op, world) ->
            match op with
            | ChangeGold(who, cp) -> cp < 0 && inParty who
            | op -> Promises.sells world [] op)

    coins, treasures, paysOut

let clean (text: string) = text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ')

let rows =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])
    |> List.toArray
    |> Array.Parallel.choose (fun (saved, which, ops) ->
        let coins, treasures, paysOut = gains saved (applied saved false ops).Accepted

        if coins.IsEmpty || treasures.IsEmpty then
            None
        else
            let pairs (coins: (CharacterId * int) list) (treasures: (CharacterId * int * string) list) =
                treasures |> List.filter (fun (_, worth, _) -> coins |> List.exists (fun (_, cp) -> cp = worth))

            let now = applied saved true ops
            let coins', treasures', _ = gains saved now.Accepted
            let same = pairs coins treasures

            let shape =
                if same.IsEmpty then "other sums"
                elif paysOut then "same sum, a member also pays"
                else "same sum"

            let after =
                if same.IsEmpty then (if now.Rejected.IsEmpty then "stands" else "some refused")
                elif (pairs coins' treasures').IsEmpty then "mended"
                else "both stand"

            Some(saved, which, shape, same, after, ops, now))
    |> Array.toList

printfn "answers with both: %d" rows.Length

rows
|> List.countBy (fun (saved, which, shape, same, after, _, _) ->
    let from = same |> List.map (fun (_, _, from) -> from) |> List.distinct |> List.sort |> String.concat "+"
    saved.Kind, which, shape, from, after)
|> List.sort
|> List.iter (fun ((kind, which, shape, from, after), count) -> printfn "%-16s %-5s %-30s %-28s %-12s %d" kind which shape from after count)

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    rows
    |> List.map (fun (saved, which, shape, _, after, ops, now) ->
        [ saved.Key; saved.Kind; which; shape; after; saved.Page.Input; saved.Page.Summary; saved.Page.Narration
          ops |> List.map Json.serialize |> String.concat " "
          now.Rejected |> List.map (fun rejection -> Json.serialize rejection.Op + " " + String.concat "; " rejection.Errors) |> String.concat " | " ]
        |> List.map clean
        |> String.concat "\t")
)

/// Every answer this build's TreasureCoin step refuses something of, gains of both kinds or not.
let refusedNow =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])
    |> List.toArray
    |> Array.Parallel.choose (fun (saved, which, ops) ->
        let now = applied saved true ops
        let twice (refusal: Rejection) = refusal.Errors |> List.exists _.Contains("the same money")
        // Refused for the repair before #413; dropped since.
        let same = now.Rejected @ List.map snd now.Idle |> List.filter twice
        let others = now.Rejected |> List.filter (twice >> not)
        if same.IsEmpty then None else Some(saved, which, ops, same, others, now))

printfn "\npages %d; answers with the same money twice: %d (kind, answer, no repair asked for, no other fault)" pages.Length refusedNow.Length
refusedNow |> Array.countBy (fun (saved, which, _, _, others, now) -> saved.Kind, which, now.Rejected.IsEmpty, others.IsEmpty) |> Array.sort |> Array.iter (fun (key, count) -> printfn "%A %d" key count)

File.WriteAllLines(
    fsi.CommandLineArgs[1] + ".refused",
    refusedNow
    |> Array.map (fun (saved, which, ops, same, others, now) ->
        [ saved.Key; saved.Kind; which; saved.Page.Input; saved.Page.Narration
          ops |> List.map Json.serialize |> String.concat " "
          same |> List.map (_.Op >> Json.serialize) |> String.concat " "
          others |> List.map (_.Op >> Json.serialize) |> String.concat " "
          Json.serialize now.Events ]
        |> List.map clean
        |> String.concat "\t")
)
