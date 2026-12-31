// The saved answers of gold-03 and of #490's haggles through this build's rule: is the price question put, and what goes from the answer? No model.
// dotnet fsi spikes/haggle-only/replay.fsx <runs folder> <run>...
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for run in Array.skip 2 fsi.CommandLineArgs do
    for line in File.ReadLines(Path.Combine(fsi.CommandLineArgs[1], run, "outcomes.jsonl")) do
        let outcome = JsonDocument.Parse(line).RootElement
        let id = outcome.GetProperty("Id").GetString()

        if id = "gold-03" || id.StartsWith("hag-") || id.StartsWith("take-") then
            let scene = outcome.GetProperty("Scene").GetString()
            let world = Evolve.ofPages [ (MechanicsScenes.scene scene).Page ]
            let pages = outcome.GetProperty "Pages"

            let page =
                match Json.deserialize<Page> (pages[0].GetRawText()) with
                | Ok page -> page
                | Error error -> failwith error

            // As read for gold-03: a reward, of the widow. Of the others only the roll counts here.
            let want, person =
                if id = "gold-03" then Some Asked.Want.Reward, Some(CharacterId "widow-marta") else None, None

            let reply =
                World.present world
                |> List.tryPick (fun one ->
                    let said = Regex.Match(page.Beat, Regex.Escape one.Name + @" says: [“""](?<words>[^”""]*)")
                    if said.Success then Some { Who = ReplierId(Id.character one.Id); Says = said.Groups["words"].Value } else None)

            let isPut = OnlyAsks.mayAsk world want person page.Actions
            let wasSure = page.Timings |> Map.tryFind "priceonly" = Some 1.0
            let _, gone = OnlyAsks.withoutDeal world reply page.Requested
            let gone = if wasSure || id = "gold-03" then gone else []
            printfn "%s" ((sprintf "%s %s | put %b | was sure %b | goes %A" run id isPut wasSure gone).Replace("\n", " "))
