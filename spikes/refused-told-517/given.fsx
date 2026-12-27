// #517: what the storyteller is told of each refused act on a round page, by v2's own words (Prompts.roundDice). No model.
// dotnet fsi spikes/refused-told-517/given.fsx <runs folder> <first run>. Prints story text (bots' play): never commit it.
#load "../story-bugs/saved.fsx"

open System
open RPGGen.Core
open RPGGen.Engine

let runs, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let who = function
    | Checked(id, _, _, _, _) | Contested(id, _, _, _, _) | Attacked(id, _, _, _, _, _, _, _) | Unrolled id
    | Refused(id, _) | Skipped(id, _) | Closed(id, _, _) | Helped(id, _, _) | DeathSave(id, _, _) -> Some id
    | Initiative _ -> None

for story in Saved.stories runs do
    if String.CompareOrdinal(fst story, first) >= 0 then
        for turn in Saved.turns story do
            if turn.Page.Round.IsSome then
                for id in turn.Before.Party do
                    let rolls = turn.Page.Rolls |> List.filter (fun roll -> who roll = Some id)
                    if rolls |> List.exists _.IsRefused && Sheet.canAct turn.Before.Characters[id] then
                        let told: RoundTurns.Told =
                            { Id = TurnId(Id.character id); Who = id; Rolls = rolls
                              Orders = turn.Page.Actions |> List.filter (fun action -> action.Actor = id) }
                        let round: RoundTurns.Round = { Initiative = []; Turns = [ told ]; End = []; Leaving = None }
                        let lines = Prompts.roundDice turn.After round |> String.concat " // "
                        printfn $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}\t{Slice.name turn.Before id}\t{lines}"
