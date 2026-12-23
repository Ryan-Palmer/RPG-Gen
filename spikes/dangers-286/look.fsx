// #286 part B: heroes hurt outside a fight, and what was read as the attack when the party began one.
// Usage (from the repo root): dotnet fsi spikes/dangers-286/look.fsx <run folder>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let run = fsi.CommandLineArgs[1]
let starts = Runner.loadScenarios "evals/scenarios/dangers" |> List.choose (fun s -> s.From |> Option.map (fun f -> s.Name, f.Page)) |> Map.ofList
let stories = match Images.readSet (Path.Combine(run, "pages.jsonl")) with Ok s -> List.ofSeq s | Error e -> failwith e
for name, _, pages in stories do
  for before, page in List.pairwise pages do
    if page.Number > starts[name] then
      let party = (Evolve.ofPages pages).Party
      let hurt = page.Events |> List.choose (function Damaged(who, n, _, _, _) when List.contains who party -> Some $"{Id.character who} {n}" | _ -> None)
      let stage = before.Plotted |> Option.bind _.Danger |> Option.map (fun d -> $"{d.Stage}")
      if page.Round.IsNone && not hurt.IsEmpty then printfn "HURT %s p%d stage %A %A | %A" name page.Number stage hurt (page.Requested |> List.filter _.IsDamage)
      if page.Events |> List.exists _.IsFightBegan && page.Round.IsSome then
        printfn "PARTY %s p%d stage %A | %s | %s" name page.Number stage page.Input (page.Actions |> List.map (fun a -> $"{Id.character a.Actor}: {a.Kind}".Replace("\n"," ")) |> String.concat " ; ")
