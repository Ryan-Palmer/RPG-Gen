// One roll for two things (#522): pages on which an earned truth took the roll away, and what a person outside the party
// gave the party there. No model. Usage: dotnet fsi earned.fsx <first stamp>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, fsi.CommandLineArgs[1]) >= 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let stories = try Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultValue [] with _ -> []

        [| for _, _, pages in stories do
               let worlds = Pacing.worldsOf pages |> Array.ofList

               for index in 1 .. min pages.Length worlds.Length - 1 do
                   let page, before = pages[index], worlds[index - 1]

                   if page.Actions |> List.exists (fun action -> action.Kind = NoRoll "they have earned this answer, no roll needed") then
                       let inParty who = List.contains who before.Party

                       let given =
                           page.Events
                           |> List.filter (function
                               | ItemTransferred(item, HeldBy who) when inParty who ->
                                   match before.Items.TryFind item |> Option.map _.Holder with
                                   | Some(HeldBy from) -> not (inParty from)
                                   | _ -> false
                               | GoldChanged(who, gold) -> inParty who && gold > 0
                               | _ -> false)

                       {| Input = page.Input; Given = given; Run = Path.GetFileName run; Page = page.Number |} |])
    |> Array.distinctBy _.Input

printfn "pages whose roll an earned truth took away, each line once: %d; with something given to the party: %d" rows.Length (rows |> Array.filter (fun row -> not row.Given.IsEmpty) |> _.Length)
for row in rows do printfn "%s p%d %s | %A" row.Run row.Page row.Input row.Given
