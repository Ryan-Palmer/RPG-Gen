/// #278 marks 1 and 2, no model: every saved object-check refusal ("X has no Y") put through this build's Objects.check, on
/// the world before its page. `baseline` saves the answers of the build before the fix; `compare` reads this build's.
///   dotnet fsi spikes/lost-items-278/replay.fsx baseline|compare
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Row =
    { Story: string
      Page: int
      Actor: string
      Given: string
      Input: string
      Held: Item list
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
                            Held = World.itemsHeldBy actor.Id world |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
                            Now = Objects.check world actor page.Input (Some given) }
                      | _ -> () ]

        Evolve.fold world (Evolve.pageEvents page), rows @ found)
    |> snd

let rows =
    Directory.GetDirectories(@"I:\Repos\RPGGen\evals\runs")
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.Parallel.collect (fun folder ->
        File.ReadLines(Path.Combine(folder, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) -> ofStory $"{Path.GetFileName folder}/{scenario}-s{seed}" (lines |> List.map _.Page))
        |> List.toArray)
    |> Array.toList

/// The held things that meet a general word standing alone, written from the design, not from the fix.
let meets (row: Row) =
    let weapon (item: Item) =
        match item.Kind with
        | Weapon key -> Some(Srd.tryWeapon key |> Option.map _.DamageType)
        | _ -> None

    match row.Given.ToLowerInvariant() with
    | "weapon"
    | "weapons" -> row.Held |> List.exists (weapon >> Option.isSome)
    | "blade"
    | "blades" -> row.Held |> List.exists (weapon >> Option.exists (Option.exists ((<>) Bludgeoning)))
    | "gear" -> not row.Held.IsEmpty
    | _ -> false

let file = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "lost-278", "baseline.tsv")
let key (row: Row) = $"{row.Story}\t{row.Page}\t{row.Actor}\t{row.Given}"
let answer (row: Row) = row.Now |> Option.defaultValue ""

match fsi.CommandLineArgs |> Array.tryItem 1 with
| Some "baseline" ->
    File.WriteAllLines(file, rows |> List.map (fun row -> $"{key row}\t{answer row}") |> List.distinct)
    let given = rows |> List.filter _.Now.IsSome
    printfn $"{rows.Length} saved refusals; this build still refuses {given.Length}; of those a general word met by a held thing: {given |> List.filter meets |> List.length}"

    for row in rows |> List.filter (fun row -> row.Now.IsNone && meets row) |> List.truncate 10 do
        printfn $"  already allowed: {key row} | {row.Input}"
| Some "compare" ->
    let before =
        File.ReadAllLines file
        |> Array.map (fun line -> let cut = line.LastIndexOf '\t' in line[.. cut - 1], line[cut + 1 ..])
        |> Map.ofArray

    // Runs saved after the baseline have no answer from the build before the fix.
    let known, later = rows |> List.partition (fun row -> before.ContainsKey(key row))
    printfn $"{later.Length} refusals from runs saved after the baseline, met by a held thing and still refused: {later |> List.filter (fun row -> meets row && row.Now.IsSome) |> List.length}"
    let lifted, other = known |> List.partition meets
    let left = lifted |> List.filter _.Now.IsSome
    let moved = other |> List.filter (fun row -> before[key row] <> answer row)
    let was = lifted |> List.filter (fun row -> before[key row] <> "")
    let stillGiven = other |> List.filter (fun row -> before[key row] <> "") |> List.length
    printfn $"mark 1: general words met by a held thing {lifted.Length} (refused before {was.Length}); still refused {left.Length}"
    printfn $"mark 2: other refusals {other.Length} (refused before {stillGiven}); answers changed {moved.Length}"
    for row in left @ moved do printfn $"  {key row} | {before[key row]} -> {answer row}"
| _ -> eprintfn "usage: replay.fsx baseline|compare"
