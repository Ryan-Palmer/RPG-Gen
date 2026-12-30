// #602, #603: where the new rules would fire on saved pages. No model: a question is counted as asked, not as answered.
//   dotnet fsi spikes/counts-510-555/things.fsx [from] [to]
#load "count.fsx"
open Count
open RPGGen.Core

for name, turns in [ "stories", stories; "sheets", sheets ] do
    printfn "=== new rules, %s: %d pages" name turns.Length

    for turn in turns do
        let world, page = turn.Before, turn.Page
        let show rule extra = printfn "%s | %s | %s | IN %s | BEAT %s" rule turn.Where extra (one page.Input) (one page.Beat)

        match QuestTerms.unmoved world page.Requested with
        | Some held -> show "UNMOVED" $"{held.Item.Name} -> {held.Giver.Name} | GOAL {held.Quest.Goal}"
        | None -> ()

        match QuestTerms.astray world page.Requested with
        | Some astray -> show (if QuestTerms.isUndelivered turn.Earlier astray then "ASTRAY" else "GIVEN") $"{astray.Item.Name}, {astray.Giver.Name} | GOAL {astray.Quest.Goal}"
        | None -> ()

        match QuestTerms.paidOnce turn.Earlier world page.Requested with
        | Some(left, line) ->
            let gone = one $"%A{page.Requested |> List.except left}"
            show "PAIDONCE" $"{line} | {gone}"
        | None -> ()

        if world.Combat.IsNone then
            let refused = page.Rejected |> List.map _.Op
            let accepted = page.Requested |> List.except refused |> List.mapi (fun index op -> index, op, world)
            let denials = { Denials.ofPage world [] with Said = page.Input; Recent = TakenBack.recent turn.Earlier }

            match TakenBack.suspected denials accepted with
            | [] -> ()
            | dropped ->
                let ops = accepted |> List.choose (fun (index, op, _) -> if List.contains index dropped then Some op else None)
                show "TAKENBACK" (one $"%A{ops}")
