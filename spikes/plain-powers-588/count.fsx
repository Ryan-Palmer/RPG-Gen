// #588: how often the power question would be asked over every saved page, by kind of act, in a fight and outside. No model.
// Reads the Interpreter's own answer (`Interpreted.Answer`), so an act that a guard changed later may be counted too.
// dotnet fsi spikes/plain-powers-588/count.fsx <runs folder> <out.json>. out.json holds story text: never commit it.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let pages =
    [ for story in Saved.stories runs do
          for turn in Saved.turns story do
              match turn.Page.Interpreted with
              | Some trace -> turn, trace.Answer
              | None -> () ]
    |> List.distinctBy (fun (turn, _) -> turn.Page.Input, turn.Page.Narration)

let kindOf (action: PlannedAction) =
    match action.Kind with
    | Attack _ -> "attack"
    | Impossible _ -> "refusal"
    | Check(_, SkillCheck Medicine, _, _, _) -> "medicine"
    | Check _ -> "check"
    | _ -> "no roll"

let asked =
    [ for turn, answer in pages do
          for action in answer do
              match PlainPowers.offered turn.Before turn.Page.Input answer action with
              | [] -> ()
              | powers -> turn, action, powers ]

printfn $"{pages.Length} pages with the Interpreter's answer, {pages |> List.sumBy (snd >> List.length)} acts"
printfn $"asked: {asked.Length} acts on {asked |> List.distinctBy (fun (turn, _, _) -> turn.Run, turn.Story, turn.Page.Number) |> List.length} pages"

for (kind, isFight), rows in
    asked |> List.groupBy (fun (turn, action, _) -> kindOf action, turn.Before.Combat.IsSome) |> List.sort do
    printfn "%-9s %-8s %d" kind (if isFight then "fight" else "outside") rows.Length

[ for turn, action, powers in asked ->
      {| Run = turn.Run
         Story = turn.Story
         Page = turn.Page.Number
         Kind = kindOf action
         IsFight = turn.Before.Combat.IsSome
         Input = turn.Page.Input
         Intent = action.Intent
         Act = $"%A{action.Kind}"
         Powers = powers |> List.map PlainPowers.keyOf |} ]
|> System.Text.Json.JsonSerializer.Serialize
|> fun text -> File.WriteAllText(out, text)
