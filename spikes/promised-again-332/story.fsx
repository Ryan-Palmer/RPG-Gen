// #332: the pages of one saved story, input, accepted ops and refusals. dotnet fsi story.fsx <pages.jsonl> <scenario> <seed>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
let args = fsi.CommandLineArgs
for line in File.ReadLines args[1] do
    let saved = (JsonDocument.Parse line).RootElement
    if saved.GetProperty("Scenario").GetString() = args[2] && string (saved.GetProperty "Seed") = args[3] then
        match Json.deserialize<Page>(saved.GetProperty("Page").GetRawText()) with
        | Ok page ->
            printfn "\np%d > %s" page.Number page.Input
            for event in Evolve.pageEvents page do
                match event with
                | QuestStarted _ | QuestEnded _ | QuestNoted _ | PromiseMade _ | PromiseKept _ | PartyMoved _ -> printfn "   %s" ((Json.serialize event)[..260])
                | _ -> ()
            for rejection in page.Rejected do printfn "   REFUSED %s" ((Json.serialize rejection)[..300])
        | Error error -> printfn "%A" error
