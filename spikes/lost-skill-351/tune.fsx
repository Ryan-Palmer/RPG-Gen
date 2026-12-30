// The skill question (#351) on the plain checks of saved pages, as play asks it (`SideQuestions.askLostSkill`). GPU, about a minute.
// Usage: dotnet fsi spikes/lost-skill-351/tune.fsx <first run stamp>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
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
                   if pages[index].Round.IsNone then
                       for action in pages[index].Interpreted |> Option.map _.Answer |> Option.defaultValue [] do
                           if (Mechanics.mayLoseSkill worlds[index - 1] action).IsSome then
                               worlds[index - 1], action |])
    |> Array.distinctBy (fun (_, action) -> action.Intent)

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.)) Llm.defaults
let clock = Diagnostics.Stopwatch.StartNew()

let answered =
    [ for world, action in rows do
          let settled, calls = (SideQuestions.askLostSkill engine world action CancellationToken.None).Result
          let reason = match action.Kind with Check(reason, _, _, _, _) -> reason | _ -> ""
          let skill = (Mechanics.mayLoseSkill world action).Value
          (settled <> action), $"{skill}\t{reason} | {action.Intent}" ]

for isFound, line in answered |> List.sort do
    printfn "%s\t%s" (if isFound then "YES" else "no") line

printfn "%d asked, %d given the skill, %.0f s" answered.Length (answered |> List.filter fst |> _.Length) clock.Elapsed.TotalSeconds
