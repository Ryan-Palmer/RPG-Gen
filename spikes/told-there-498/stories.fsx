// #498: the newest builds' stories (29 December), as the readers get them: dotnet fsi spikes/told-there-498/stories.fsx <out>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore

let stories =
    Directory.GetDirectories(runs, "20261229-*")
    |> Array.toList
    |> List.filter (fun run ->
        let name = Path.GetFileName run
        (name.Contains "play-29" || name.Contains "-365-") && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> List.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (fun ((scenario, _), saved) -> Path.GetFileName run, scenario, saved |> List.map _.Page |> List.sortBy _.Number))
    |> List.filter (fun (_, scenario, pages) -> pages.Length >= 16 && pages.Head.Number = 0 && not (scenario.StartsWith "slate"))
    |> List.distinctBy (fun (_, _, pages) -> pages |> List.map _.Narration |> List.truncate 3)

for index, (run, scenario, pages) in List.indexed stories do
    let key = sprintf "N%02d" (index + 1)
    File.WriteAllText(Path.Combine(out, key + ".md"), String.concat "\n\n" [ for page in pages -> $"[page {page.Number}] The player writes: {page.Input}\n\n{page.Narration}" ])
    let worlds = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty |> List.tail
    File.WriteAllText(
        Path.Combine(out, key + ".log.txt"),
        String.concat "\n"
            [ for page, world in List.zip pages worlds do
                  yield $"== p{page.Number} at {world.Locations[world.PartyLocation].Name} | rolls {page.Rolls.Length} | {page.Input}"
                  yield $"  beat: {page.Beat}"
                  for event in Evolve.pageEvents page do
                      match event with
                      | LoreAdded text -> yield $"  lore: {text}"
                      | FactSet(name, value) -> yield $"  fact: {name} = {value}"
                      | LocationCreated place -> yield $"  place: {place.Name}: {place.Description}"
                      | PartyMoved(place, _) -> yield $"  moved: {world.Locations[place].Name}"
                      | CharacterCreated who -> yield $"  person: {who.Name}: {who.Description} at %A{who.Location}"
                      | ItemCreated item -> yield $"  item: {item.Name} %A{item.Holder}"
                      | _ -> () ])
    printfn "%s %s %s %d pages" key run scenario pages.Length
