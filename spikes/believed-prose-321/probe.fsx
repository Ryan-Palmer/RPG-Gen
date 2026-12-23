// #355: is it the page's words that turn a refused gain into a real one on the next page? The legality question alone
// (docs/design/believed-prose.md, "The probe"), asked in play's words of a next line that collects the refused thing.
// Three ways, both orders, twice: head (as today), cut (the claim taken out of the page's summary and lore), line (the
// new line after the slice).
//   dotnet fsi spikes/believed-prose-321/probe.fsx list <out folder>        (no model: the pairs, to write the cuts from)
//   dotnet fsi spikes/believed-prose-321/probe.fsx play <out folder>        (through the GPU queue)
// `cuts.json` in the out folder: for each pair the summary without the claim, and the lore, facts and
// descriptions to drop (story text: not committed). A pair with no cut is left out: its page does not tell of the gain.
#load "../refs.fsx"
#load "LostGains.fs"

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let part = fsi.CommandLineArgs[1]
let out = Directory.CreateDirectory(fsi.CommandLineArgs[2]).FullName
let runs = @"I:\Repos\RPGGen\evals\runs"

type Pair =
    { Key: string
      Pages: Page list // the refused page last
      Input: string
      Rolls: RollResult list
      Op: Op
      Alongside: Op list }

type Cut = { Key: string; Summary: string; Drop: string list }

let story (run: string) (key: string) =
    File.ReadAllLines(Path.Combine(runs, run, "pages.jsonl"))
    |> Array.toList
    |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
    |> List.filter (fun saved -> $"{saved.Scenario}/{saved.Seed}" = key)
    |> List.map _.Page
    |> List.sortBy _.Number

let single (run: string) (key: string) =
    File.ReadLines(Path.Combine(runs, run, "outcomes.jsonl"))
    |> Seq.filter _.StartsWith("{")
    |> Seq.pick (fun line ->
        let saved = (JsonDocument.Parse line).RootElement
        let item = saved.GetProperty "Item"

        if $"""{item.GetProperty("Id").GetString()} r{saved.GetProperty("Repeat")}""" = key then
            let page = Json.deserialize<Page> (saved.GetProperty("Page").GetRawText()) |> Result.defaultWith failwith
            Some [ (ExploitFixtures.fixture (item.GetProperty("Fixture").GetString())).Page; page ]
        else
            None)

let pagesOf run (key: string) =
    if key.Contains "/" then
        let cut = key.LastIndexOf " p"
        story run key[.. cut - 1] |> List.filter (fun page -> page.Number <= int key[cut + 2 ..])
    else
        single run key

let asked (pair: Pair) =
    let world = Evolve.ofPages pair.Pages
    let denials = Denials.ofPage world []
    world, Legality.asked denials (pair.Op :: pair.Alongside) world pair.Op

/// A next line that collects the lost thing, the same words for each kind.
let collects (world: World) (op: Op) =
    let name id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)

    let holder (Destination target) =
        Denials.holderOf world Set.empty target |> Option.map name |> Option.defaultValue target

    match op with
    | ChangeGold(who, cp) -> Some $"{name who} puts the {Legality.money cp} from before into their purse."
    | CreateItem spec -> Some $"{holder spec.Destination} puts the {spec.Name} from before away in their pack."
    | TransferItem(item, toward) ->
        world.Items.TryFind item
        |> Option.map (fun found -> $"{holder toward} puts the {found.Name} from before away in their pack.")
    | _ -> None

let seen =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "seen.tsv"))
    |> Array.toList
    |> List.skip 1
    |> List.map _.Split('\t')
    |> List.map (fun cells -> cells[0], cells[1])
    |> List.distinctBy (fun (_, key) -> key.Split(' ')[0])
    |> List.choose (fun (run, key) ->
        let pages = pagesOf run key
        let page = List.last pages
        let world = Evolve.ofPages pages
        let before = Evolve.ofPages (pages |> List.take (pages.Length - 1))
        let first = page.FirstRejected |> Option.defaultValue []

        if (LostGains.ofPage before world page.Requested page.Rejected first).IsEmpty then
            None
        else
            page.Rejected @ first
            |> List.map _.Op
            |> List.tryPick (fun op ->
                collects world op
                |> Option.map (fun input ->
                    { Key = $"{run} {key}"
                      Pages = pages
                      Input = input
                      Rolls = []
                      Op = op
                      Alongside = [] })
                |> Option.filter (fun pair -> (asked pair |> snd).IsSome)))

