// #498, section 7: the last set. dotnet fsi spikes/told-there-498/sets-2.fsx <arrivals-2.json> <folder with tuning.json, unseen.json>
#load "../refs.fsx"
open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine

type Case =
    { Id: string; Run: string; Scenario: string; Page: int; Place: string; About: string; Input: string
      Event: bool; Road: bool; First: bool; Lines: ToldPlace.Telling list; Told: string }

let file, folder = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let read path : Case list = File.ReadAllText path |> Json.deserialize |> Result.defaultWith failwith
let order (case: Case) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes $"498-7 {case.Run} {case.Scenario} {case.Page}"))
let story (case: Case) = case.Run, case.Scenario
let tuned = read (Path.Combine(folder, "tuning.json"))
let asked = read (Path.Combine(folder, "unseen.json"))
let tunedStories = tuned |> List.map story |> Set.ofList
let askedStories = asked |> List.map story |> Set.ofList
let askedPages = asked |> List.map (fun case -> story case, case.Page) |> Set.ofList

let fits =
    read file
    |> List.filter (fun case -> not case.Event && not case.Road && case.Input.StartsWith "We go" && not case.Lines.IsEmpty)
    |> List.filter (fun case -> not (tunedStories.Contains(story case)) && not (askedPages.Contains(story case, case.Page)))
    |> List.sortBy order

let fresh, others = fits |> List.partition (story >> askedStories.Contains >> not)
let filled = others |> List.groupBy story |> List.collect (snd >> List.truncate 3) |> List.sortBy order
let set = fresh @ List.truncate (120 - fresh.Length) filled |> List.sortBy order

let said (telling: ToldPlace.Telling) =
    match telling.By with
    | Some who -> $"{who} said: \"{telling.Says}\""
    | None -> telling.Says

File.WriteAllText(Path.Combine(folder, "last.json"), Json.serialize set)
File.WriteAllText(
    Path.Combine(folder, "last.md"),
    String.concat "\n"
        [ for case in set do
              yield $"## {case.Id}\nThe heroes now come to {case.Place}: {case.About}\n"
              for index, telling in List.indexed case.Lines do yield $"{index + 1}. {said telling}"
              yield "" ])
printfn "%d, of them %d from stories not used before; %d stories, %d lines" set.Length fresh.Length (set |> List.distinctBy story |> List.length) (set |> List.sumBy _.Lines.Length)
