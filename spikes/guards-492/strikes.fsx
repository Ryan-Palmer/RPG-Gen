// Fights that a danger began (#492): was the foe a person, and what did the pages between the warning and the strike
// say? No model. Usage: dotnet fsi strikes.fsx <first stamp> <out.txt>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let runs = "I:/Repos/RPGGen/evals/runs"

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, args[0]) >= 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let stories = try Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultValue [] with _ -> []

        [| for scenario, seed, pages in stories do
               let worlds = Pacing.worldsOf pages |> Array.ofList

               for index in 1 .. min pages.Length worlds.Length - 1 do
                   match (if index < 2 then None else worlds[index - 2].Notebook.Danger), worlds[index - 1].Notebook.Danger with
                   | before, Some now when now.Stage.IsWarned && before <> Some now ->
                       let foe = worlds[index - 1].Characters.TryFind now.Foe
                       let rest = pages |> List.skip index |> List.truncate 4
                       let fought = rest |> List.tryFindIndex (fun page -> page.Events |> List.exists _.IsFightBegan)

                       {| Run = Path.GetFileName run; Story = $"{scenario}/{seed}"; Page = pages[index - 1].Number
                          Foe = foe |> Option.map _.Name |> Option.defaultValue "?"; Kind = foe |> Option.bind _.StatBlock
                          IsPerson = foe |> Option.exists (fun foe -> Srd.talks foe.StatBlock)
                          Fought = fought
                          Attack = fought |> Option.exists (fun at -> rest[at].Actions |> List.exists _.Kind.IsAttack)
                          Pages = pages[index - 1] :: rest |}
                   | _ -> () |])
    |> Array.distinctBy (fun row -> row.Pages |> List.truncate (row.Fought |> Option.map ((+) 2) |> Option.defaultValue 5) |> List.map _.Narration)

let quoted (page: Page) = page.Narration.Contains '"' || page.Narration.Contains '“'
printfn "warnings, each once: %d; by a person %d" rows.Length (rows |> Array.filter _.IsPerson |> _.Length)
let people = rows |> Array.filter _.IsPerson
let struck = people |> Array.filter (fun row -> row.Fought.IsSome && not row.Attack)
printfn "people: a fight within 4 pages %d, of these the party did not strike first %d" (people |> Array.filter _.Fought.IsSome |> _.Length) struck.Length
printfn "people: a quoted line on the page after the warning %d of %d" (people |> Array.filter (fun row -> row.Pages.Length > 1 && quoted row.Pages[1]) |> _.Length) people.Length
printfn "kinds: %A" (people |> Array.countBy _.Kind)

File.WriteAllLines(args[1],
    [| for row in struck do
           $"=== {row.Run} {row.Story} p{row.Page} foe {row.Foe} {row.Kind}"
           for page in row.Pages |> List.truncate (row.Fought.Value + 2) do
               $"[{page.Number}] > {page.Input}"
               page.Narration |])
