// How often nobody is there to ask when a truth of the plotter's is earned (#507), and what found the clue that earned it.
//   dotnet fsi spikes/earned-507/alone.fsx <first day>     (no model)
#load "rows.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName folder
          let file = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(name, fsi.CommandLineArgs[1]) >= 0 && Char.IsDigit name[0] && File.Exists file then
              yield! Images.readSet file |> Result.defaultValue [] |> List.map (fun (_, _, pages) -> pages) ]

let rows =
    [ for pages in stories do
          match (try Some(Pacing.worldsOf pages) with _ -> None) with
          | None -> ()
          | Some worlds ->
              let final = List.last worlds
              let leads = final.Arc |> Option.map (_.Beats >> List.map _.Lead) |> Option.defaultValue []

              for secret in final.Notebook.Secrets do
                  match secret.EarnedOn with
                  | Some earned when not (List.contains secret.Truth leads) && earned < pages.Length - 1 ->
                      let company page = Asked.company (PlayersView.world (List.truncate (page + 1) pages) worlds[page])
                      let isAlone page = (company page).IsEmpty
                      let last = secret.Clues |> List.tryFind (fun clue -> clue.FoundOn = Some earned)
                      let site = last |> Option.map (fun clue -> (string clue.Site).Split(' ', '\n')[0]) |> Option.defaultValue "?"
                      let next = [ earned .. min (earned + 2) (pages.Length - 1) ]
                      let fights = worlds[earned].Combat.IsSome
                      secret.Truth, isAlone earned, List.forall isAlone next, site, fights
                  | _ -> () ]
    |> List.distinctBy (fun (truth, _, _, _, _) -> truth)

let count test = rows |> List.filter test |> List.length
printfn $"{rows.Length} truths; nobody on the earning page {count (fun (_, alone, _, _, _) -> alone)}, in a fight {count (fun (_, alone, _, _, fights) -> alone && fights)}; nobody on it and the next two {count (fun (_, _, alone, _, _) -> alone)}"
for (site, alone), some in rows |> List.groupBy (fun (_, alone, _, site, _) -> site, alone) do
    printfn $"  {site}, nobody there {alone}: {some.Length}"
