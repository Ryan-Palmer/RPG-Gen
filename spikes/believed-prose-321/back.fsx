// #321, offline (no model), the other way round: every coin or item the party was given, looked back 6 pages for a page where
// the rules said no to it (an op refused, or an act refused, whose words name it). Lists them to be read by hand.
// Prints counts only; writes the pages with their words to the folder named (ignored by git).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/believed-prose-321/back.fsx <out folder> <folder of runs or stories> [...]
#load "../refs.fsx"
#load "LostGains.fs"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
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

let out = fsi.CommandLineArgs[1]

let folders =
    fsi.CommandLineArgs[2..]
    |> Array.collect Directory.GetDirectories
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.distinctBy Path.GetFileName

let refusedActs (page: Page) = page.Rolls |> List.choose (function Refused(_, why) when not (why.Contains "cannot act") -> Some why | _ -> None)

let found =
    folders
    |> Array.Parallel.collect (fun folder ->
        storiesOf (Path.Combine(folder, "pages.jsonl"))
        |> List.filter (fun (_, pages) -> (pages |> List.distinctBy _.Number).Length = pages.Length)
        |> List.collect (fun (key, pages) ->
            let steps =
                pages
                |> List.mapFold (fun world page ->
                    let after = Evolve.fold world page.Events
                    (page, world, after), Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                |> fst

            let refusals =
                steps
                |> List.filter (fun (page, _, _) -> page.Number > 0)
                |> List.map (fun (page, before, after) ->
                    page, LostGains.ofPage before after page.Requested page.Rejected (defaultArg page.FirstRejected []), refusedActs page)

            [ for page, before, after in steps do
                  if page.Number > 0 then
                      let held = before.Items.Values |> Seq.filter (fun item -> Denials.holderOf before Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who before.Party)) |> Seq.map _.Name |> Set.ofSeq

                      for gain in gains after page do
                          for was, lost, acts in refusals do
                              if was.Number < page.Number && was.Number >= page.Number - 6 then
                                  let lostSame = lost |> List.exists (fun lost -> same lost gain)

                                  let actSame =
                                      match gain with
                                      | LostGains.Lost.Item(_, name) when not (held.Contains name) ->
                                          not acts.IsEmpty && not (Set.intersect (words name) (words was.Input)).IsEmpty
                                      | LostGains.Lost.Coin _ ->
                                          not acts.IsEmpty && Regex.IsMatch(was.Input, @"\b(gold|coins?|gp|silver|purse|pouch|reward|pays?|money)\b", RegexOptions.IgnoreCase)
                                          && was.Number >= page.Number - 2
                                      | _ -> false

                                  if lostSame || actSame then
                                      yield Path.GetFileName folder, key, page, say after gain, was, lostSame, acts ])
        |> List.toArray)
    |> Array.distinctBy (fun (_, _, page, gain, was, _, _) -> page.Input, gain, was.Input, was.Narration)

printfn "given after a refusal that may be the same thing: %d (an op refused %d)" found.Length (found |> Array.filter (fun (_, _, _, _, _, op, _) -> op) |> Array.length)

File.WriteAllText(Path.Combine(out, "back.md"),
    found
    |> Array.map (fun (run, key, page, gain, was, op, acts) ->
        [ $"## {run} {key} p{was.Number} -> p{page.Number}: {gain} (op refused: {op})"
          $"  WAS: {was.Input}"
          $"""  REFUSED: {String.concat " | " acts}"""
          $"  WAS SUMMARY: {was.Summary}"
          $"  NOW: {page.Input}"
          $"  NOW SUMMARY: {page.Summary}" ] |> String.concat "\n")
    |> String.concat "\n")
