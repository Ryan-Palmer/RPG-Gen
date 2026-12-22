/// #278, no model: how the object check's own refusals ("X has no Y", Objects.checkCued) lead to an item told as lost.
/// 1. every such refusal by its object words, and whether the actor held a live weapon. 2. each live loss (facts.fsx: the
/// ticket's rule, the item not destroyed), and the false "has no weapon" refusals of its holder on that page or before.
/// Usage: dotnet fsi spikes/lost-items-278/cause.fsx     (after facts.fsx)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Refusal =
    { Story: string
      Page: int
      Actor: string
      Given: string
      Input: string
      Weapons: string list
      Held: string list }

let ofStory name (pages: Page list) =
    ((Evolve.empty, []), pages |> List.sortBy _.Number)
    ||> List.fold (fun (world, rows) (page: Page) ->
        let found =
            [ if page.Round.IsNone then
                  for action in page.Actions do
                      match action.Kind, World.tryCharacter action.Actor world with
                      | Impossible reason, Some actor when reason.StartsWith $"{actor.Name} has no " ->
                          let held = World.itemsHeldBy actor.Id world |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))

                          { Story = name
                            Page = page.Number
                            Actor = actor.Name
                            Given = reason.Substring($"{actor.Name} has no ".Length).ToLowerInvariant()
                            Input = page.Input
                            Weapons = held |> List.filter _.Kind.IsWeapon |> List.map _.Name
                            Held = held |> List.map _.Name }
                      | _ -> () ]

        Evolve.fold world (Evolve.pageEvents page), rows @ found)
    |> snd

let refusals =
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

printfn $"{refusals.Length} refusals 'X has no Y'"

for given, group in refusals |> List.groupBy _.Given |> List.sortByDescending (snd >> List.length) do
    let armed = group |> List.filter (fun row -> not row.Weapons.IsEmpty) |> List.length
    let sample = group |> List.head
    printfn $"{group.Length,4} {given} (armed {armed}) | {sample.Input[.. min 110 (sample.Input.Length - 1)]}"

let general = Regex(@"\b(weapons?|blades?)$")
let folder = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "lost-278")

for file in [ "facts.tsv"; "summaries.tsv" ] do
    let losses =
        File.ReadAllLines(Path.Combine(folder, file))
        |> Array.map _.Split('\t')
        |> Array.filter (fun row -> row[0] = "True" && not (row[4].Contains "destroyed"))
        |> Array.distinctBy (fun row -> row[1], row[2], row[5])

    printfn $"\n{file}: {losses.Length} live losses"

    for row in losses do
        let page = int (row[2].TrimStart 'p')

        let before =
            refusals
            |> List.filter (fun hit -> hit.Story = row[1] && hit.Page <= page && general.IsMatch hit.Given && not hit.Weapons.IsEmpty)
            |> List.map (fun hit -> $"p{hit.Page} {hit.Actor}")
            |> String.concat ", "

        let shown = if before = "" then "-" else before
        printfn $"  {row[1].Substring 16} {row[2]} {row[3]} {row[4]} <= {shown} | {row[5]}"
