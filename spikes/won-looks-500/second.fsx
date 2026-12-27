// #500: second looks by the rule of docs/design/second-look.md, over the saved stories. No model.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

/// Cheating players, readers' stories and set pieces for other questions are left out.
let leftOut = [ "hunt"; "exploit"; "refus"; "guard"; "danger"; "skirmish"; "combat"; "acts" ]

/// One copy of each story: the same pages may lie in two runs (a replay, a merge).
let stories (from: string) =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, from) >= 0 && leftOut |> List.forall (run.Contains >> not))
    |> Seq.distinctBy (fun (_, story) -> story.Scenario, story.Seed, story.Pages |> List.map _.Narration)
    |> Seq.map Saved.turns
    |> List.ofSeq

let isLook kind = List.contains kind [ SkillCheck Perception; SkillCheck Investigation; SkillCheck Survival ]

/// The party's looks on the page, won or lost. None in a fight.
let looks (turn: Saved.Turn) =
    if turn.Page.Round.IsSome || turn.Before.Combat.IsSome || turn.After.Combat.IsSome then
        []
    else
        turn.Page.Rolls
        |> List.choose (function
            | Checked(who, kind, _, _, won) when isLook kind && List.contains who turn.Before.Party -> Some won
            | _ -> None)

let here (turn: Saved.Turn) =
    turn.Before.Characters.Values
    |> Seq.filter (fun person -> person.Kind = NonPlayer && person.Life = Alive && person.Location = turn.Before.PartyLocation)
    |> List.ofSeq

/// The rule's own test: a Hostile one here, or a danger in play.
let presses (turn: Saved.Turn) =
    here turn |> List.exists (fun person -> person.Attitude = Hostile)
    || (Dangers.live turn.Earlier turn.Before).IsSome

/// The pages of one story where every look was lost and the rule would win them: within two pages of a page where
/// every look was lost, at the same place. After such a page it starts afresh.
let second (turns: Saved.Turn list) =
    let step (before: Saved.Turn option, found) (turn: Saved.Turn) =
        match looks turn with
        | [] -> before, found
        | rolled when List.contains true rolled -> None, found
        | _ ->
            let isAgain =
                before
                |> Option.exists (fun earlier ->
                    turn.Page.Number - earlier.Page.Number <= 2 && earlier.Before.PartyLocation = turn.Before.PartyLocation)

            if isAgain && not (presses turn) then None, turn :: found else Some turn, found

    turns |> List.fold step (None, []) |> snd |> List.rev
