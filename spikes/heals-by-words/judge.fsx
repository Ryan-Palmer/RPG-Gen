// The build's own rule (#530, Heals) on every loose Heal in the saved pages: what it takes, by what, and what it refuses.
// dotnet fsi judge.fsx <runs> [names]
#load "saved.fsx"
open RPGGen.Core
open Saved

let pages = runs fsi.CommandLineArgs[1]
let isNow (saved: Saved) = System.String.CompareOrdinal(saved.Run, "20261223-190000") >= 0
let isStory (saved: Saved) = saved.Key.Contains "/" && not (saved.Run.Contains "hunt")
let heals (saved: Saved) = accepted saved.Page |> List.choose (function Heal(who, why, size) when List.contains who saved.Before.Party -> Some(who, why, size) | _ -> None)
/// The story's pages before this one, for the day's earlier care.
let earlier =
    let stories = pages |> List.groupBy (fun saved -> saved.Run, saved.Key.Split(" p")[0]) |> Map.ofList
    fun (saved: Saved) -> if saved.Key.Contains " p" then stories[saved.Run, saved.Key.Split(" p")[0]] |> List.map _.Page |> List.filter (fun page -> page.Number < saved.Page.Number) else []

/// One verdict for each loose Heal. The denials hold no refusal of a person asked: a saved page does not keep it.
let verdicts (saved: Saved) =
    let ops = accepted saved.Page
    // A page does not say which events were code's: whoever has more Healed events than loose Heals was healed by code too.
    let healedMore who =
        let events = saved.Page.Events |> List.filter (function Healed(healed, _, _) -> healed = who | _ -> false) |> List.length
        let tended = ops |> List.filter (function TendWound(_, patient, _, _) -> patient = who | _ -> false) |> List.length
        events - tended > (heals saved |> List.filter (fun (healed, _, _) -> healed = who) |> List.length)
    let sources =
        { Heals.ofPage saved.Before (earlier saved) saved.Page.Rolls [] None with
            Ops = ops
            Mended = saved.Before.Party |> List.filter healedMore |> Set.ofList }
    ((sources, []), heals saved)
    ||> List.fold (fun (sources, told) (who, why, _) ->
        let paid = ops |> List.exists (function TendWound(_, patient, _, _) -> patient = who | _ -> false)
        if paid then sources, told @ [ "dropped: beside paid care" ]
        else
            match Heals.behind sources saved.Before saved.Before saved.Before.Characters[who] why with
            | Ok source ->
                let name = match source with Heals.Potion _ -> "a potion" | Heals.WonRoll -> "a won Medicine check" | Heals.FreeCare _ -> "free care"
                Heals.spend who saved.Before.Clock source sources, told @ [ $"taken: {name}" ]
            | Error _ when sources.Mended.Contains who -> sources, told @ [ "dropped: code healed them already" ]
            | Error why -> sources, told @ [ if why.StartsWith "nothing" then "refused: nothing behind it" elif why.Contains "today already" then "refused: tended today already" else "refused: healed on this page already" ])
    |> snd

let table name (some: Saved list) =
    let healed = some |> List.filter (heals >> List.isEmpty >> not)
    printfn $"\n## {name}: {some.Length} pages, {healed.Length} with a loose Heal"
    for verdict, all in healed |> List.collect (fun saved -> verdicts saved |> List.map (fun verdict -> verdict, saved)) |> List.groupBy fst |> List.sort do
        printfn $"  {verdict}: {all.Length} heals, {all |> List.map (fun (_, saved) -> saved.Page.Input) |> List.distinct |> List.length} different lines"
let stories, sets = pages |> List.partition isStory
table "stories, all" stories
table "stories, as the game is now" (stories |> List.filter isNow)
table "sets and hunts, all" sets
table "sets and hunts, as the game is now" (sets |> List.filter isNow)
printfn "\nas the game is now, page by page:"
for saved in pages |> List.filter (fun saved -> isNow saved && not (heals saved).IsEmpty) do
    let told = verdicts saved |> String.concat "; "
    printfn $"  {saved.Run} {saved.Key}: {told}"
