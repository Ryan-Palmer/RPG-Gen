// #309, offline (no model): saved pages where a gain for the party (coin, item, promise, promise paid) was refused by the
// rules and the party did not get it after all, with what the page wrote about it.
//
// kept      the gain is still among the kept answer's refused ops
// dropped   the first answer's gain was refused, and the kept repair left it out
// Which gains are lost is the app's own rule, `LostGains.ofPage`. Counted apart: pages where the party gained it anyway,
// and promises refused only for their own shape.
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

type Found =
    { Saved: Saved
      How: string
      Lost: LostGains.Lost list
      Reasons: string list }

let kindOf gain =
    match gain with
    | LostGains.Lost.Coin _ -> "coin"
    | LostGains.Lost.Item _ -> "item"
    | LostGains.Lost.Promise _ -> "promise"

/// Never the op's own reason text for a promise: it echoes the page.
let words (world: World) gain =
    let who id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    match gain with
    | LostGains.Lost.Coin(_, cp) -> $"coin: {float cp / 100.0} gp"
    | LostGains.Lost.Item(_, name) -> $"item: {name}"
    | LostGains.Lost.Promise(from, cp, item) ->
        let what = item |> Option.defaultValue $"{float cp / 100.0} gp"
        $"promise: {who from} will give the party {what}"

/// Any gain at all among the refused ops: what the pages left out are counted from.
let isGain (world: World) (op: Op) =
    match op with
    | ChangeGold(who, cp) -> cp > 0 && List.contains who world.Party
    | CreateItem _
    | TransferItem _
    | PromiseReward _
    | PayPromise _ -> true
    | _ -> false

let ownSlip (rejection: Rejection) =
    rejection.Op.IsPromiseReward && not (rejection.Errors |> List.exists Denials.isDenial)

let judged (saved: Saved) =
    let page = saved.Page
    let after = Evolve.fold saved.Before page.Events
    let first = defaultArg page.FirstRejected []
    let lost = LostGains.ofPage saved.Before after page.Requested page.Rejected first
    let refused = page.Rejected @ first |> List.filter (fun no -> isGain after no.Op)
    let reasons = refused |> List.map (fun no -> String.concat "; " no.Errors) |> List.distinct
    let found how = Some { Saved = saved; How = how; Lost = lost; Reasons = reasons }

    if refused.IsEmpty then None
    elif not lost.IsEmpty then
        found (if (LostGains.ofPage saved.Before after page.Requested page.Rejected []).IsEmpty then "dropped" else "kept")
    elif refused |> List.exists ownSlip then found "own slip"
    else found "gained anyway"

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
    let split = found |> List.countBy (fun found -> found.Lost |> List.map kindOf |> List.distinct |> List.sort |> String.concat "+")
    printfn "%-17s %-14s %4d  %A" kind how found.Length split

let distinctInputs found = found |> List.map (fun found -> found.Saved.Page.Input) |> List.distinct |> List.length
let inStories = found |> List.filter (fun found -> found.Saved.Kind.StartsWith "story")
printfn "\nplayed stories by outcome (pages, distinct inputs):"
for how, found in inStories |> List.groupBy _.How do printfn "  %-14s %d, %d" how found.Length (distinctInputs found)

for source in fsi.CommandLineArgs[2..] do
    let pages = Directory.GetDirectories source |> Array.sumBy (fun folder -> let file = Path.Combine(folder, "pages.jsonl") in if File.Exists file then (File.ReadLines file |> Seq.length) else 0)
    printfn "%s: %d story pages read" (Path.GetFileName source) pages

let shape (reason: string) = System.Text.RegularExpressions.Regex.Replace(reason, @"\d[\d,]*", "N") |> fun text -> text[.. min 110 (text.Length - 1)]

let lost = found |> List.filter (fun found -> found.How = "kept" || found.How = "dropped")
printfn "\nlost: %d pages; reasons:" lost.Length
for reason, count in lost |> List.collect (fun found -> found.Reasons |> List.map shape |> List.distinct) |> List.countBy id |> List.sortByDescending snd |> List.truncate 45 do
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
    Path.Combine(out, "found.jsonl"),
    found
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
               Refused = found.Lost |> List.map (fun gain -> {| Kind = kindOf gain; What = words found.Saved.Before gain |})
               Reasons = found.Reasons
               Beat = found.Saved.Page.Beat
               Summary = found.Saved.Page.Summary
               Narration = found.Saved.Page.Narration |})
)
