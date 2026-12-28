/// #392: the turns where code itself refused an act because "X has no Y", on the different ordinary and fight pages saved since
/// a date, with who in the party does hold a thing of that name, and the beat and page about it. No model.
/// dotnet fsi spikes/false-claims-392/refused.fsx <out.tsv> [first run]
#load "written.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let out, first =
    fsi.CommandLineArgs[1], (fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224")

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let rows =
    Written.pages first
    |> List.collect (fun turn ->
        turn.Page.Rolls
        |> List.choose (function
            | Refused(who, why) ->
                turn.Before.Characters.TryFind who
                |> Option.filter (fun hero -> why.StartsWith $"{hero.Name} has no ")
                |> Option.map (fun hero -> hero, why)
            | _ -> None)
        |> List.map (fun (hero, why) ->
            let held (who: Character) = World.itemsHeldBy who.Id turn.Before |> List.map _.Name |> String.concat ", "
            let others = turn.Before.Party |> List.choose turn.Before.Characters.TryFind |> List.filter (fun member' -> member'.Id <> hero.Id)
            String.Join("\t",
                [ turn.Run; turn.Story; string turn.Page.Number; (if turn.Page.Round.IsSome then "fight" else "-"); why; $"{hero.Name}: {held hero}"
                  (others |> List.map (fun other -> $"{other.Name}: {held other}") |> String.concat "; ")
                  clean turn.Page.Input; clean turn.Page.Beat; clean turn.Page.Narration ])))

printfn "%d refusals" rows.Length
File.WriteAllLines(out, rows)
