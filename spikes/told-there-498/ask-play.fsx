// #498, section 6: the frozen question on a set, through play's own step. NEEDS THE GPU: only through .run/gpu.sh.
// dotnet fsi spikes/told-there-498/ask-play.fsx <set.json> <out.tsv>   (rows as ask.fsx writes them: case, line or 0, 0 or 1)
#load "../refs.fsx"
open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Case = { Id: string; Place: string; About: string; Lines: ToldPlace.Telling list }

let file, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let cases: Case list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults
File.WriteAllText(out, "")

for case in cases do
    let clock = Diagnostics.Stopwatch.StartNew()
    let place: Location =
        { Id = LocationId "x"; Name = case.Place; Description = case.About; Visual = ""; Exits = []; Tags = Set.empty }
    let found, calls = (ToldPlaceStep.pick (ToldPlaceStep.asker engine) place case.Lines CancellationToken.None).Result
    let line = found |> Option.map (fun telling -> 1 + List.findIndex ((=) telling) case.Lines) |> Option.defaultValue 0
    File.AppendAllText(out, $"{case.Id}\t{line}\t{(if line = 0 then 1 else 0)}\t{calls.Length}\t{clock.Elapsed.TotalSeconds:F1}\n")
printfn "%d cases" cases.Length
