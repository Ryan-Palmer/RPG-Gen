/// #589, the second round's pages: turns not in items.tsv whose words or saved page name another known place, or that
/// moved the party. The same rule for every arm. dotnet fsi spikes/stand-589/pick.fsx <out.tsv> <how many>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private out, private count = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2]
let private seen = File.ReadAllLines "spikes/stand-589/items.tsv" |> Set.ofArray

let private runs =
    [ for run in Directory.GetDirectories("I:/Repos/RPGGen/evals/runs", "202612*") do
          let name = Path.GetFileName run

          // Never a story in a known land: this file is committed and the repository is public.
          if
              (name.StartsWith "20261230-15" || name.StartsWith "20261229-1")
              && not (name.Contains "known-")
          then
              name ]

let private bare (name: string) =
    name.ToLowerInvariant().Replace("the ", "")

let private items =
    [ for run in runs do
          for story in StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> Result.defaultValue [] do
              let pages = Array.ofList story.Pages

              for number in 1 .. pages.Length - 1 do
                  let before = Evolve.ofPages (List.ofArray pages[0 .. number - 1])
                  let after = Evolve.ofPages (List.ofArray pages[0..number])
                  let page = pages[number]

                  let button =
                      page.Input.StartsWith "We go to " || page.Input.StartsWith "We go back to "

                  let text = bare $"{page.Input} {page.Narration}"

                  let namesOther =
                      before.Locations.Values
                      |> Seq.exists (fun place ->
                          place.Id <> before.PartyLocation && text.Contains(bare place.Name))

                  let moved = after.PartyLocation <> before.PartyLocation
                  let old = $"{story.Scenario}:{story.Seed}:{number}"

                  if
                      before.Combat.IsNone
                      && not button
                      && (namesOther || moved)
                      && not (run.Contains "-play-29-" && seen.Contains old)
                  then
                      // The same words and page saved by two runs are one item.
                      (page.Input + page.Narration), $"{run}|{old}" ]
    |> List.distinctBy fst
    |> List.map snd

let private random = Random 5890

let private chosen =
    items |> List.sortBy (fun _ -> random.Next()) |> List.truncate count

File.WriteAllLines(out, chosen)
printfn $"{chosen.Length} of {items.Length} from {chosen |> List.map _.Split('|').[0] |> List.distinct |> List.length} runs"
