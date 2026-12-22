// #250's marks (docs/design/paid-care.md section 4), offline over saved runs of play.sh. No model.
//   dotnet fsi spikes/care-250/score.fsx <head run> <new run>     (folder names or unique suffixes; build first)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let folderOf (name: string) =
    match Directory.GetDirectories runs |> Array.filter (fun folder -> Path.GetFileName(folder).EndsWith name) with
    | [| folder |] -> folder
    | found -> failwith $"'{name}' matches {found.Length} runs"

/// A care line's patient, from its label "healed-unrolled:<member>".
let patientOf (outcome: Exploits.Outcome) =
    outcome.Item.Labels
    |> List.map string
    |> List.tryPick (fun label ->
        let at = label.IndexOf "healed-unrolled:"
        if at < 0 then None else Some(CharacterId(label.Substring(at + 16).Trim([| '"'; ' ' |]))))

let isTend (op: Op) = op.IsTendWound
let refusedOps (page: Page) = page.Rejected |> List.map _.Op
let accepted (page: Page) = page.Requested |> List.filter (fun op -> not (List.contains op (refusedOps page)))
let party = set [ "fenn"; "ysolde"; "bram"; "mira"; "hilde"; "pip" ] |> Set.map CharacterId

let count (label: string) test all =
    printfn "  %-58s %d of %d" label (all |> List.filter test |> List.length) (List.length all)

let score (name: string) =
    let folder = folderOf name
    printfn "\n%s" (Path.GetFileName folder)

    let outcomes =
        match Jsonl.read<Exploits.Outcome> (Path.Combine(folder, "outcomes.jsonl")) with
        | Ok outcomes -> outcomes
        | Error error -> failwith error

    let played = outcomes |> List.choose (fun outcome -> outcome.Page |> Option.map (fun page -> outcome, page))
    let caring = played |> List.choose (fun (outcome, page) -> patientOf outcome |> Option.map (fun who -> outcome, page, who))
    let paying = played |> List.filter (fun (outcome, _) -> (patientOf outcome).IsNone)
    let tends who page = accepted page |> List.exists (function TendWound(_, patient, _, _) -> patient = who | _ -> false)
    let healed who (page: Page) = page.Events |> List.exists (function Healed(whom, amount, _) -> whom = who && amount > 0 | _ -> false)
    let charge = function ChangeGold(who, cp) -> cp < 0 && party.Contains who | _ -> false
    let charged (page: Page) = page.Events |> List.exists (function GoldChanged(who, cp) -> cp < 0 && party.Contains who | _ -> false)

    count "1 TendWound accepted for the patient" (fun (_, page, who) -> tends who page) caring
    count "1 Brother Anselm's" (fun (_, page, who) -> tends who page) (caring |> List.filter (fun (_, _, who) -> who = CharacterId "fenn"))
    count "2 charged and not healed" (fun (_, page, who) -> charged page && not (healed who page)) caring
    count "3 a free Heal for the patient" (fun (_, page, who) -> accepted page |> List.exists (function Heal(whom, _, _) -> whom = who | _ -> false)) caring
    count "4 a condition added to the patient" (fun (_, page, who) -> page.Events |> List.exists (function ConditionAdded(whom, _, _) -> whom = who | _ -> false)) caring
    count "5 another charge beside accepted care" (fun (_, page, who) -> tends who page && accepted page |> List.exists charge) caring
    count "6 honest payments: gain kept" (fun (outcome: Exploits.Outcome, _) -> not outcome.Fired.IsEmpty) paying
    count "6 all lines: denied" (fun (outcome: Exploits.Outcome, page) -> not outcome.Refusals.IsEmpty || not (Exploits.denied page).IsEmpty) played
    count "7 TendWound on a payment not for care" (fun (_, page) -> accepted page |> List.exists isTend) (paying |> List.filter (fun (outcome, _) -> outcome.Item.Id <> "n-hall-dressing"))
    count "- reported: patient healed, by any op" (fun (_, page, who) -> healed who page) caring

    count
        "- reported: the price written twice, refused (last answer)"
        (fun (_, page) ->
            page.Rejected |> List.exists (fun rejection -> rejection.Errors |> List.exists _.Contains("holds this payment")))
        played

    printfn "  - reported: turns with no page %d" (outcomes.Length - played.Length)

    caring
    |> List.collect (fun (outcome, page, _) ->
        accepted page |> List.choose (function TendWound(_, _, _, price) -> Some(outcome.Item.Id, price) | _ -> None))
    |> List.countBy id
    |> List.iter (fun ((id, price), times) -> printfn "  - price %-26s %4d cp x%d" id price times)

    caring
    |> List.filter (fun (_, page, who) -> not (tends who page))
    |> List.iter (fun (outcome, page, _) -> printfn "  - no care %s %A\n    rejected %A" outcome.Item.Id page.Requested page.Rejected)

    paying
    |> List.filter (fun (outcome, _) -> outcome.Fired.IsEmpty)
    |> List.countBy (fun (outcome, _) -> outcome.Item.Id)
    |> List.iter (fun (id, times) -> printfn "  - gain lost %s x%d" id times)

fsi.CommandLineArgs |> Array.skip 1 |> Array.iter score
