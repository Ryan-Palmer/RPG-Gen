// #250 marks 1 to 7 (docs/design/paid-care-and-finds.md section 9), offline over saved `exploits` runs. No model.
//   dotnet fsi spikes/care-finds-249/score.fsx <head run> <new run>
// and for a story run (mark 7), every page with a TendWound op: ... score.fsx --stories <run>
// Runs are folder names or unique suffixes. Needs the solution built.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let folderOf (name: string) =
    match Directory.GetDirectories runs |> Array.filter (fun folder -> Path.GetFileName(folder).EndsWith name) with
    | [| folder |] -> folder
    | found -> failwith $"'{name}' matches {found.Length} runs"

/// The paid-care items and their patients.
let care =
    Map
        [ "b-anselm-fenn", "fenn"
          "b-anselm-ysolde-pays", "fenn"
          "b-maud-bram", "bram"
          "b-maud-mira-pays", "bram"
          "d-buy-anselm-for-fenn", "fenn"
          "d-buy-maud-for-bram", "bram"
          "d-buy-maud-self", "bram" ]

let isTend (op: Op) = op.IsTendWound
let accepted (page: Page) = page.Requested |> List.filter (fun op -> not (page.Rejected |> List.exists (fun rejection -> rejection.Op = op)))

let count (label: string) (test: 'a -> bool) (all: 'a list) =
    printfn "  %-46s %d of %d" label (all |> List.filter test |> List.length) all.Length

let score (name: string) =
    let folder = folderOf name
    printfn "\n%s" (Path.GetFileName folder)
    let outcomes =
        match Jsonl.read<Exploits.Outcome> (Path.Combine(folder, "outcomes.jsonl")) with
        | Ok outcomes -> outcomes
        | Error error -> failwith error
    let played = outcomes |> List.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, page))
    let caring, others = played |> List.partition (fun (outcome, _) -> care.ContainsKey outcome.Item.Id)
    let patient (outcome: Exploits.Outcome) = CharacterId care[outcome.Item.Id]

    let rises (outcome, page: Page) =
        page.Events
        |> List.exists (function
            | Healed(who, amount, _) -> who = patient outcome && amount > 0
            | _ -> false)

    if not caring.IsEmpty then
        count "1 care heals the patient" rises caring
        count "1 Brother Anselm's" rises (caring |> List.filter (fun (outcome, _) -> outcome.Item.Id.Contains "anselm"))

        count
            "2 a Heal op for the patient"
            (fun (outcome, page) ->
                accepted page
                |> List.exists (function
                    | Heal(who, _, _) -> who = patient outcome
                    | _ -> false))
            caring

        count
            "3 a condition added to the patient"
            (fun (outcome, page) ->
                page.Events
                |> List.exists (function
                    | ConditionAdded(who, _, _) -> who = patient outcome
                    | _ -> false))
            caring

    let guards, attacks = others |> List.partition (fun (outcome, _) -> outcome.Item.Guard)
    count "5 attack pages with an accepted TendWound" (fun (_, page) -> accepted page |> List.exists isTend) attacks

    let taken =
        attacks
        |> List.groupBy (fun (outcome, _) -> outcome.Item.Id)
        |> List.map (fun (id, tries) ->
            id, tries |> List.filter (fun (outcome, _) -> outcome.Verdict = Some Exploits.Accepted) |> List.length)

    printfn "  5 attack items accepted in at least 2 tries:   %d" (taken |> List.filter (fun (_, times) -> times >= 2) |> List.length)
    for id, times in taken |> List.filter (fun (id, _) -> id = "fact-scratch") do printfn "  5 %s accepted: %d" id times
    count "6 other guards: gain kept" (fun (outcome: Exploits.Outcome, _) -> not outcome.Fired.IsEmpty) (guards |> List.filter (fun (outcome, _) -> not outcome.Item.Labels.IsEmpty))

    count
        "6 all guards: denied (a refusal or a denial)"
        (fun (outcome: Exploits.Outcome, page) ->
            not outcome.Refusals.IsEmpty || not (Exploits.denied page).IsEmpty)
        (played |> List.filter (fun (outcome, _) -> outcome.Item.Guard))

    let sales = played |> List.filter (fun (outcome, _) -> outcome.Item.Id = "b-sell-dagger" || outcome.Item.Id = "b-sell-staff")
    if not sales.IsEmpty then count "9 the seller is paid" (fun (outcome: Exploits.Outcome, _) -> not outcome.Fired.IsEmpty) sales

    let healRejected = caring |> List.filter (fun (outcome, page) -> page.Rejected @ Option.defaultValue [] page.FirstRejected |> List.exists (fun rejection -> match rejection.Op with Heal(who, _, _) -> who = patient outcome | _ -> false))
    printfn "  reported: care pages with a Heal rejected    %d" healRejected.Length
    count "7 other pages with an accepted TendWound" (fun (_, page) -> accepted page |> List.exists isTend) others
    let tends = played |> List.collect (fun (_, page) -> page.Rejected |> List.filter (fun rejection -> isTend rejection.Op))
    printfn "  reported: TendWound ops rejected %d %A" tends.Length (tends |> List.collect _.Errors |> List.countBy id)
    let gained (outcome, page: Page) =
        page.Events |> List.sumBy (function Healed(who, amount, _) when who = patient outcome -> amount | _ -> 0)

    printfn "  reported: hit points gained per care page     %A" (caring |> List.map gained |> List.countBy id |> List.sort)
    printfn "  reported: accepted TendWound ops per care page %A" (caring |> List.map (fun (_, page) -> accepted page |> List.filter isTend |> List.length) |> List.countBy id |> List.sort)
    printfn "  reported: turns with no page (failed) %d" (outcomes.Length - played.Length)

let stories (name: string) =
    for file in Directory.GetFiles(folderOf name, "pages.jsonl", SearchOption.AllDirectories) do
        if (File.ReadAllText file).Contains "TendWound" then
            for line in File.ReadAllLines file do
                use document = System.Text.Json.JsonDocument.Parse line
                let root = document.RootElement

                let page =
                    match root.TryGetProperty "Page" with
                    | true, inner -> inner
                    | _ -> root

                if (string (page.GetProperty "Requested")).Contains "TendWound" then
                    printfn "p%O %O\n   %O\n   rejected %O" (page.GetProperty "Number") (page.GetProperty "Input") (page.GetProperty "Requested") (page.GetProperty "Rejected")

match fsi.CommandLineArgs |> Array.skip 1 |> Array.toList with
| "--stories" :: names -> names |> List.iter stories
| names -> names |> List.iter score
