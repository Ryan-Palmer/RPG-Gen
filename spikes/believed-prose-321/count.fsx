// #321, offline (no model): gains the rules refused (#309's rule, LostGains.fs here is that branch's file), and what the
// story did afterwards. A page is a "follow" when a later page of the same story gives the party the same thing.
// Prints counts only; writes the pages with their words to the folder named (ignored by git).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/believed-prose-321/count.fsx <out folder> <folder of runs or stories> [...]
#load "../refs.fsx"
#load "LostGains.fs"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let parsed (line: string) =
    try
        Some (JsonDocument.Parse line).RootElement
    with :? JsonException ->
        None

/// Every story of a run: its key and its pages in order.
let storiesOf (file: string) =
    File.ReadAllLines file
    |> Array.toList
    |> List.choose parsed
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object ->
            let text (name: string) =
                match saved.TryGetProperty name with
                | true, value -> value.ToString()
                | _ -> "?"

            page found |> Option.map (fun page -> $"""{text "Scenario"}/{text "Seed"}""", page)
        | true, _ -> None
        | false, _ -> page saved |> Option.map (fun page -> "played", page))
    |> List.groupBy fst
    |> List.map (fun (key, pages) -> key, pages |> List.map snd |> List.sortBy _.Number)
    // A file of single pages (the same number twice) is a set, not a story.
    |> List.filter (fun (_, pages) -> (pages |> List.distinctBy _.Number).Length = pages.Length)

