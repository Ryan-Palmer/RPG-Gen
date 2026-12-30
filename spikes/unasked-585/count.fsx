// #585, no model: what the saved pages hold of things that nobody asked for. Usage, after a build of Eval: dotnet fsi count.fsx > unasked.tsv
#load "../story-bugs/saved.fsx"

open System.IO
open System.Collections.Generic
open RPGGen.Core
open RPGGen.Eval

let seen = HashSet<string>()
let clean (text: string) = text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")

let stories =
    seq {
        for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
            if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                match StoryJudge.readStories folder with
                | Ok found ->
                    for story in found do
                        Path.GetFileName folder, story
                | Error _ -> ()
    }

let gains (page: Page) =
    Evolve.pageEvents page
    |> List.choose (function
        | GoldChanged(who, gold) when gold > 0 -> Some(who, int64 gold)
        | _ -> None)
    |> List.groupBy fst
    |> List.map (fun (who, moves) -> who, List.sumBy snd moves)
    |> Map.ofList

for run, story in stories do
    let turns = Saved.turns (run, story) |> Seq.toList

    for index, turn in List.indexed turns do
        // The three pages before, newest first.
        let last = turns |> List.take index |> List.rev |> List.truncate 3 |> List.map _.Page
        let page, world = turn.Page, turn.Before

        if seen.Add(string page.Number + page.Narration) then
            let say kind (what: obj) =
                let rolls = page.Rolls |> List.filter _.IsRefused |> List.map string |> String.concat " ; "

                printfn
                    $"{kind}\t{run}\t{turn.Story}\t{page.Number}\t{clean page.Input}\t{clean (string what)}\t{clean rolls}\t{clean page.Beat}"

            let isIn who = List.contains who world.Party

            let refused =
                page.Rolls
                |> List.choose (function
                    | Refused(who, _) -> Some who
                    | _ -> None)

            let did =
                page.Rolls
                |> List.choose (function
                    | Unrolled who
                    | Checked(who, _, _, _, _)
                    | Contested(who, _, _, _, _)
                    | Attacked(who, _, _, _, _, _, _, _) -> Some who
                    | _ -> None)

            let acted = page.Actions |> List.map _.Actor |> List.filter isIn |> List.distinct
            let isIdle who = List.contains who refused && not (List.contains who did)
            let isRound = world.Combat.IsSome || page.Round.IsSome
            let allIdle = not acted.IsEmpty && acted |> List.forall isIdle

            if allIdle && not isRound then
                say "idle" ""

            for op in page.Requested do
                match op with
                | Fall(who, _, _)
                | Damage(who, _, _, _) when isIn who && not isRound && isIdle who -> say "hurt" op
                | Heal(who, _, _) when isIn who && not isRound && allIdle -> say "heal" op
                | TransferItem _
                | ChangeGold _
                | MoveParty _
                | AddCondition _ when not isRound && allIdle -> say "other" op
                | TendWound _ -> say "tend" op
                | MoveParty _ when not isRound && page.Input.Trim().EndsWith "?" -> say "askmove" op
                | _ -> ()

            if page.Events |> List.contains (FightEnded FightEnd.Fled) then
                say "fled" (page.Requested |> List.filter (fun op -> op.IsMoveParty || op.IsCreateLocation || op.IsCreateCharacter || op.IsMoveCharacter))

            let paid =
                page.Requested
                |> List.choose (function
                    | ChangeGold(who, gold) when gold < 0 && isIn who -> Some(who, -(int64 gold))
                    | _ -> None)
                |> List.groupBy fst
                |> List.map (fun (who, moves) -> who, List.sumBy snd moves)
                |> Map.ofList

            if paid.Count >= 2 && paid |> Map.forall (fun _ gold -> gold > 1L) then
                if last |> List.exists (fun page -> Map.filter (fun who _ -> isIn who) (gains page) = paid) then
                    say "back" paid

eprintfn $"{seen.Count} pages"
