// #400, #399: the frozen fight sets, from the fights #357 did not read (no model). Usage:
//   dotnet fsi spikes/round-pages-400/sets.fsx <list.tsv of saved.fsx list> <chosen.tsv> <scenarios folder>
// A scenario starts at the page before a fight and has the player's saved words for its first six rounds.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error
let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let list, chosen, out = args[0], args[1], args[2]
let cells path = File.ReadAllLines path |> Array.toList |> List.map _.Split('\t') |> List.filter (fun row -> row.Length > 8)
let read = cells chosen |> List.map (fun row -> row[2], row[3]) |> Set.ofList
let scripted = set [ "bell-bandits"; "compass-wolves"; "greyhollow-goblins" ]

type Saved = { Run: string; Scenario: string; Seed: int; First: int; Last: int }

let savedOf (row: string array) at =
    { Run = row[at]; Scenario = row[at + 1]; Seed = int row[at + 2]; First = int row[at + 3]; Last = int row[at + 4] }

/// The page to play on from and the words, or None when no whole round is left to play.
let start (fight: Saved) =
    let pages =
        get (Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", fight.Run, "pages.jsonl")))
        |> List.pick (fun (scenario, seed, pages) -> if scenario = fight.Scenario && seed = fight.Seed then Some pages else None)

    let first = pages |> List.find (fun page -> page.Number = fight.First)
    let from = if first.Round.IsSome then fight.First - 1 else fight.First

    let words =
        pages |> List.filter (fun page -> page.Number > from && page.Number <= fight.Last && page.Round.IsSome) |> List.map _.Input |> List.truncate 6

    if words.Length < 2 || from < 0 then None else Some(from, words, pages[0].Events |> List.pick (function StoryBegan(bible, _) -> Some bible.Title | _ -> None))

let opening (scenario: string) (title: string) =
    Samples.scenarioOpenings |> Map.toList |> List.tryPick (fun (key, spec) -> if spec.Bible.Title = title then Some key else None) |> Option.defaultWith (fun () -> failwith $"{scenario}: {title}")

let write folder (fights: Saved list) =
    let folder = Path.Combine(out, folder)
    Directory.CreateDirectory folder |> ignore

    fights
    |> List.iteri (fun index fight ->
        let from, words, title = (start fight).Value
        let options = JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)
        let text =
            JsonSerializer.Serialize(
                {| opening = opening fight.Scenario title
                   from = {| Page = from; Run = fight.Run; Scenario = fight.Scenario; Seed = fight.Seed |}
                   untilFightEnds = true
                   script = words |},
                options)
        File.WriteAllText(Path.Combine(folder, $"fight-{index + 1:D2}.json"), text.Replace("\r", "") + "\n"))

    printfn $"{folder}: {fights.Length} fights, {fights |> List.sumBy (fun fight -> let _, words, _ = (start fight).Value in words.Length)} rounds of words"

/// A fixed shuffle.
let shuffled (fights: Saved list) =
    fights |> List.sortBy (fun fight -> Rng.forKey 400UL fight.First $"{fight.Run} {fight.Scenario} {fight.Seed}" |> _.Next(1000000))

let unread =
    cells list
    |> List.map (fun row -> savedOf row 0)
    |> List.filter (fun fight -> not (read.Contains(fight.Scenario, string fight.Seed)) && not (scripted.Contains fight.Scenario))
    |> shuffled
    |> List.filter (start >> Option.isSome)

let firstOf = List.distinctBy _.Scenario
let rounds = firstOf unread
let used = rounds |> List.map (fun fight -> fight.Scenario, fight.Seed) |> Set.ofList
let aims = unread |> List.filter (fun fight -> not (used.Contains(fight.Scenario, fight.Seed))) |> List.distinctBy (fun fight -> fight.Scenario, fight.Seed) 
write "rounds" rounds
write "rounds-aims" aims

/// The study's own fights in which both readers found a round page that misses or mistells a result: the wording is tuned on these.
let faulty =
    set [ "f02"; "f03"; "f05"; "f08"; "f09"; "f11"; "f12"; "f14"; "f15"; "f16"; "f17"; "f21"; "f22"; "f23"; "f25"; "f30"; "f31"; "f34"; "f35"; "f40"; "f42"; "f44"; "f48" ]

cells chosen
|> List.filter (fun row -> faulty.Contains row[0])
|> List.map (fun row -> savedOf row 1)
|> List.filter (start >> Option.isSome)
|> List.truncate 10
|> write "rounds-tune"
