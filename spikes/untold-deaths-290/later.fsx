/// #290, no model: the pages after a party death. What the prompt's sheet line says of the dead member, and what the story does
/// with them: named in the summary, given an action that is played, still carrying the Unconscious condition.
///   dotnet fsi spikes/untold-deaths-290/later.fsx
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let deadPages =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.groupBy (fun line -> line.Scenario, line.Seed)
        |> Array.collect (fun ((scenario, seed), lines) ->
            let pages = lines |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList

            ((Evolve.empty, []), pages)
            ||> List.fold (fun (world, found) page ->
                let dead = world.Party |> List.choose world.Characters.TryFind |> List.filter (fun who -> who.Life = Dead)
                Evolve.fold world (Evolve.pageEvents page), found @ [ for who in dead -> $"{Path.GetFileName folder}/{scenario}-s{seed}", world, page, who ])
            |> snd
            |> List.toArray))

let sheetLine (world: World) (who: Character) =
    (Slice.stateSlice world []).Split '\n'
    |> Array.tryFind (fun line -> line.StartsWith $"- {who.Name} [")
    |> Option.defaultValue ""

let count name test = printfn $"{name}: {deadPages |> Array.filter test |> Array.length}"
count "pages that begin with a dead member" (fun _ -> true)
count "  sheet line says DEAD" (fun (_, world, _, who) -> (sheetLine world who).Contains "DEAD")
count "  and Unconscious beside it" (fun (_, world, _, who) -> (sheetLine world who).Contains "Unconscious")
count "  the player's words name them" (fun (_, _, page, who) -> page.Input.Contains who.Name)
count "  the summary names them" (fun (_, _, page, who) -> page.Summary.Contains who.Name)
count "  an action of theirs, not Impossible" (fun (_, _, page, who) -> page.Actions |> List.exists (fun action -> action.Actor = who.Id && not action.Kind.IsImpossible))
count "  a check of theirs rolled" (fun (_, _, page, who) -> page.Rolls |> List.exists (function Checked(actor, _, _, _, _) -> actor = who.Id | _ -> false))
let waking = Regex(@"\b(unconscious|wak(es?|ing)|awak\w*|stirs?|regains?|gasps?|breath\w*|groans?)\b", RegexOptions.IgnoreCase)
count "  the summary names them beside a word of waking or unconscious" (fun (_, _, page, who) -> page.Summary.Contains who.Name && waking.IsMatch page.Summary)
for story, world, _, who in deadPages |> Array.rev |> Array.truncate 2 do printfn $"{story}: {sheetLine world who}"
let played = deadPages |> Array.filter (fun (_, _, page, who) -> page.Actions |> List.exists (fun action -> action.Actor = who.Id && not action.Kind.IsImpossible))
for story, _, page, who in played |> Array.truncate 8 do
    printfn $"{story} p{page.Number} {who.Name} | {page.Actions |> List.filter (fun action -> action.Actor = who.Id)} | {page.Rolls |> List.filter (function Refused(actor, _) -> actor = who.Id | _ -> false)}"
