/// #582: is a farewell read as "stays here"? The tuning lines of #604, each put through the two questions as play does.
///   dotnet fsi spikes/stays-582/partings.fsx     Gemma, through gpu.sh; prints ids and answers
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Line =
    { Id: string
      Kind: string
      Name: string
      IsAnimal: bool
      Party: string list
      Input: string }

let lines =
    Json.deserialize<Line list>(File.ReadAllText "spikes/parting-604/tune.json")
    |> Result.defaultWith (fun error -> failwith $"{error}")

let start =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "%A")
    |> Evolve.fold Evolve.empty

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

for line in lines |> List.filter (_.IsAnimal >> not) do
    let id = CharacterId "tested"

    let companion =
        { start.Characters[CharacterId "bram"] with
            Id = id
            Name = line.Name.Split(" the ")[0]
            Joined = Some start.Clock }

    let world = Evolve.fold start [ CompanionJoined companion ]
    let clock = Diagnostics.Stopwatch.StartNew()
    let stays, _ = (Interpret.staysHere engine [] world line.Input CancellationToken.None).Result
    let seconds = clock.Elapsed.TotalSeconds
    let sent, _ = (CompanionStep.sentAway engine world line.Input CancellationToken.None).Result
    printfn $"{line.Id} {line.Kind}: waits {not stays.IsEmpty} in {seconds:F2} s, sent away {not sent.IsEmpty}"
