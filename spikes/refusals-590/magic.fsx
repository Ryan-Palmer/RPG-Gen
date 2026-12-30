// #590: every check the no-magic question refused in the saved stories, with the check that the Interpreter had made of
// it, and how many checks of each skill were played. No model.
#load "../false-claims-392/written.fsx"

open System
open RPGGen.Core

let own = Written.pages "20261216"
let clean (text: string) = text.ReplaceLineEndings(" ").Replace("\t", " ")

let skill (kind: ActionKind) =
    match kind with
    | Check(_, SkillCheck skill, _, _, _) -> string skill
    | Check(_, AbilityCheck ability, _, _, _) -> string ability
    | Check _ -> "save"
    | kind -> (string kind).Split([| ' '; '\n' |])[0]

own
|> List.collect _.Page.Actions
|> List.filter _.Kind.IsCheck
|> List.countBy (fun action -> skill action.Kind)
|> List.sortByDescending snd
|> List.iter (fun (skill, count) -> printfn "PLAYED\t%s\t%d" skill count)

for turn in own do
    for index, action in List.indexed turn.Page.Actions do
        match action.Kind with
        | Impossible reason when reason.StartsWith "only magic could do that" ->
            let was =
                turn.Page.Interpreted
                |> Option.bind (fun trace ->
                    trace.Answer |> List.tryFind (fun first -> first.Actor = action.Actor && first.Intent = action.Intent))
                |> Option.map (fun first -> skill first.Kind)
                |> Option.defaultValue "?"

            printfn "ROW\t%s\t%s\t%d\t%d\t%s\t%s\t%s" turn.Run turn.Story turn.Page.Number turn.Page.Actions.Length was (clean turn.Page.Input) (clean action.Intent)
        | _ -> ()
