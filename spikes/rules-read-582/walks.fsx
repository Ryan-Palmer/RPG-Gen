// #582: which saved moves TimeTold (this build) would make longer than they were. No model.
//   dotnet build src/RPGGen.Eval, then: dotnet fsi spikes/rules-read-582/walks.fsx
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
type Line = { Scenario: string; Seed: int; Page: Page }
let minutes events = events |> List.sumBy (function TimeAdvanced count -> count | SecondsPassed seconds -> seconds / 60 | _ -> 0)
let mutable pages = 0
let mutable moves = 0
for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun run -> not (run.Contains "sheet-2-") && String.Compare(Path.GetFileName run, "20261220") > 0 && File.Exists(Path.Combine(run, "pages.jsonl"))) do
    let lines = File.ReadAllLines(Path.Combine(run, "pages.jsonl")) |> Array.filter ((<>) "") |> Array.choose (fun line -> try Json.deserialize<Line> line |> Result.toOption with _ -> None)
    for story, lines in lines |> Array.groupBy (fun line -> $"{line.Scenario}-{line.Seed}") do
        let mutable world = Evolve.empty
        for line in lines do
            let page = line.Page
            let events = Evolve.pageEvents page
            pages <- pages + 1
            let rested = events |> List.exists _.IsLongRestEnded || page.Actions |> List.exists _.Kind.IsTakeRest
            match page.Requested |> List.filter _.IsMoveParty, events |> List.exists _.IsPartyMoved with
            | [ MoveParty place ], true when not rested && not (events |> List.exists _.IsRoadTaken) ->
                moves <- moves + 1
                let was = minutes events
                let told = TimeTold.pageTime world page.Input false page.Requested (Minutes (max 1 was)) |> minutes
                if told > max 1 was then
                    let direct = world.Ways |> List.exists (fun way -> way.Joins world.PartyLocation place)
                    printfn "%s %s p%d %s: %d -> %d | %s" (Path.GetFileName run) story page.Number (if direct then "one way" elif (Evolve.fold world events).Locations[world.PartyLocation].Exits |> List.exists (fun exit -> exit.To = place) then "NEWWAY" else "MANY") was told (page.Input + " >> " + world.Locations[world.PartyLocation].Name + " -> " + world.Locations[place].Name + " >> " + page.Beat.Substring(0, min 330 page.Beat.Length))
            | _ -> ()
            world <- try Evolve.fold world events with _ -> world
printfn "%d pages, %d moves" pages moves
