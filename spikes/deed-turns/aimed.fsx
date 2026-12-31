/// Section 9 of docs/design/deed-turns.md: of the heroes' won acts in the last page's round, which are aimed at a foe of the fight. No model.
/// dotnet fsi spikes/deed-turns/aimed.fsx <stories folder> <out file of lead.fsx forks>
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.skip 1

for line in File.ReadAllLines args[1] do
    let found = Regex.Match(line, @"^== (\w \w+) \((\S+)\)")

    if found.Success then
        match Store.load (Store.StoriesRoot(Path.GetFullPath args[0])) found.Groups[2].Value with
        | Error error -> printfn "%s: %s" line error
        | Ok saved ->
            let page = List.last saved.Pages
            let before = Evolve.ofPages (List.truncate (saved.Pages.Length - 1) saved.Pages)

            // On round 1 the fight begins on the page itself.
            let began =
                Evolve.pageEvents page
                |> List.tryPick (function
                    | FightBegan fight -> Some fight
                    | _ -> None)

            let foes = before.Combat |> Option.orElse began |> Option.map (Edges.foes before) |> Option.defaultValue []
            let turns = before.Party |> List.map (fun who -> who, page.Rolls)

            let counted =
                Evolve.pageEvents page |> List.exists (function MomentFaced(_, _, Faced.Deed _) -> true | _ -> false)

            let isAimed (action: PlannedAction) =
                match action.Kind with
                | Contest(_, opponent, _) -> List.contains opponent foes
                | _ ->
                    foes
                    |> List.choose before.Characters.TryFind
                    |> List.exists (fun foe -> Cues.namesSomeone foe.Name (Id.character foe.Id) action.Intent)

            for action in Deeds.wonInRound before page.Actions turns do
                printfn "%-10s p%d counted %-5b aimed at a foe %-5b | %s" found.Groups[1].Value page.Number counted (isAimed action) action.Intent
