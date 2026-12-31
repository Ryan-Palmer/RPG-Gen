/// #502: the question alone, on every different saved line on which `Sought.find` speaks. NEEDS THE GPU: only through .run/gpu.sh
///   dotnet fsi spikes/where-we-are/ask.fsx <runs> <out.tsv>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

let cases =
    [ for turn in Saved.stories runs |> Seq.collect Saved.turns do
          if turn.Before.Combat.IsNone then
              let players = PlayersView.world turn.Earlier turn.Before
              match Sought.find turn.Earlier players turn.Page.Input with
              | Some name -> turn, players, name
              | None -> () ]
    |> List.distinctBy (fun (turn, _, _) -> turn.Page.Input)

for turn, players, name in cases do
    let sought, _ = (SoughtStep.judge engine turn.Earlier players turn.Page.Input CancellationToken.None).Result
    let said = match sought with None -> "SAME" | Some(Sought.MayBeNear _) -> "NEW" | Some(Sought.NotHere _) -> "NO"
    File.AppendAllText(out, $"{said}\t{name}\t{World.placeName players players.PartyLocation}\t{turn.Page.Input}\n")
printfn $"{cases.Length} asked"
