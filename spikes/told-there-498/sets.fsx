// #498, section 6: the two sets of arrivals and their label sheets. dotnet fsi spikes/told-there-498/sets.fsx <arrivals.json> <out>
#load "../refs.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine

type Case =
    { Id: string; Run: string; Scenario: string; Page: int; Place: string; About: string; Input: string
      Event: bool; Road: bool; First: bool; Lines: ToldPlace.Telling list; Told: string }

let file, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let cases: Case list = File.ReadAllText file |> Json.deserialize |> Result.defaultWith failwith
let order (case: Case) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes $"498-6 {case.Run} {case.Scenario} {case.Page}"))
let isRead (case: Case) = case.Run.StartsWith "20261229" && (case.Run.Contains "play-29" || case.Run.Contains "-365-")
let fits (case: Case) = not case.Event && not case.Road && case.Input.StartsWith "We go" && not case.Lines.IsEmpty

let pick count (chosen: Case list) =
    chosen
    |> List.sortBy order
    |> List.groupBy (fun case -> case.Run, case.Scenario)
    |> List.collect (snd >> List.truncate 2)
    |> List.sortBy order
    |> List.truncate count

let said (telling: ToldPlace.Telling) =
    match telling.By with
    | Some who -> $"{who} said: \"{telling.Says}\""
    | None -> telling.Says

for name, set in
    [ "tuning", cases |> List.filter (fun case -> fits case && isRead case) |> pick 40
      "unseen", cases |> List.filter (fun case -> fits case && not (isRead case)) |> pick 60 ] do
    File.WriteAllText(Path.Combine(out, name + ".json"), Json.serialize set)
    File.WriteAllText(
        Path.Combine(out, name + ".md"),
        String.concat "\n"
            [ for case in set do
                  yield $"## {case.Id}\nThe heroes now come to {case.Place}: {case.About}\n"
                  for index, telling in List.indexed case.Lines do yield $"{index + 1}. {said telling}"
                  yield "" ])
    printfn "%s: %d from %d stories, %d lines" name set.Length (set |> List.distinctBy (fun case -> case.Run, case.Scenario) |> List.length) (set |> List.sumBy _.Lines.Length)
