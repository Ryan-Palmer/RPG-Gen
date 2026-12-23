// #346: which creatures saved fights really use, and how those fights went (offline, no model).
// Usage: dotnet fsi spikes/creature-abilities-346/survey.fsx <file listing pages.jsonl paths>
// Prints counts only, never a story's text.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

type Fight =
    { Scripted: bool // a scenario of evals/scenarios/combat: written with its foes, so it says nothing about play
      Foes: string list
      Level: int
      Party: int
      Rounds: int
      End: string
      Downs: int
      Deaths: int }

let scripted = set [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ]

let fightsOf (scenario: string) (pages: Page list) =
    let step (world: World, current: Fight option, finished: Fight list) (event: Event) =
        let after = Evolve.evolve world event
        let isHero id = world.Party |> List.contains id

        match event, current with
        | FightBegan combat, _ ->
            let foes =
                combat.Order
                |> List.filter (fun one -> one.Side = FoeSide)
                |> List.map (fun one -> after.Characters[one.Id].StatBlock |> Option.defaultValue "(none)")

            let fight =
                { Scripted = scripted.Contains scenario
                  Foes = foes
                  Level = Harm.partyLevel after
                  Party = after.Party.Length
                  Rounds = 1
                  End = "still running"
                  Downs = 0
                  Deaths = 0 }

            after, Some fight, (Option.toList current) @ finished
        | RoundBegan round, Some fight -> after, Some { fight with Rounds = round }, finished
        | LifeChanged(who, Down), Some fight when isHero who -> after, Some { fight with Downs = fight.Downs + 1 }, finished
        | LifeChanged(who, Dead), Some fight when isHero who -> after, Some { fight with Deaths = fight.Deaths + 1 }, finished
        | FightEnded how, Some fight -> after, None, { fight with End = string how } :: finished
        | _ -> after, current, finished

    let _, current, finished = pages |> List.collect _.Events |> List.fold step (Evolve.empty, None, [])
    Option.toList current @ finished

let results =
    File.ReadAllLines(Array.last fsi.CommandLineArgs)
    |> Array.filter (fun path -> not (path.Contains "/stories/"))
    |> Array.Parallel.map (fun path ->
        match Images.readSet path with
        | Error error -> Error path
        | Ok set ->
            set
            |> List.collect (fun (scenario, seed, pages) ->
                try fightsOf scenario pages with _ -> [])
            |> Ok)

let fights = results |> Array.toList |> List.collect (function Ok fights -> fights | Error _ -> [])
printfn $"{results.Length} runs, {results |> Array.filter _.IsError |> Array.length} unreadable, {fights.Length} fights"

for scripted, group in fights |> List.groupBy _.Scripted do
    printfn ""
    printfn $"""== {(if scripted then "scripted combat scenarios" else "other stories")}: {group.Length} fights"""

    let table title key = 
        printfn $"-- {title}"
        for name, count in group |> List.collect key |> List.countBy id |> List.sortByDescending snd |> List.truncate 20 do
            printfn $"{count, 6}  {name}"

    table "fights with at least one" (fun fight -> List.distinct fight.Foes)
    table "foes" _.Foes
    table "line-up" (fun fight -> [ fight.Foes |> List.countBy id |> List.sort |> List.map (fun (name, count) -> $"{count} {name}") |> String.concat " + " ])
    table "end" (fun fight -> [ fight.End ])
    table "level, party" (fun fight -> [ $"level {fight.Level}, {fight.Party} heroes" ])
    printfn $"mean rounds {group |> List.averageBy (fun fight -> float fight.Rounds):F1}, downs {group |> List.sumBy _.Downs}, deaths {group |> List.sumBy _.Deaths}"
