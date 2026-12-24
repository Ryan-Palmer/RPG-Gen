// #411, offline (no model): every CreateItem that stands in a saved answer (first and kept) while the world before the answer already
// holds a live thing of a like name. Prints counts by shape; the rows, with the player's words, go to the ignored file named.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/found-twice-411/copies.fsx <rows.tsv> <folder of runs> [...]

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

let clean (text: string) = text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ')

let live (item: Item) = not (item.Tags.Contains "destroyed")

let words (name: string) =
    (Slug.ofName name).Split '-' |> Array.filter (fun word -> not (List.contains word [ "a"; "an"; "the"; "of"; "" ])) |> Set.ofArray

/// The last word is what the thing is: "Old Silver Plate" and "Silver Plate" are alike, "Silver Ring" is not.
let likeness (left: string) (right: string) =
    let last (name: string) = (Slug.ofName name).Split '-' |> Array.last
    let left', right' = words left, words right
    if Slug.ofName left = Slug.ofName right then Some "same name"
    elif last left = last right && (Set.isSubset left' right' || Set.isSubset right' left') then Some "longer name"
    else None

let where (saved: Saved) (world: World) (item: Item) =
    match Denials.holderOf world Set.empty (Id.item item.Id) with
    | Some who when List.contains who saved.Before.Party -> "member"
    | Some who when world.Characters[who].Life = Dead -> "dead"
    | Some who when world.Characters[who].Location = world.PartyLocation -> "person here"
    | Some _ -> "person away"
    | None ->
        let rec place seen (item: Item) =
            match item.Holder with
            | InLocation location -> Some location
            | InContainer container when not (Set.contains container seen) ->
                world.Items.TryFind container |> Option.bind (place (Set.add container seen))
            | _ -> None

        if place Set.empty item = Some world.PartyLocation then "lying here" else "elsewhere"

let rows =
    pages
    |> List.collect (fun saved ->
        [ match saved.Page.FirstOps with
          | Some ops -> saved, "first", ops
          | None -> ()
          saved, "kept", saved.Page.Requested ])
    |> List.toArray
    |> Array.Parallel.collect (fun (saved, which, ops) ->
        if ops |> List.exists _.IsCreateItem |> not then [||] else
        let now = applied saved true ops
        let start = saved.Before

        let moved =
            now.Accepted
            |> List.choose (fun (op, _) -> match op with TransferItem(id, _) -> Some id | DestroyItem(id, _) -> Some id | _ -> None)
            |> Set.ofList

        now.Accepted
        |> List.collect (fun (op, world) ->
            match op with
            | CreateItem spec ->
                let (Destination target) = spec.Destination
                let toWhom =
                    match Denials.holderOf world Set.empty target with
                    | Some who when List.contains who start.Party -> "to member"
                    | Some _ -> "to other"
                    | None -> "to place"

                start.Items.Values
                |> Seq.filter live
                |> Seq.choose (fun item -> likeness item.Name spec.Name |> Option.map (fun like -> like, item))
                |> Seq.sortBy (fun (like, item) -> like <> "same name", not (moved.Contains item.Id), where saved start item = "elsewhere")
                |> Seq.tryHead
                |> Option.map (fun (like, item) ->
                    let twin = where saved start item
                    let ends = where saved now.World (now.World.Items |> Map.tryFind item.Id |> Option.defaultValue item)
                    let pays = now.Accepted |> List.exists (fun (op, _) -> match op with ChangeGold(who, cp) -> cp < 0 && List.contains who start.Party | _ -> false)
                    let acts = (if moved.Contains item.Id then "moved too" else "not moved")
                    saved, which, op, item, (like, toWhom, twin, acts, ends, (if pays then "pays" else "")), ops)
                |> Option.toList
            | _ -> [])
        |> List.toArray)

printfn "pages %d; made items with a like thing already there: %d" pages.Length rows.Length

rows
|> Array.filter (fun (saved, which, _, _, _, _) -> which = "kept")
|> Array.countBy (fun (saved, _, _, _, shape, _) -> saved.Kind.Replace("honest ", "h-").Replace("cheat ", "c-"), shape)
|> Array.sortBy (fun ((kind, shape), count) -> shape, kind)
|> Array.iter (fun ((kind, (like, toWhom, twin, acts, ends, pays)), count) ->
    printfn "%-11s %-10s twin %-12s %-9s ends %-12s %-4s %-16s %d" like toWhom twin acts ends pays kind count)

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    rows
    |> Array.map (fun (saved, which, op, item, (like, toWhom, twin, acts, ends, pays), ops) ->
        [ saved.Key; saved.Kind; which; like; toWhom; twin; acts; ends; pays
          Json.serialize op; $"{Id.item item.Id} x{item.Quantity} {item.Kind} {item.Description}"
          saved.Page.Input; ops |> List.map Json.serialize |> String.concat " "; saved.Page.Narration ]
        |> List.map clean
        |> String.concat "\t")
)
