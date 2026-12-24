// #406: the pool of saved creatures that two blind readers label (offline, no model).
// Usage: dotnet fsi spikes/stat-blocks-367/pool.fsx <runs folder> <out folder>
// Writes texts.jsonl (what a reader sees) and blocks.jsonl (the block each got: never shown to a reader).
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let made =
    Directory.EnumerateFiles(runs, "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.sort
    |> Seq.toArray
    |> Array.Parallel.collect (fun path ->
        match Images.readSet path with
        | Error _ -> [||]
        | Ok set ->
            set
            |> List.collect (fun (_, _, pages) -> pages |> List.filter (fun page -> page.Number > 0) |> List.collect _.Events)
            |> List.choose (function CharacterCreated one when one.Kind = NonPlayer && one.StatBlock.IsSome -> Some one | _ -> None)
            |> List.toArray)
    |> Array.distinctBy (fun one -> one.Name, one.Visual)

// A fixed shuffle, so the pool is the same each time.
let hash (text: string) = text |> Seq.fold (fun (sum: uint64) letter -> (sum ^^^ uint64 letter) * 1099511628211UL) 14695981039346656037UL
let shuffled = made |> Array.sortBy (fun one -> hash (one.Name + "|" + one.Visual))

let people = set [ "commoner"; "bandit"; "bandit-captain"; "cultist"; "guard"; "noble"; "priest-acolyte"; "scout" ]
let rare = Regex(@"armou?r that|suit of|empty|hollow|automaton|clockwork|construct|golem|mechanical|statue|stone|limbs|legs|spider|insect|crab|octop|tentac|serpent|snake|eel|shark|seal|hound|dog|spirit|ghost|translucent|spectral|wight|ghoul|claws|scales|reptil|slime|ooze|sludge|swarm|bear|troll|giant|wing|feather|dragon|bird|gull|shadow that|smoke", RegexOptions.IgnoreCase)
let creature (one: Character) = not (people.Contains one.StatBlock.Value)

/// At most three of one name, so a common one does not fill the pool.
let take count (from: Character array) =
    from |> Array.groupBy (fun one -> Names.nameKey one.Name) |> Array.collect (snd >> Array.truncate 3) |> Array.sortBy (fun one -> hash (one.Visual + one.Name)) |> Array.truncate count

let odd = shuffled |> Array.filter (fun one -> rare.IsMatch(one.Visual + " " + one.Name)) |> take 190
let left = shuffled |> Array.except odd
let common = left |> Array.filter creature |> take 80
let persons = left |> Array.except common |> Array.filter (creature >> not) |> take 60

let pool = Array.concat [ odd; common; persons ] |> Array.sortBy (fun one -> hash (one.Name + one.Visual + "order"))
Directory.CreateDirectory out |> ignore
let keys = Srd.statBlocks |> List.map _.Key |> Set.ofList

pool
|> Array.mapi (fun index one ->
    // A concept that is only a key would tell the reader the block.
    let concept = if keys.Contains(one.Concept.Trim().ToLowerInvariant().Replace(' ', '-')) then "" else one.Concept
    JsonSerializer.Serialize {| Id = index + 1; Name = one.Name; Concept = concept; Look = one.Visual |})
|> fun lines -> File.WriteAllLines(Path.Combine(out, "texts.jsonl"), lines)

pool
|> Array.mapi (fun index one -> JsonSerializer.Serialize {| Id = index + 1; Block = one.StatBlock.Value; Concept = one.Concept; Attitude = string one.Attitude; Pronouns = one.Pronouns |> Option.map string |> Option.defaultValue "" |})
|> fun lines -> File.WriteAllLines(Path.Combine(out, "blocks.jsonl"), lines)

printfn $"{made.Length} creatures with a block on record; pool {odd.Length} + {common.Length} + {persons.Length}"
