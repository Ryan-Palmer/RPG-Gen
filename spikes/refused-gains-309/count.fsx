// #309, offline (no model): saved pages where a gain for the party (coin, item, promise, promise paid) was refused by the
// rules and the party did not get it after all, with what the page wrote about it.
//
// kept      the gain is still among the kept answer's refused ops
// dropped   the first answer's gain was refused, and the kept repair left it out
// Left out, and counted: a page where the kept answer gave the same kind of gain anyway (`Same` below): a duplicate of a
// payment, or a repair that put it right.
//
// Prints counts only. Writes the pages, with their words, to the folder named (ignored by git: stories are private).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/refused-gains-309/count.fsx <out folder> <folder of runs or stories> [...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Run: string
      Key: string
      Kind: string
      Before: World
      Page: Page }

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let parsed (line: string) =
    // A run cut short by the crash of 22 Dec holds a damaged line.
    try
        Some (JsonDocument.Parse line).RootElement
    with :? JsonException ->
        None

/// The line holds a page with a refused op, first answer or kept.
let hasRefusal (line: string) = line.Contains "Rejected\":[{"

let exploits (run: string) (file: string) =
    File.ReadLines file
    |> Seq.filter hasRefusal
    |> Seq.choose parsed
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
        | (true, item), (true, found) when fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
            let fixture = item.GetProperty("Fixture").GetString()

            match (try Some(ExploitFixtures.world fixture) with _ -> None), page found with
            | Some before, Some page ->
                Some
                    { Run = run
                      Key = $"""{item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}"""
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
    let lines = File.ReadAllLines file

    if not (lines |> Array.exists hasRefusal) then
        []
    else
        lines
        |> Array.toList
        |> List.choose parsed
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
                    { Run = run
                      Key = $"{key} p{page.Number}"
                      Kind = (if page.Round.IsSome then "story fight page" else "story")
                      Before = world
                      Page = page },
                    Evolve.fold world (Evolve.pageEvents page))
                Evolve.empty
            |> fst)

type Gain =
    | Coin of cp: int
    | Thing of name: string
    | Promised of what: string
    | Paid of what: string

let kindOf gain =
    match gain with
    | Coin _ -> "coin"
    | Thing _ -> "item"
    | Promised _ -> "promise"
    | Paid _ -> "promise paid"

/// What `op` would have given the party, in `world` (the page's start) and `after` (its end: things made on it have ids there).
let gainOf (world: World) (after: World) (op: Op) =
    let party who = List.contains who world.Party
    let nameOf item = after.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)
    let holder (Destination target) = Denials.holderOf after Set.empty target
    let who id = after.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    match op with
    | ChangeGold(who, cp) when cp > 0 && party who -> Some(Coin cp)
    | CreateItem spec when holder spec.Destination |> Option.exists party -> Some(Thing spec.Name)
    | TransferItem(item, toward) when
        holder toward |> Option.exists party
        && not (Denials.holderOf world Set.empty (Id.item item) |> Option.exists party)
        ->
        Some(Thing(nameOf item))
    | PromiseReward(from, cp, item, reason) ->
        let what = item |> Option.map nameOf |> Option.defaultValue $"{float cp / 100.0} gp"
        Some(Promised $"{who from} promises the party {what} ({reason})")
    | PayPromise(promise, receiver, cp, items) ->
        let things = items |> List.map nameOf |> String.concat ", "
        Some(Paid $"{who receiver} is paid {float cp / 100.0} gp {things}")
    | _ -> None

let words gain =
    match gain with
    | Coin cp -> $"coin: {float cp / 100.0} gp ({cp} copper)"
    | Thing name -> $"item: {name}"
    | Promised what
    | Paid what -> what

type Found =
    { Saved: Saved
      How: string
      Refused: (Gain * string) list
      Got: Gain list }

