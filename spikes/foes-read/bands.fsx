// The creatures that the saved answers of the two blind runs make, then the band rule on each: who becomes several?
// dotnet fsi spikes/foes-read/bands.fsx <runs folder>. No model.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.Abstractions.dll"

open System.IO
open RPGGen.Engine
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]

for run, set in [ "20261231-091519-whom-blind", "blind"; "20261231-101615-whom-blind-2", "blind-2" ] do
    let engine =
        Shared.create (Cassette.httpClient (Cassette.Replay(Path.Combine(runs, run, "replies")))) Llm.defaults

    for item in WhomSet.load (Path.Combine(__SOURCE_DIRECTORY__, $"../../evals/whom/{set}.json")) do
        if item.Label = "new" then
            let world = WhomSet.world item

            let blows: PlannedAction list =
                item.Blows
                |> List.map (fun (actor, intent) ->
                    { Actor = CharacterId(actor.ToLowerInvariant())
                      Intent = intent
                      Kind = Attack(CharacterId "quillon-vetch", None) })

            let pages =
                [ { WhomSet.start item with
                      Events = []
                      Narration = item.Page } ]

            let said =
                (WhomStep.settle engine 7UL Encounter.defaultTier pages world item.Input blows blows CancellationToken.None)
                    .GetAwaiter()
                    .GetResult()

            let now = Evolve.fold world said.Events
            let gathered = Combat.gathering (Some StoryDifficulty.Hard) 7UL 1 pages true now said.Actions
            let after = Evolve.fold now gathered

            for event in said.Events do
                match event with
                | CharacterCreated foe ->
                    let count =
                        match after.Bands with
                        | [ band ] ->
                            World.bandMembers band
                            |> List.map (World.characterName after)
                            |> String.concat ", "
                            |> sprintf "SEVERAL (%s) hung back %b" 
                            |> fun told -> told band.HungBack
                        | _ -> "one"

                    printfn $"{set} {item.Id} | {foe.Name} ({foe.StatBlock |> Option.defaultValue System.String.Empty}) | {count}\n    look: {foe.Visual}\n    page: {item.Page}\n"
                | _ -> ()
