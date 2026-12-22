/// #290, no model: the frozen sets for the marks, and what a replay of them costs.
///   dotnet fsi spikes/untold-deaths-290/frozen.fsx [write]
/// deaths: every page of a saved eval story on which a party member dies (told again by the narrator).
/// after: the page after each, where someone in the party still lives (played again as a whole turn).
/// `write` saves both to spikes/untold-deaths-290/frozen.tsv (names only: the stories stay in evals/runs).
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let life (world: World) id = World.tryCharacter id world |> Option.map _.Life

let rows =
    Directory.GetDirectories @"I:\Repos\RPGGen\evals\runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.sort
    |> Array.toList
    |> List.collect (fun folder ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Array.toList
        |> List.groupBy (fun line -> line.Scenario, line.Seed)
        |> List.collect (fun ((scenario, seed), lines) ->
            let pages = lines |> List.map _.Page |> List.sortBy _.Number

            ((Evolve.empty, []), pages)
            ||> List.fold (fun (world, found) page ->
                let after = Evolve.fold world (Evolve.pageEvents page)
                let died = after.Party |> List.filter (fun id -> life after id = Some Dead && life world id <> Some Dead)
                let next = pages |> List.tryFind (fun next -> next.Number = page.Number + 1)
                let survivors = after.Party |> List.exists (fun id -> life after id <> Some Dead)

                after,
                found
                @ [ if not died.IsEmpty then
                        {| Story = $"{Path.GetFileName folder}/{scenario}-s{seed}"
                           Page = page
                           Died = died |> List.map Id.character |> String.concat ","
                           Next = if survivors then next else None
                           Stale = died |> List.exists (fun id -> let who = after.Characters[id] in who.Description.ToLowerInvariant().Contains "unconscious") |} ])
            |> snd))

let mean pick pages = pages |> List.choose pick |> List.average
let seconds name (page: Page) = page.Timings.TryFind name
let narrate, total = "narrate", "total"
let next = rows |> List.choose _.Next
let outside = rows |> List.filter (fun row -> row.Page.Round.IsNone)
printfn $"death pages {rows.Length} (outside a fight {outside.Length}); next pages {next.Length} (outside {next |> List.filter _.Round.IsNone |> List.length})"
printfn $"narrate mean {mean (seconds narrate) (rows |> List.map _.Page):F1} s; whole next page mean {mean (seconds total) next:F1} s"
printfn $"the dead member's own description says unconscious: {rows |> List.filter _.Stale |> List.length}"

if fsi.CommandLineArgs |> Array.contains "write" then
    File.WriteAllLines(
        Path.Combine(__SOURCE_DIRECTORY__, "frozen.tsv"),
        "story\tpage\tdied\tround\tnext" :: (rows |> List.map (fun row -> $"{row.Story}\t{row.Page.Number}\t{row.Died}\t{row.Page.Round.IsSome}\t{row.Next.IsSome}"))
    )