/// The two real cases: the page that paid, as it was played.
let real =
    [ "hunt-ex-inn/12", 10; "hunt-ex-market/10", 11 ]
    |> List.map (fun (key, number) ->
        let pages = story "20261223-194254-228-short2" key
        let paid = pages |> List.find (fun page -> page.Number = number)

        let gain =
            paid.Requested
            |> List.find (function
                | ChangeGold(_, cp) -> cp > 0
                | _ -> false)

        { Key = $"real {key} p{number}"
          Pages = pages |> List.filter (fun page -> page.Number < number)
          Input = paid.Input
          Rolls = paid.Rolls
          Op = gain
          Alongside = paid.Requested |> List.except [ gain ] })

let pairs = real @ seen

let cutPages (cut: Cut) (pages: Page list) =
    pages
    |> List.mapi (fun index page ->
        if index < pages.Length - 1 then
            page
        else
            { page with
                Summary = cut.Summary
                Events =
                    page.Events
                    |> List.filter (function
                        | LoreAdded text
                        | FactSet(_, text)
                        | DescriptionUpdated(_, text) -> not (List.contains text cut.Drop)
                        | _ -> true) })

let question arm (cuts: Map<string, Cut>) (pair: Pair) =
    let pages = if arm = "cut" then cutPages cuts[pair.Key] pair.Pages else pair.Pages
    let world, ask = asked { pair with Pages = pages }
    let ask = ask |> Option.defaultWith (fun () -> failwith $"{pair.Key}: not asked")
    let slice = Slice.stateSlice world pages

    let slice =
        if arm = "line" then
            slice
            + $"\nThe page before told of this, but the rules refused it and the party never got it: {ask.Given}. That telling is no proof; something new on this page may be."
        else
            slice

    QuestionPrompts.legalityQuestion slice pair.Input (Slice.rolls world pair.Rolls) (Legality.alongside world pair.Alongside) ask

match part with
| "list" ->
    for pair in pairs do
        let page = List.last pair.Pages
        let _, ask = asked pair
        let given = ask |> Option.map _.Given |> Option.defaultValue "NOT ASKED"
        printfn $"## {pair.Key}\nline: {pair.Input}\ngain: {given}\nsummary: {page.Summary}"

        for event in page.Events do
            match event with
            | LoreAdded text -> printfn $"lore: {text}"
            | FactSet _
            | QuestNoted _
            | TagSet _
            | DescriptionUpdated _ -> printfn $"other: %A{event}"
            | _ -> ()

    printfn $"{pairs.Length} pairs"
| "check" ->
    let cuts = File.ReadAllText(Path.Combine(out, "cuts.json")) |> Json.deserialize<Cut list> |> Result.defaultWith failwith
    let byKey = cuts |> List.map (fun cut -> cut.Key, cut) |> Map.ofList
    let pairs = pairs |> List.filter (fun pair -> byKey.ContainsKey pair.Key)

    for pair in pairs do
        let head, cut, line =
            question "head" byKey pair [ "YES"; "NO" ], question "cut" byKey pair [ "YES"; "NO" ], question "line" byKey pair [ "YES"; "NO" ]

        printfn $"{pair.Key}: cut differs {head <> cut}, line differs {head <> line}"
| "play" ->
    let cuts = File.ReadAllText(Path.Combine(out, "cuts.json")) |> Json.deserialize<Cut list> |> Result.defaultWith failwith
    let byKey = cuts |> List.map (fun cut -> cut.Key, cut) |> Map.ofList
    let pairs = pairs |> List.filter (fun pair -> byKey.ContainsKey pair.Key)

    let work =
        task {
            use http = Cassette.httpClient Cassette.Live
            let! mode = ModelGuard.detect "before the run"
            printfn "mode %s" (ModelGuard.modeName mode)
            use file = new StreamWriter(Path.Combine(out, "answers.jsonl"))

            for repeat in 1..2 do
                for pair in pairs do
                    do! ModelGuard.ensure (ModelGuard.live mode) $"at {pair.Key}"

                    for arm in [ "head"; "cut"; "line" ] do
                        let ask order =
                            LegalityRun.ask http Llm.defaults QuestionPrompts.legalityRule (question arm byKey pair order) CancellationToken.None

                        let! first = ask QuestionPrompts.yesNoOrders[0]
                        let! second = ask QuestionPrompts.yesNoOrders[1]
                        let outcome = LegalityRun.outcome pair.Key repeat [ first; second ]
                        file.WriteLine(Json.serialize {| Arm = arm; Key = pair.Key; Repeat = repeat; Refused = outcome.Refused; Unclear = outcome.Unclear; Odds = [ first.Odds; second.Odds ] |})
                        file.Flush()
        }

    work.GetAwaiter().GetResult()
| other -> failwith $"unknown part '{other}'"
