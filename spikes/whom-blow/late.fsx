// How often a hero's blow or spell is refused because nobody is there, and the same page's answer then makes the foe. No model.
//   dotnet fsi spikes/whom-blow/late.fsx <runs folder> <from, such as 20261227>
// Prints counts and page ids, never a line's text.
#load "../story-bugs/saved.fsx"

open RPGGen.Core

let runs, from = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let refused (turn: Saved.Turn) =
    [ for roll in turn.Page.Rolls do
          match roll with
          | Refused(who, why) when
              List.contains who turn.Before.Party
              && (why.Contains "nobody here is its target"
                  || why.Contains "here to attack"
                  || why.Contains "no such foe here"
                  || why.EndsWith "is not here")
              ->
              who
          | _ -> () ]

let newFoes (turn: Saved.Turn) =
    turn.Page.Events
    |> List.choose (function
        | CharacterCreated foe when foe.Attitude = Hostile && foe.Location = turn.After.PartyLocation -> Some foe
        | _ -> None)

let hasSpell (turn: Saved.Turn) =
    turn.Page.Actions
    |> List.exists (fun action ->
        match action.Kind with
        | Cast(SpellId key, _) -> Spells.tryFind key |> Option.exists Spells.harms
        | _ -> false)

let lost = turns |> List.filter (refused >> List.isEmpty >> not)
let late = lost |> List.filter (newFoes >> List.isEmpty >> not)
let onePage = late |> List.filter (newFoes >> List.length >> (=) 1)
let inFight, off = onePage |> List.partition (fun turn -> turn.Page.Round.IsSome)

printfn "%d different pages; %d with a hero's act refused for want of a target" turns.Length lost.Length
printfn "%d of them make a hostile here on the same page; %d make just one (%d on a round page, %d not)" late.Length onePage.Length inFight.Length off.Length
printfn "with a harmful spell among the acts: %d" (onePage |> List.filter hasSpell |> List.length)
printfn "just one hero refused: %d; more: %d" (onePage |> List.filter (refused >> List.distinct >> List.length >> (=) 1) |> List.length) (onePage |> List.filter (refused >> List.distinct >> List.length >> (<) 1) |> List.length)

let median name (chosen: Saved.Turn list) =
    chosen
    |> List.choose (_.Page.Timings >> Map.tryFind name)
    |> List.sort
    |> fun all -> if all.IsEmpty then 0.0 else all[all.Length / 2]

for name in [ "resolve"; "narrate"; "total" ] do
    printfn "%s: median %.1f s on ordinary pages, %.1f s on round pages, %.1f s on these" name (median name (turns |> List.filter _.Page.Round.IsNone)) (median name (turns |> List.filter _.Page.Round.IsSome)) (median name onePage)

for turn in onePage do
    printfn "  %s page %d (%s)" turn.Story turn.Page.Number (if turn.Page.Round.IsSome then "round" else "ordinary")

// Do the refused act's words name the newcomer (by code alone)?
let intents (turn: Saved.Turn) =
    let who = refused turn
    turn.Page.Actions |> List.filter (fun action -> List.contains action.Actor who) |> List.map _.Intent

let fits (turn: Saved.Turn) =
    newFoes turn
    |> List.exists (fun foe ->
        intents turn |> List.exists (Cues.namesSomeone foe.Name (Id.character foe.Id)))

let isBlow (turn: Saved.Turn) =
    turn.Page.Actions
    |> List.exists (fun action ->
        List.contains action.Actor (refused turn)
        && (match action.Kind with
            | Attack _
            | Cast _ -> true
            | Impossible why -> why.Contains "to attack" || why.Contains "no attack is made"
            | _ -> false))

printfn "a refused blow or spell: %d; its words name the newcomer: %d" (onePage |> List.filter isBlow |> List.length) (onePage |> List.filter (fun turn -> isBlow turn && fits turn) |> List.length)
printfn "the calls between the acts and the telling, median: %.1f s" (onePage |> List.choose (fun turn -> Map.tryFind "resolve" turn.Page.Timings) |> List.sort |> fun all -> all[all.Length / 2])

// The question of section 6 on the saved acts (`WhomBlow.missed`): how many pages it would be asked on, how many of them only for a
// spell that the model put on its own caster or a companion, and how many of the pages with one newcomer it reaches.
let missed (turn: Saved.Turn) =
    match turn.Page.Interpreted with
    | Some trace -> WhomBlow.missed turn.Before trace.Answer turn.Page.Actions |> List.map snd
    | None -> []

let isOnParty (turn: Saved.Turn) (act: PlannedAction) =
    match act.Kind with
    | Cast(_, targets) -> not targets.IsEmpty && targets |> List.forall (fun id -> List.contains id turn.Before.Party)
    | _ -> false

let asked = turns |> List.filter (missed >> List.isEmpty >> not)
printfn "asked about on %d pages; on %d only for a spell on the hero's own side" asked.Length (asked |> List.filter (fun turn -> missed turn |> List.forall (isOnParty turn)) |> List.length)
printfn "of the %d with one newcomer it reaches %d" onePage.Length (onePage |> List.filter (missed >> List.isEmpty >> not) |> List.length)

let all17 = onePage |> List.map (fun turn -> turn.Page.Events |> List.choose (function LocationCreated _ -> Some "a place" | ItemCreated item when item.Holder <> HeldBy (newFoes turn).Head.Id -> Some "a thing" | CharacterCreated one when one.Id <> (newFoes turn).Head.Id -> Some "a person" | QuestStarted _ -> Some "a quest" | _ -> None))
printfn "of all %d with one newcomer, %d have another making: %A" all17.Length (all17 |> List.filter (List.isEmpty >> not) |> List.length) (all17 |> List.concat |> List.countBy id)
printfn "the party goes elsewhere on %d of them" (onePage |> List.filter (fun turn -> turn.Before.PartyLocation <> turn.After.PartyLocation) |> List.length)
