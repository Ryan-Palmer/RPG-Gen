// #517: every saved round turn in which a second act was refused: what the Narrator is told of the hero's turn with this
// build. Run it on two builds and compare. No model. Prints story text (bots' play): never commit its output.
//   dotnet fsi spikes/refused-told-517/beside.fsx <runs folder> <first run>
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core
open RPGGen.Engine

let who = function
    | Checked(id, _, _, _, _) | Contested(id, _, _, _, _) | Attacked(id, _, _, _, _, _, _, _) | Unrolled id
    | Refused(id, _) | Skipped(id, _) | Closed(id, _, _) | Helped(id, _, _) | DeathSave(id, _, _) -> Some id
    | Initiative _ -> None

let turns =
    [ for story in Saved.stories fsi.CommandLineArgs[1] do
          if String.CompareOrdinal(fst story, fsi.CommandLineArgs[2]) >= 0 then
              for turn in Saved.turns story do
                  if turn.Page.Round.IsSome then
                      for id in turn.Before.Party do
                          let rolls = turn.Page.Rolls |> List.filter (fun roll -> who roll = Some id)
                          if rolls |> List.contains (Refused(id, "one action per round")) then turn, id, rolls ]
    |> List.distinctBy (fun (turn, id, _) -> turn.Page.Input, turn.Page.Narration, id)

for turn, id, rolls in turns do
    let told: RoundTurns.Told =
        { Id = TurnId(Id.character id); Who = id; Rolls = rolls; Said = None
          Orders = turn.Page.Actions |> List.filter (fun action -> action.Actor = id) }

    let told = { told with Said = TryLines.ofTurn turn.After told |> Option.map (fun made -> Prompts.tryLine turn.After told made "(what it gave)") }
    let round: RoundTurns.Round = { Initiative = []; Turns = [ told ]; End = []; Leaving = None }
    let lines = Prompts.roundDice turn.After round |> String.concat " // "
    printfn $"{turn.Run} {turn.Story} p{turn.Page.Number}: {lines}"

printfn $"{turns.Length} turns"