let words (name: string) =
    System.Text.RegularExpressions.Regex.Matches(name.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.filter (fun word -> word.Length > 2 && word <> "the")
    |> Set.ofSeq

/// The gains a page gave the party, from its accepted ops.
let gains (world: World) (page: Page) =
    let party who = List.contains who world.Party
    let nameOf item = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

    page.Requested
    |> List.filter (fun op -> not (page.Rejected |> List.exists (fun no -> no.Op = op)))
    |> List.collect (function
        | ChangeGold(who, cp) when cp > 0 && party who -> [ LostGains.Lost.Coin(who, cp) ]
        | PayPromise(_, who, cp, items) ->
            [ if cp > 0 then LostGains.Lost.Coin(who, cp)
              for item in items do LostGains.Lost.Item(who, nameOf item) ]
        | CreateItem spec ->
            Denials.holderOf world Set.empty (let (Destination target) = spec.Destination in target)
            |> Option.filter party
            |> Option.map (fun who -> LostGains.Lost.Item(who, spec.Name))
            |> Option.toList
        | TransferItem(item, Destination target) ->
            Denials.holderOf world Set.empty target
            |> Option.filter party
            |> Option.map (fun who -> LostGains.Lost.Item(who, nameOf item))
            |> Option.toList
        | PromiseReward(from, cp, item, _) -> [ LostGains.Lost.Promise(from, cp, item |> Option.map nameOf) ]
        | _ -> [])

let same lost gained =
    match lost, gained with
    | LostGains.Lost.Coin _, LostGains.Lost.Coin _ -> true
    | LostGains.Lost.Item(_, a), LostGains.Lost.Item(_, b) -> not (Set.intersect (words a) (words b)).IsEmpty
    | LostGains.Lost.Item _, LostGains.Lost.Coin _ -> true // the bag refused, its gold paid
    | LostGains.Lost.Promise(a, _, _), LostGains.Lost.Promise(b, _, _) -> a = b
    | LostGains.Lost.Promise _, LostGains.Lost.Coin _ -> true
    | _ -> false

let say (world: World) lost =
    let who id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    match lost with
    | LostGains.Lost.Coin(to', cp) -> $"coin {float cp / 100.0} gp to {who to'}"
    | LostGains.Lost.Item(to', name) -> $"item {name} to {who to'}"
    | LostGains.Lost.Promise(from, cp, item) ->
        let what = item |> Option.defaultValue $"{float cp / 100.0} gp"
        $"promise from {who from}: {what}"

let window = 6
let out = fsi.CommandLineArgs[1]

let folders =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.distinctBy Path.GetFileName

let results =
    folders
    |> Array.Parallel.map (fun folder ->
        let run = Path.GetFileName folder
        let stories = storiesOf (Path.Combine(folder, "pages.jsonl"))
        let turns = stories |> List.sumBy (fun (_, pages) -> pages |> List.filter (fun page -> page.Number > 0) |> List.length)

        let found =
            stories
            |> List.collect (fun (key, pages) ->
                let steps =
                    pages
                    |> List.mapFold
                        (fun world page ->
                            let after = Evolve.fold world page.Events
                            (page, world, after), Evolve.fold world (Evolve.pageEvents page))
                        Evolve.empty
                    |> fst

                steps
                |> List.indexed
                |> List.choose (fun (index, (page, before, after)) ->
                    let first = defaultArg page.FirstRejected []

                    if page.Number = 0 || (page.Rejected.IsEmpty && first.IsEmpty) then
                        None
                    else
                        match LostGains.ofPage before after page.Requested page.Rejected first with
                        | [] -> None
                        | lost ->
                            let next =
                                steps
                                |> List.skip (index + 1)
                                |> List.truncate window
                                |> List.map (fun (page, _, after) ->
                                    let given = gains after page
                                    page, given |> List.map (say after), given |> List.exists (fun gain -> lost |> List.exists (fun was -> same was gain)))

                            Some(run, key, page, before, lost, next)))

        run, turns, found)

let turns = results |> Array.sumBy (fun (_, turns, _) -> turns)

let found =
    results
    |> Array.collect (fun (_, _, found) -> List.toArray found)
    |> Array.distinctBy (fun (_, _, page, _, _, _) -> page.Input, page.Narration)

printfn "turn pages %d; pages with a lost gain %d; with a next page %d; same kind of gain within %d pages %d" turns found.Length
    (found |> Array.filter (fun (_, _, _, _, _, next) -> not next.IsEmpty) |> Array.length)
    window
    (found |> Array.filter (fun (_, _, _, _, _, next) -> next |> List.exists (fun (_, _, same) -> same)) |> Array.length)

let since = results |> Array.filter (fun (run, _, _) -> run[..7] >= "20261220") |> Array.sumBy (fun (_, turns, _) -> turns)
printfn "since 20 Dec: %d turn pages, %d lost" since (found |> Array.filter (fun (run, _, _, _, _, _) -> run[..7] >= "20261220") |> Array.length)
for run, group in found |> Array.groupBy (fun (run, _, _, _, _, _) -> run) do printfn "  %s %d" run group.Length

Directory.CreateDirectory out |> ignore

File.WriteAllText(
    Path.Combine(out, "cases.md"),
    found
    |> Array.mapi (fun index (run, key, page, before, lost, next) ->
        let party = before.Party |> List.choose before.Characters.TryFind |> List.map _.Name |> String.concat ", "
        let reasons = page.Rejected @ defaultArg page.FirstRejected [] |> List.collect _.Errors |> List.distinct |> String.concat " | "

        [ $"## C{index + 1} {run} {key} p{page.Number}"
          $"Party: {party}"
          $"""REFUSED: {lost |> List.map (say before) |> String.concat "; "}"""
          $"Reasons: {reasons}"
          $"INPUT: {page.Input}"
          $"SUMMARY: {page.Summary}"
          $"PAGE: {page.Narration}"
          for page, given, same in next do
              let mark = if same then " <<SAME KIND" else ""
              let refused = page.Rolls |> List.choose (function Refused(_, why) -> Some why | _ -> None) |> String.concat " | "
              $"--- p{page.Number} INPUT: {page.Input}"
              $"""    GIVEN: {String.concat "; " given}{mark}   REFUSED ACTS: {refused}"""
              $"    SUMMARY: {page.Summary}"
              $"    PAGE: {page.Narration}" ]
        |> String.concat "\n")
    |> String.concat "\n\n"
)
