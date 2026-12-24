// #354, offline (no model): every saved answer (first and kept) that pays a promise in coin, applied again by this build. One row each:
// what was refused and why, the events, and what the party has gained in coin and treasure. Run it on two builds and compare the rows.
// Then the purses of someone who has paid, handed to a member on a later page of a story.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/paid-purse-354/replay.fsx <rows.tsv> <folder of runs> [...]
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
    |> Seq.filter (fun line -> line.ValueKind = JsonValueKind.Object)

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


let ofParty (world: World) =
    let gold = world.Party |> List.sumBy (fun who -> world.Characters[who].Gold)

    let treasure =
        world.Items.Values
        |> Seq.filter (fun item ->
            not (item.Tags.Contains "destroyed")
            && Denials.holderOf world Set.empty (Id.item item.Id)
               |> Option.exists (fun who -> List.contains who world.Party))
        |> Seq.sumBy Promises.worth

    gold, treasure

let paysCoin (op: Op) =
    match op with
    | PayPromise(_, _, cp, _) -> cp > 0
    | _ -> false

let rows =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])
    |> List.filter (fun (_, _, ops) -> List.exists paysCoin ops)
    |> List.toArray
    |> Array.Parallel.map (fun (saved, which, ops) ->
        let now = applied saved true ops
        let used = now.Events |> List.filter _.IsItemDestroyed

        [ saved.Key
          saved.Kind
          which
          now.Rejected |> List.map (_.Op >> Json.serialize) |> String.concat " "
          string (ofParty now.World)
          used |> List.map Json.serialize |> String.concat " "
          now.Rejected |> List.map (fun refused -> String.concat "; " refused.Errors) |> String.concat " | "
          now.Idle |> List.map (fun (_, refused) -> Json.serialize refused.Op) |> String.concat " "
          ops |> List.map Json.serialize |> String.concat " " ]
        |> String.concat "\t")

File.WriteAllLines(fsi.CommandLineArgs[1], rows)
printfn "pages %d, answers that pay a promise in coin %d" pages.Length rows.Length

// The saved events with each purse a payment would have emptied taken out: does the later page still find it?
let later =
    pages
    |> List.filter (fun saved -> saved.Kind.StartsWith "story")
    |> List.collect (fun saved ->
        let payers = saved.Before.Promises |> List.filter (fun promise -> not promise.Open && promise.Item.IsNone)

        saved.Page.Requested
        |> List.choose (fun op ->
            match op with
            | TransferItem(item, _) ->
                match saved.Before.Items.TryFind item, Denials.holderOf saved.Before Set.empty (Id.item item) with
                | Some thing, Some who when
                    not (List.contains who saved.Before.Party)
                    && payers |> List.exists (fun promise -> promise.From = who)
                    && Promises.worth thing > 0
                    ->
                    Some $"{saved.Key}: {thing.Name}, {Promises.worth thing} cp"
                | _ -> None
            | _ -> None))

printfn "a paid giver treasure handed over on a later page: %d" later.Length
later |> List.iter (printfn "  %s")
