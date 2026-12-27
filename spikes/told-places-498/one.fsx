#r "../../.run/told498/bin/RPGGen.Core.dll"
#r "../../.run/told498/bin/RPGGen.Engine.dll"
#r "../../.run/told498/bin/RPGGen.Eval.dll"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let args = fsi.CommandLineArgs
let pages =
    File.ReadLines $"I:/Repos/RPGGen/evals/runs/{args[1]}/pages.jsonl"
    |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
    |> Seq.filter (fun s -> s.Scenario = args[2]) |> Seq.map _.Page |> Seq.toList
for n in int args[3] .. int args[4] do
    let page = pages[n]
    let world = Evolve.ofPages (List.truncate (n + 1) pages)
    printfn "=== p%d at %s | input: %s\n%s\n-- summary: %s\n-- beat: %s\n-- events: %A\n-- rejected: %A" n world.Locations[world.PartyLocation].Name page.Input page.Narration page.Summary page.Beat page.Events page.Rejected
let world = Evolve.ofPages (List.truncate (int args[4]) pages)
printfn "PLACES %A\nLORE %A\nFACTS %A" [ for l in world.Locations.Values -> l.Name, l.Description, l.Tags ] world.Lore world.Facts
