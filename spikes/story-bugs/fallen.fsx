// #385: turn pages on which a member who cannot act was given an act, and what the writers were told of it.
// Usage: dotnet fsi spikes/story-bugs/fallen.fsx <runs folder>
#load "saved.fsx"

open RPGGen.Core

let turnPages =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          yield! Saved.turns story |> List.filter _.Page.Round.IsNone ]

let unable (turn: Saved.Turn) =
    turn.Before.Party
    |> List.filter (fun id -> turn.Before.Characters.TryFind id |> Option.exists (Sheet.canAct >> not))

let refusedForState (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.exists (function
        | Refused(_, why) -> why.EndsWith "cannot act right now" || why.EndsWith " is dead"
        | _ -> false)

let withUnable = turnPages |> List.filter (unable >> List.isEmpty >> not)
let given = turnPages |> List.filter refusedForState
printfn $"turn pages {turnPages.Length}; a member cannot act {withUnable.Length}; given an act {given.Length}"
let all = given |> List.filter (fun turn -> (unable turn).Length = turn.Before.Party.Length)
printfn $"of the last: whole party unable {all.Length}"
let states = given |> List.collect (fun turn -> unable turn |> List.map (fun id -> let who = turn.Before.Characters[id] in who.Life, (who.Conditions.Keys |> Seq.filter (fun c -> List.contains c [Incapacitated;Paralyzed;Petrified;Stunned;Unconscious]) |> Seq.toList)))
for state, count in List.countBy id states do printfn "  %A %d" state count
let recent (turn: Saved.Turn) = turn.Run >= "20261223"
printfn $"since 23 Dec: {given |> List.filter recent |> List.length} of {turnPages |> List.filter recent |> List.length}"
let rests = turnPages |> List.filter (fun turn -> turn.Page.Actions |> List.exists (fun action -> action.Kind.IsTakeRest && List.contains action.Actor (unable turn)))
printfn $"a rest asked by one who cannot act: {rests.Length}"
let healed = turnPages |> List.filter (fun turn -> not (refusedForState turn) && turn.Page.Actions |> List.exists (fun action -> not action.Kind.IsTakeRest && List.contains action.Actor (unable turn)))
printfn $"unable before the page, an act not refused: {healed.Length}"
for turn in healed |> List.truncate 8 do printfn $"  {turn.Run} {turn.Story} p{turn.Page.Number}: {turn.Page.Input}\n   {turn.Page.Rolls}"
for turn in given |> List.filter (fun turn -> turn.Run >= "20261222") |> List.rev |> List.truncate 14 do printfn $"\n{turn.Run} {turn.Story} p{turn.Page.Number}\n IN {turn.Page.Input}\n BEAT {turn.Page.Beat}"

// With this build: the pages above on which an act of somebody who could not act would still reach the writers.
let stillShown (turn: Saved.Turn) =
    let page = turn.Page
    let outcome = Mechanics.run (Rng.forPageMixed 1UL page.Number) turn.Before page.Actions
    let shown = Mechanics.hideUnable turn.Before outcome page.Actions |> fst
    let who = unable turn
    shown |> List.exists (fun action -> List.contains action.Actor who && not action.Kind.IsTakeRest)

let left = given |> List.filter stillShown
printfn $"\nwith this build an act of theirs would still be shown on {left.Length} of {given.Length}"
for turn in left |> List.truncate 5 do
    printfn $"  {turn.Run} {turn.Story} p{turn.Page.Number}: {turn.Page.Input}\n   {turn.Page.Rolls}"
let wordsKept = given |> List.filter (fun turn -> let outcome = Mechanics.run (Rng.forPageMixed 1UL turn.Page.Number) turn.Before turn.Page.Actions in Commands.turnSaid turn.Before outcome turn.Page.Actions turn.Page.Input = turn.Page.Input)
printfn $"the player's words still sent on {wordsKept.Length}"
