// #498, section 6, T1 to T6: the arrival page of each spot, played again by the build whose spikes folder this is. NEEDS THE GPU: only
// through .run/gpu.sh. dotnet fsi spikes/told-there-498/play.fsx <spots.json> <out folder> <arm-play> <from> <count>
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

// What the build before the change has no type for is left out: this file runs on both.
type Spot = { Id: string; Run: string; Scenario: string; Page: int; Place: string }

let runs = "I:/Repos/RPGGen/evals/runs"
let file, out, arm = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let from, count = int fsi.CommandLineArgs[4], int fsi.CommandLineArgs[5]
let spots: Spot list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
Directory.CreateDirectory out |> ignore
let engine = { Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults with Notebook = true }

for spot in spots |> List.skip from |> List.truncate count do
    try
        let story = Store.load (Store.StoriesRoot(Path.Combine(runs, spot.Run, "stories"))) spot.Scenario |> Result.defaultWith failwith
        let earlier, rest = story.Pages |> List.partition (fun page -> page.Number < spot.Page)
        let world = Evolve.ofPages earlier
        let toward = world.Locations.Values |> Seq.find (fun place -> place.Name = spot.Place)
        let sent = { Shared.PlayerTurn.first rest.Head.Input with Answering = true; Toward = Some toward.Id }

        match (Pipeline.turnOrAsk engine story.Header earlier sent ignore CancellationToken.None).Result with
        | Ok(Shared.Written page) ->
            File.WriteAllText(Path.Combine(out, $"{spot.Id}-{arm}.json"), Json.serialize page)
            let after = Evolve.ofPages (earlier @ [ page ])
            printfn "%s %s: there %b, asked %A" spot.Id arm (after.PartyLocation = toward.Id) (page.Timings |> Map.tryFind "toldcheck")
        | other -> printfn "%s %s: no page, %.150A" spot.Id arm other
    with error -> printfn "%s %s: failed, %s" spot.Id arm error.Message
