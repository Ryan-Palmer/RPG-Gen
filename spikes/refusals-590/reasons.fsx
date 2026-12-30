// #590: every refusal of a hero who could act on an ordinary page, since 24 December 17:00 (#456 live). No model.
#load "../false-claims-392/written.fsx"

open RPGGen.Core

let clean (text: string) = text.ReplaceLineEndings(" ").Replace("\t", " ")
let ordinary = Written.pages "20261224-17" |> List.filter _.Page.Round.IsNone
printfn "ordinary pages: %d" ordinary.Length

for turn in ordinary do
    for roll in turn.Page.Rolls do
        match roll with
        | Refused(who, why) when
            turn.Before.Party |> List.contains who && Sheet.canAct turn.Before.Characters[who]
            ->
            let act =
                turn.Page.Actions
                |> List.filter (fun action -> action.Actor = who)
                |> List.sortBy (fun action -> if action.Kind.IsImpossible then 0 else 1)
                |> List.tryHead

            printfn "ROW\t%s\t%s\t%d\t%s\t%s\t%s\t%s\t%s\t%s" turn.Run turn.Story turn.Page.Number (Id.character who) (clean why)
                (act |> Option.map (_.Intent >> clean) |> Option.defaultValue "")
                (clean turn.Page.Input) (clean turn.Page.Beat) (clean turn.Page.Narration)
        | _ -> ()
