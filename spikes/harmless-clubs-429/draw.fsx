// #429: the saved pages that are played again, by run, story and page number only. No model.
//   bash spikes/harmless-clubs-429/build.sh <build> draw.fsx <runs> 20261220 <out.tsv>
// arrive: the page made a harmless commoner. stay: one was there already, and the page named a club. armed: a foe or guard
// stood beside a harmless commoner, and the page named the foe's or guard's weapon (elsewhere the prompt is the same).
#load "people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "draw.fsx")) |> Array.tail
let runs, since, out = args[0], args[1], args[2]
let wanted = Map [ "arrive", 40; "stay", 30; "armed", 40 ]

let order (text: string) =
    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("429" + text)) |> System.Convert.ToHexString

let found =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder

          if run >= since then
              for story in People.readRun runs run do
                  let whole =
                      story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

                  let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, page in List.indexed whole do
                      let before, after = worlds[index], Evolve.fold worlds[index] page.Events

                      if index > 0 && page.Input.Trim() <> "" && not (page.Input.StartsWith "/") && Metrics.endOf (List.take index whole) = None then
                          let already = People.harmless before |> List.map _.Id |> Set.ofList
                          let now = People.harmless after
                          let fresh = now |> List.filter (fun person -> not (before.Characters.ContainsKey person.Id))
                          let calm = before.Combat.IsNone && after.Combat.IsNone
                          let row set' = set', (run, story.Scenario, story.Seed, page.Number), $"{story.Scenario}|{page.Input}"

                          if calm && not fresh.IsEmpty then
                              row "arrive"
                          elif calm && now |> List.exists (fun person -> already.Contains person.Id) && People.names "Club" page.Narration then
                              row "stay"

                          if not now.IsEmpty && People.tellsArmed after page.Narration then
                              row "armed" ]

let picked =
    found
    |> List.groupBy (fun (set', _, _) -> set')
    |> List.collect (fun (set', rows) ->
        let different = rows |> List.sortBy (fun (_, where, _) -> order $"{where}") |> List.distinctBy (fun (_, _, line) -> line)
        printfn "%s: %d pages, %d different, %d taken" set' rows.Length different.Length (min different.Length wanted[set'])
        List.truncate wanted[set'] different)

File.WriteAllLines(out, [ for set', (run, scenario, seed, number), _ in picked -> $"{set'}\t{run}\t{scenario}\t{seed}\t{number}" ])
