// #402: fights lost at Gentle and at Normal, with the same foes and with each one's own budget. Core alone, no model, two
// threads. Build first, then: dotnet fsi spikes/gentle-402/compare.fsx [seeds a line-up]
#load "../fight-study-357/play.fsx"

open RPGGen.Core
open Play

let seeds =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | [ count ] -> int count
    | _ -> 40

let parties =
    [ 1, 1, allClasses |> List.map List.singleton
      2, 1, [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ]; [ "barbarian"; "bard" ] ]
      2, 3, [ [ "fighter"; "cleric" ]; [ "rogue"; "wizard" ]; [ "barbarian"; "bard" ] ] ]

/// `Play.withFoes` with a name of its own for each foe: Core now takes "warrior-infantry 1" for the "warrior-infantry 0"
/// already there.
let stand (foes: string list) (world: World) =
    List.zip foes (List.truncate foes.Length [ "Ash"; "Birch"; "Cedar"; "Dogwood"; "Elm"; "Fir"; "Gorse"; "Hazel" ])
    |> List.chunkBySize 3
    |> List.fold
        (fun world chunk ->
            let after, _, rejected =
                chunk
                |> List.map (fun (block, name) ->
                    CreateCharacter
                        { Name = name; Pronouns = Some Pronouns.It; Concept = block; Visual = block; Description = block
                          StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] })
                |> Decide.applyOps
                    { Rng = Rng.fixedRolls [ 4 ]; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty
                      RoundPage = false; Budget = Decide.Budget.Unchecked }
                    world

            if not rejected.IsEmpty then failwithf "%A" rejected
            after)
        world

/// Every fight of these parties at `difficulty`, against the foes that spend `foesOf`'s budget.
let fights difficulty foesOf size level parties =
    [| for classes in parties do
           let world = party level 1.0 classes

           for foes in lineUps (budgetOf foesOf world) size do
               for seed in 1..seeds -> stand foes world, uint64 seed |]
    |> fun jobs -> System.Linq.ParallelEnumerable.WithDegreeOfParallelism(System.Linq.ParallelEnumerable.AsParallel jobs, 2)
    |> fun jobs -> System.Linq.ParallelEnumerable.Select(jobs, fun (world, seed) -> play Able (Some difficulty) world seed)
    |> Seq.toList

printfn "| Heroes | Level | Foes | Difficulty | Fights | Lost | A hero down |"
printfn "|---|---|---|---|---|---|---|"

for size, level, parties in parties do
    for name, difficulty, foesOf in
        [ "Normal's", StoryDifficulty.Normal, StoryDifficulty.Normal
          "Normal's", StoryDifficulty.Gentle, StoryDifficulty.Normal
          "Gentle's", StoryDifficulty.Gentle, StoryDifficulty.Gentle ] do
        let played = fights difficulty foesOf size level parties
        printfn $"| {size} | {level} | {name} | {difficulty} | {played.Length} | %.0f{percent lost played}%% | %.0f{percent downed played}%% |"
