// #351: of the lines both readers say need no roll and the Interpreter once wrote as a plain check, how many still rolled a
// check once the later questions had been asked (the page's own rolls). No model.
//   dotnet fsi spikes/skill-351/played.fsx <runs folder> <folder of pick.fsx and the readers' files>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let cells (name: string) = File.ReadAllLines(Path.Combine(folder, name)) |> Array.filter ((<>) "") |> Array.map _.Trim().Split('\t')

let lines =
    [ for set in [ "seen"; "blind" ] do
          let labels reader = cells $"{set}-{reader}.tsv" |> Array.map (fun row -> row[0], row[1]) |> Map.ofArray
          let first, second = labels "A", labels "B"

          for row in cells $"{set}-key.tsv" do
              if row[5] = "plain" && first[row[0]] = "none" && second[row[0]] = "none" then
                  row[1], row[2], int row[3], row[4] ]

let results =
    [ for run, group in lines |> List.groupBy (fun (run, _, _, _) -> run) do
          match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
          | Error error -> failwith error
          | Ok read ->
              for _, story, number, actor in group do
                  let _, _, pages = read |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = story)
                  let page = pages |> List.find (fun page -> page.Number = number)
                  let asked = page.Interpreted.Value.Answer |> List.tryPick (fun action -> match action.Kind with | Check(_, _, difficulty, _, _) when Id.character action.Actor = actor -> Some difficulty | _ -> None)
                  let rolled = page.Rolls |> List.exists (function Checked(who, _, _, _, _) -> Id.character who = actor | _ -> false)
                  printfn "%b %A %s p%d %s | %s" rolled asked story number actor page.Input
                  asked, rolled ]

printfn "%A" (results |> List.countBy id |> List.sort)
printfn "rolled %d of %d" (results |> List.filter snd |> List.length) results.Length
