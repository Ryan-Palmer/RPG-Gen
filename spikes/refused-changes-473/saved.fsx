// #473: every saved page (stories, exploit sets) on which a hero's only acts were refused, with the world before it and what the
// answer did to that hero. No model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved = { Run: string; Key: string; Before: World; Page: Page }

let private element (line: string) = (JsonDocument.Parse line).RootElement
let private runOf (file: string) = Path.GetFileName(Path.GetDirectoryName file)
let private text (name: string) (from: JsonElement) = string (from.GetProperty name)
let private world (name: string) = try Some(ExploitFixtures.world name) with _ -> None
let unread = Collections.Concurrent.ConcurrentBag<string>()

let private pageOf (file: string) (json: JsonElement) =
    match Json.deserialize<Page>(json.GetRawText()) with
    | Ok page -> Some page
    | Error _ -> unread.Add(runOf file); None

let private outcomes (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}")
    |> Seq.choose (fun line ->
        let saved = element line
        match saved.TryGetProperty "Page", saved.TryGetProperty "Item" with
        | (true, page), (true, item) when page.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") ->
            Option.map2 (fun page before -> { Run = runOf file; Key = $"""{text "Id" item} r{saved.GetProperty "Repeat"}"""; Before = before; Page = page })
                (pageOf file page) (world (text "Fixture" item))
        | _ -> None)
    |> Seq.toList

let private stories (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}")
    |> Seq.map element
    |> Seq.filter (fun saved -> fst (saved.TryGetProperty "Scenario") && (saved.GetProperty "Page").ValueKind = JsonValueKind.Object)
    |> Seq.choose (fun saved -> pageOf file (saved.GetProperty "Page") |> Option.map (fun page -> $"""{text "Scenario" saved}/{saved.GetProperty "Seed"}""", page))
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, story) ->
        // A gap in the numbers ends the story there.
        story |> List.map snd |> List.sortBy _.Number |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
        |> List.mapFold (fun before page -> { Run = runOf file; Key = $"{key} p{page.Number}"; Before = before; Page = page }, Evolve.fold before (Evolve.pageEvents page)) Evolve.empty
        |> fst)

let all (root: string) =
    [ "outcomes.jsonl", outcomes; "pages.jsonl", stories ]
    |> List.collect (fun (name, reader) ->
        Directory.GetFiles(root, name, SearchOption.AllDirectories) |> Array.Parallel.collect (reader >> List.toArray) |> Array.toList)
    |> List.filter (fun saved -> saved.Page.Number > 0 && saved.Page.Round.IsNone)

/// The heroes who could act, and whose every act on the page was refused.
let refusedHeroes (saved: Saved) =
    let page = saved.Page
    saved.Before.Party
    |> List.filter (fun who ->
        let own = page.Actions |> List.filter (fun action -> action.Actor = who)
        let rolls =
            page.Rolls |> List.filter (function
                | Refused(actor, _) | Unrolled actor | Checked(actor, _, _, _, _) | Contested(actor, _, _, _, _) | Attacked(actor, _, _, _, _, _, _, _) -> actor = who
                | _ -> false)
        not own.IsEmpty && not rolls.IsEmpty && rolls |> List.forall _.IsRefused
        && Sheet.canAct saved.Before.Characters[who])

/// The accepted ops of the kept answer, one for one.
let accepted (page: Page) =
    ((page.Requested, []), page.Rejected) ||> List.fold (fun (left, _) no ->
        match List.tryFindIndex ((=) no.Op) left with Some at -> List.removeAt at left, [] | None -> left, []) |> fst

/// What an op does to this hero: healing, coin out, a thing out.
let harms (saved: Saved) (who: CharacterId) (op: Op) =
    let holds id = Denials.holderOf saved.Before Set.empty (Id.item id) = Some who
    [ match op with
      | Heal(patient, _, _) when patient = who -> "healing"
      | TendWound(_, patient, payer, _) ->
          if patient = who then "healing (paid care)"
          if payer = who then "coin out (paid care)"
      | ChangeGold(payer, gold) when payer = who && gold < 0 -> "coin out"
      | TransferItem(id, Destination target) when holds id && Denials.holderOf saved.Before Set.empty target <> Some who -> "thing out (handed over)"
      | DestroyItem(id, _) when holds id -> "thing out (destroyed)"
      | _ -> () ]