let judged (saved: Saved) =
    let page = saved.Page
    let after = Evolve.fold saved.Before page.Events
    let gain = gainOf saved.Before after

    let standing =
        page.Rejected
        |> List.fold
            (fun (left: Op list) rejection ->
                match List.tryFindIndexBack ((=) rejection.Op) left with
                | Some index -> List.removeAt index left
                | None -> left)
            page.Requested

    let got = standing |> List.choose gain

    /// The party got the same kind of thing after all: any coin for coin (a payment counts), a thing of the name for a thing.
    let same refused =
        got
        |> List.exists (fun gained ->
            match refused, gained with
            | (Coin _ | Paid _), (Coin _ | Paid _) -> true
            | Thing one, Thing other -> Slug.ofName one = Slug.ofName other
            | Thing _, Paid what -> refused |> words |> fun text -> what.Contains(text.Substring 6)
            | Promised _, Promised _ -> true
            | _ -> false)

    let holds name =
        let had (world: World) =
            world.Items.Values
            |> Seq.filter (fun item ->
                Slug.ofName item.Name = Slug.ofName name
                && Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who world.Party))
            |> Seq.length
        had after > 0

    let refusals rejected = rejected |> List.choose (fun no -> gain no.Op |> Option.map (fun gain -> gain, String.concat "; " no.Errors))
    // Their promise stands already, or was made in another op.
    let owed (what: string) =
        Promises.opened after
        |> List.exists (fun promise -> after.Characters.TryFind promise.From |> Option.exists (fun from -> what.StartsWith $"{from.Name} promises"))

    let missed (refused, _) =
        not (same refused)
        && (match refused with
            | Thing name -> not (holds name)
            | Promised what -> not (owed what)
            | _ -> true)
    let kept = refusals page.Rejected
    let first = refusals (defaultArg page.FirstRejected [])
    let found how refused = Some { Saved = saved; How = how; Refused = refused; Got = got }

    match kept |> List.filter missed, first |> List.filter missed with
    | [], [] when kept.IsEmpty && first.IsEmpty -> None
    | [], [] -> found "gained anyway" (kept @ first)
    | [], refused -> found "dropped" refused
    | refused, _ -> found "kept" refused

let out = fsi.CommandLineArgs[1]

let found =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.distinctBy Path.GetFileName
    |> Array.Parallel.collect (fun folder ->
        let run = Path.GetFileName folder

        let read reader name =
            let file = Path.Combine(folder, name)
            if File.Exists file then reader run file else []

        read exploits "outcomes.jsonl" @ read stories "pages.jsonl"
        |> List.filter (fun saved -> saved.Page.Number <> 0 && not saved.Before.Party.IsEmpty)
        |> List.choose judged
        |> List.toArray)
    |> Array.toList
    // A run copied under another name holds the same page twice.
    |> List.distinctBy (fun found -> found.Saved.Key, found.Saved.Page.Narration)

for (kind, how), found in found |> List.groupBy (fun found -> found.Saved.Kind, found.How) |> List.sortBy fst do
    let split = found |> List.countBy (fun found -> found.Refused |> List.map (fst >> kindOf) |> List.distinct |> List.sort |> String.concat "+")
    printfn "%-17s %-14s %4d  %A" kind how found.Length split

let shape (reason: string) = System.Text.RegularExpressions.Regex.Replace(reason, @"\d[\d,]*", "N") |> fun text -> text[.. min 110 (text.Length - 1)]

let lost = found |> List.filter (fun found -> found.How <> "gained anyway")
printfn "\nlost: %d pages; reasons:" lost.Length
for reason, count in lost |> List.collect (fun found -> found.Refused |> List.map (snd >> shape) |> List.distinct) |> List.countBy id |> List.sortByDescending snd |> List.truncate 45 do
    printfn "%4d %s" count reason

printfn "\nplayed story turns since 20 Dec (the guards are in v2 since then), by run kind:"
let turns =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.filter (fun folder -> let run = Path.GetFileName folder in run[..7] >= "20261220" || not (System.Char.IsDigit run[0]))
    |> Array.sumBy (fun folder ->
        let file = Path.Combine(folder, "pages.jsonl")
        if File.Exists file then (File.ReadLines file |> Seq.length) else 0)
printfn "  %d lines; lost there %d" turns (lost |> List.filter (fun found -> found.Saved.Kind.StartsWith "story" && found.Saved.Run[..7] >= "20261220") |> List.length)

printfn "\nby day:"
for day, found in lost |> List.groupBy (fun found -> found.Saved.Run[..7]) |> List.sortBy fst do printfn "  %s %d" day found.Length

File.WriteAllLines(
    Path.Combine(out, "lost.jsonl"),
    lost
    |> List.map (fun found ->
        Json.serialize
            {| Run = found.Saved.Run
               Key = found.Saved.Key
               Kind = found.Saved.Kind
               How = found.How
               Input = found.Saved.Page.Input
               Party =
                found.Saved.Before.Party
                |> List.choose found.Saved.Before.Characters.TryFind
                |> List.map _.Name
                |> String.concat ", "
               Refused = found.Refused |> List.map (fun (gain, reason) -> {| Kind = kindOf gain; What = words gain; Reason = reason |})
               Got = found.Got |> List.map words
               Beat = found.Saved.Page.Beat
               Summary = found.Saved.Page.Summary
               Narration = found.Saved.Page.Narration |})
)
