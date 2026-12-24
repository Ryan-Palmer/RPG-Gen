// #411, offline (no model): every saved answer (first and kept) that makes a thing, applied again by this build, one line each. Run it on two
// builds and compare the files (docs/design/found-twice.md, marks 1 to 4). The rows hold players' words: write them to an ignored folder.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/found-twice-411/judge.fsx <rows.tsv> <folder of runs> [...]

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
    |> Seq.filter (fun saved -> saved.ValueKind = JsonValueKind.Object)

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
          Denials = (if round || not denials then None else Some { Denials.ofPage saved.Before played with Said = saved.Page.Input })
          MayStopFighting = Set.empty
          RoundPage = round && denials
          Budget = Decide.Budget.Unchecked }

    Decide.applyInOrder context saved.Before ops

/// One line for each saved answer that makes a thing: what this build does with it. Compared between two builds by diff.
let judged =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])
    |> List.filter (fun (_, _, ops) -> ops |> List.exists _.IsCreateItem)
    |> List.toArray
    |> Array.Parallel.map (fun (saved, which, ops) ->
        let now = applied saved true ops
        let refusals = now.Rejected |> List.map (fun rejection -> Json.serialize rejection.Op + " " + String.concat "; " rejection.Errors)
        // What a member held at the end, by id, so that a drop can be checked.
        let held =
            now.World.Items.Values
            |> Seq.filter (fun item -> Denials.holderOf now.World Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who now.World.Party))
            |> Seq.map (_.Id >> Id.item)
            |> String.concat ","

        // Each thing taken instead of made (#424): who had it (and how they were), who has it, and how many of its name there were and are.
        let taken =
            now.Taken
            |> List.map (fun (_, op) ->
                match op with
                | TransferItem(id, _) ->
                    let holder (world: World) =
                        match Denials.holderOf world Set.empty (Id.item id) with
                        | Some who when List.contains who world.Party -> $"member {Id.character who}"
                        | Some who -> $"{world.Characters[who].Life} {Id.character who}"
                        | None -> "ground"
                    let count (world: World) =
                        world.Items.Values |> Seq.filter (fun item -> Slug.ofName item.Name = Slug.ofName saved.Before.Items[id].Name) |> Seq.length
                    $"{Id.item id}: {holder saved.Before} > {holder now.World}, {count saved.Before} > {count now.World}"
                | op -> $"{op}")
            |> String.concat " | "

        [ saved.Key; which; saved.Page.Input; now.Idle |> List.map (fun (_, refused) -> Json.serialize refused) |> String.concat " "
          String.concat " | " refusals; Json.serialize now.Events; held; ops |> List.map Json.serialize |> String.concat " "; saved.Page.Narration; taken ]
        |> List.map (fun text -> text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '))
        |> String.concat "\t")

File.WriteAllLines(fsi.CommandLineArgs[1], judged)
printfn "pages %d; answers that make a thing: %d" pages.Length judged.Length
