// #520 and #558: over the pages played since the strike question went live (#509), the party attacks outside a fight that
// stand, those refused because nobody is their target, and in later rounds the blows with a held weapon on a line that tells
// of a part of the body. No model. The lines go to the out folder, to be read: story text, never commit it.
// dotnet fsi spikes/fight-lines-520/count.fsx <runs folder> <first run> <out folder>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, from, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Interpreted.IsSome && turn.Page.Timings.ContainsKey "strikeasked")
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> Seq.toList

let isHeros (turn: Saved.Turn) (action: PlannedAction) = List.contains action.Actor turn.Before.Party

/// A cue only for whom to read: a blow with the body.
let body =
    Cues.wholeWords
        [ @"punch\w*"; @"kick\w*"; @"fists?"; @"elbow\w*"; @"knee[sd]?"; @"head-?butt\w*"; @"bites?"; @"biting"; @"slap\w*"
          @"bare[- ]?hand\w*"; @"knuckle\w*"; @"uppercut\w*"; @"forehead"; @"boots?"; @"foot"; @"heel"; @"palm"; @"stomp\w*"
          @"shoulder\w*"; @"hands?"; @"jabs?"; @"cuffs?"; @"claws?"; @"teeth" ]

let rows =
    [ for turn in turns do
          for action in turn.Page.Actions |> List.filter (isHeros turn) do
              let isFight = turn.Before.Combat.IsSome

              match action.Kind with
              | Attack _ when not isFight -> "stands", turn, action
              | Impossible reason when not isFight && reason.StartsWith "no attack is made" -> "refused", turn, action
              | NoRoll reason when reason = AttackChoice.NoBlowReason -> "taken", turn, action
              | Attack(_, Some _) when
                  isFight
                  && body.IsMatch turn.Page.Input
                  && not (turn.Page.Defaulted |> Option.exists (List.contains action.Actor))
                  ->
                  "later", turn, action
              | _ -> () ]

let isLater (turn: Saved.Turn) = turn.Page.Round.IsSome && turn.Before.Combat.IsSome
printfn $"{turns.Length} pages since {from}; outside a fight {turns |> List.filter (fun turn -> turn.Before.Combat.IsNone) |> List.length}; later rounds {turns |> List.filter isLater |> List.length}"

for kind, found in rows |> List.groupBy (fun (kind, _, _) -> kind) do
    let lines = found |> List.distinctBy (fun (_, turn, action) -> turn.Page.Input, action.Actor)
    printfn "%-8s %d acts, %d different lines, %d runs" kind found.Length lines.Length (found |> List.distinctBy (fun (_, turn, _) -> turn.Run) |> List.length)

    File.WriteAllLines(
        Path.Combine(out, kind + ".tsv"),
        lines
        |> List.mapi (fun index (_, turn, action) ->
            let kindOf = ($"%A{action.Kind}".Replace("\n", " "))
            $"{index + 1}\t{turn.Run} p{turn.Page.Number}\t{Id.character action.Actor}\t{turn.Page.Input}\t{action.Intent}\t{kindOf[.. min 90 (kindOf.Length - 1)]}")
    )
