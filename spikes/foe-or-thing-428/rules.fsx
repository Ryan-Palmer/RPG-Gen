// #428, no model: what three code rules would do to blows the step turned from a living foe into a thing.
//   present: an attack on a present foe always stays an attack
//   named:   it stays an attack when the player's words name the foe
//   owner:   as named, but a foe named only as an owner ("the bandit's cudgel") does not count
// Build src/RPGGen.Eval first. dotnet fsi spikes/foe-or-thing-428/rules.fsx <runs folder>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let runs = fsi.CommandLineArgs[1]
let labelled = Path.Combine(__SOURCE_DIRECTORY__, "../../evals/labelled")

let named name id words = Cues.namesSomeone name id words
let withoutOwners (words: string) = Regex.Replace(words, @"\b[\w-]+['’]s\b", " ")

let rules =
    [ "present", (fun _ _ _ -> true)
      "named", named
      "owner", (fun name id words -> named name id (withoutOwners words)) ]

let verdicts name id words =
    rules |> List.map (fun (rule, stays) -> $"""{rule}={if stays name id words then "attack" else "thing"}""") |> String.concat " "

// 1. The saved flips on a hostile who is here (count.fsx), by the line, with what the player meant (read by hand).
let flips =
    [ "goblin helmet toss", 6, "attack", "Goblin Lookout", "goblin-lookout", "Pip tosses a rusted helmet down the stair so the goblin turns to look, then shoots it with his longbow."
      "scraping sound", 2, "attack", "Shadowy Scavenger", "shadowy-scavenger", "Hilde swings her weapon toward the scraping sound while Pip scrambles to raise his torch to illuminate the threat."
      "dodging sparks", 1, "no blow", "Rusted Scavengers", "rusted-scavengers", "The party is currently in a chaotic skirmish with the Rusted Scavengers amidst flying scrap and blue sparks. Hilde has just thrown a shield and Pip is chasing lightning with his tongue."
      "skull", 6, "thing", "Goblin Lookout", "goblin-lookout", "Pip bowls a skull down the stair, trying to keep it bouncing down the middle, then draws and shoots at it before the dark swallows it."
      "helmet over the gate", 2, "thing", "Goblin Lookout", "goblin-lookout", "Hilde pitches a rusty helmet as high over the gate as she can, and Pip tries to put an arrow through it at the top of its flight"
      "masonry", 1, "thing", "Goblin Lookout", "goblin-lookout", "Hilde bowls a chunk of masonry down the slope and shatters it with her warhammer as it bounces past."
      "cudgel (b13)", 2, "thing", "Bandit", "bandit", "Bram isn't out to kill anyone. He chops at the bandit's cudgel, meaning to split it in two." ]

printfn "== saved flips on a living foe"
for line, count, meant, name, id, words in flips do
    printfn $"  {count}x {line}: meant {meant}; {verdicts name id words}"

for rule, stays in rules do
    let score meaning wanted =
        flips |> List.filter (fun (_, _, meant, _, _, _) -> meant = meaning)
        |> List.sumBy (fun (_, count, _, name, id, words) -> if stays name id words = wanted then count else 0)
    printfn $"""  {rule}: attacks saved {score "attack" true} of 8; things lost {score "thing" true} of 11"""

// 2. #314's lines put through the attack step with the target forced onto a foe; every one is meant for a thing.
for set, run in [ "interpreter-blows", "20261222-184011-314-seen-1"; "interpreter-blows-blind", "20261223-105305-314-blind" ] do
    let items = BlowSet.load (Path.Combine(labelled, set + ".json")) |> List.map (fun item -> item.Id, item) |> Map.ofList

    let rows =
        File.ReadLines(Path.Combine(runs, run, "outcomes.jsonl"))
        |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement)
        |> Seq.filter (fun row -> row.GetProperty("Kind").GetString() = "thing" && row.GetProperty("Forced").GetString() = "Foe")
        |> Seq.map (fun row -> string (row.GetProperty("Id").GetString()), row.GetProperty("Outcome").GetString() = "played")
        |> Seq.toList

    printfn $"\n== {set}, target forced onto a foe: played {rows |> List.filter snd |> List.length} of {rows.Length} today"

    for rule, stays in rules do
        let lost =
            rows
            |> List.filter (fun (id, played) ->
                let item = items[id]
                let foe = (BlowSet.foe item).Value
                played && stays foe.Name (Id.character foe.Id) item.Input)

        let lines = lost |> List.map (fst >> fun id -> $"{id} {items[id].Shape}") |> List.distinct |> String.concat ", "
        printfn $"  {rule}: {rows.Length - (rows |> List.filter (snd >> not) |> List.length) - lost.Length} of {rows.Length} still played; lost: {lines}"

    for item in items |> Map.toList |> List.map snd |> List.filter (fun item -> item.Kind = "thing" && item.Shape = "held") do
        printfn $"  {item.Id}: {item.Input}"
