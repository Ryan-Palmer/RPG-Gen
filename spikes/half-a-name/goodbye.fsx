// The parting question on four saved lines that half a name now reaches, three times each, as play asks it
// (docs/design/companions-wait.md section 3). Gemma, through gpu.sh:
//   dotnet fsi spikes/half-a-name/goodbye.fsx <stories folder>
#load "../refs.fsx"

open System
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults

let load id =
    Store.load (Store.StoriesRoot fsi.CommandLineArgs[1]) id |> Result.defaultWith failwith

let main = load "20261231-072548-the-drowned-bell"
let fork = load "20261231-075327-the-drowned-bell-another-telling"

for name, story, number, wanted in
    [ "47", main, 47, true
      "fork 55", fork, 55, true
      "37", main, 37, false
      "55", main, 55, false ] do
    let world = Evolve.ofPages (List.truncate number story.Pages)
    let input = story.Pages[number].Input

    for time in 1..3 do
        for person in CompanionCheck.maySend world input do
            let answer = (CompanionStep.askSent engine world input person CancellationToken.None).Result
            let sent = CompanionCheck.isYes answer.Odds
            let mark = if sent = wanted then "right" else "WRONG"
            let odds = answer.Odds |> List.map (fun one -> $"%A{one |> Option.map Map.toList}") |> String.concat " "
            printfn $"{mark} page {name} time {time}, {person.Name}: sent {sent}; {odds}"
