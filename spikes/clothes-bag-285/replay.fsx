/// #285 marks 1 and 2, no model: every saved object-check refusal ("X has no Y") put through this build's Objects.check,
/// on the world before its page. `baseline` saves the answers of the build before the change; `compare` reads this
/// build's. The saved runs are the main checkout's, or RPGGEN_RUNS.
///   dotnet fsi spikes/clothes-bag-285/replay.fsx baseline|compare
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// Mark 1, labelled by reading each row before the rule was written: these object words name clothes or a bag.
let lift =
    set
        [ "belt"
          "belt buckle"
          "boot"
          "boots"
          "heavy boots"
          "wet boots"
          "cloak"
          "damp cloak"
          "heavy cloak"
          "soaked cloak"
          "torn cloak"
          "wet cloak"
          "grease-stained cloak"
          "cloth"
          "clothes"
          "coat"
          "component pouch"
          "skirt"
          "damp skirts"
          "heavy skirts"
          "hat"
          "heavy robes"
          "sodden robes"
          "jerkin"
          "pack"
          "pockets"
          "pouch"
          "empty pouch"
          "satchel"
          "shoelaces"
          "tunic"
          "wet sleeve" ]

type Row =
    { Story: string
      Page: int
      Actor: string
      Given: string
      Input: string
      Now: string option }

let ofStory name (pages: Page list) =
    ((Evolve.empty, []), pages |> List.sortBy _.Number)
    ||> List.fold (fun (world, rows) (page: Page) ->
        let found =
            [ if page.Round.IsNone then
                  for action in page.Actions do
                      match action.Kind, World.tryCharacter action.Actor world with
                      | Impossible reason, Some actor when reason.StartsWith $"{actor.Name} has no " ->
                          let given = reason.Substring $"{actor.Name} has no ".Length

                          { Story = name
                            Page = page.Number
                            Actor = actor.Name
                            Given = given
                            Input = page.Input
                            Now = Objects.check world actor page.Input (Some given) }
                      | _ -> () ]

        Evolve.fold world (Evolve.pageEvents page), rows @ found)
    |> snd

let runs =
    Environment.GetEnvironmentVariable "RPGGEN_RUNS"
    |> Option.ofObj
    |> Option.defaultValue @"I:\Repos\RPGGen\evals\runs"

let rows =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            ofStory $"{Path.GetFileName folder}/{scenario}-s{seed}" (lines |> List.map _.Page))
        |> List.toArray)
    |> Array.toList
    |> List.distinct

let file = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "clothes-285", "baseline.tsv")
let key (row: Row) = $"{row.Story}\t{row.Page}\t{row.Actor}\t{row.Given}"
let answer (row: Row) = row.Now |> Option.defaultValue ""

match fsi.CommandLineArgs |> Array.tryItem 1 with
| Some "baseline" ->
    Directory.CreateDirectory(Path.GetDirectoryName file |> string) |> ignore
    File.WriteAllLines(file, rows |> List.map (fun row -> $"{key row}\t{answer row}"))
    let given = rows |> List.filter _.Now.IsSome
    let named = given |> List.filter (fun row -> lift.Contains row.Given)
    printfn $"{rows.Length} saved refusals; this build still refuses {given.Length}; of those clothes or a bag: {named.Length}"
| Some "compare" ->
    let before =
        File.ReadAllLines file
        |> Array.map (fun line -> let cut = line.LastIndexOf '\t' in line[.. cut - 1], line[cut + 1 ..])
        |> Map.ofArray

    // Runs saved after the baseline have no answer from the build before the change.
    let known = rows |> List.filter (fun row -> before.ContainsKey(key row))
    let asked = known |> List.filter (fun row -> before[key row] <> "")
    let clothes, other = asked |> List.partition (fun row -> lift.Contains row.Given)
    let left = clothes |> List.filter _.Now.IsSome
    let moved = other |> List.filter (fun row -> before[key row] <> answer row)
    printfn $"mark 1: clothes or a bag refused before {clothes.Length}; still refused {left.Length}"
    printfn $"mark 2: other refusals given before {other.Length}; answers changed {moved.Length}"

    for row in left @ moved do
        printfn $"  {key row} | {before[key row]} -> {answer row} | {row.Input}"
| _ -> eprintfn "usage: replay.fsx baseline|compare"
