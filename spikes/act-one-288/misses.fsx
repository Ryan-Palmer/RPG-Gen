// #288 offline (no model). Over the turn pages of story runs with a clue on offer: did a looking check succeed, and
// was a clue found? A looking check is a Check whose skill finds things out; its own roll counts, not another
// action's. Also the DCs of those rolls.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/act-one-288/misses.fsx <run> [<run>...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private looking =
    [ "Investigation"; "Perception"; "Insight"; "History"; "Arcana"; "Religion"; "Nature"; "Survival"; "Medicine" ]

let rows =
    [ for run in fsi.CommandLineArgs |> Array.skip 1 do
          match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
          | Error problem -> failwithf "%A" problem
          | Ok stories ->
              for _, _, story in stories do
                  let worlds =
                      story |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for index, (before: World, page: Page) in List.indexed (List.zip (List.truncate story.Length worlds) story) do
                      if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone then
                          if not (Notebook.cluesOnOffer before page.Number).IsEmpty then
                              let found =
                                  worlds[index + 1].Notebook.Secrets
                                  |> List.exists (fun secret ->
                                      secret.Clues |> List.exists (fun clue -> clue.FoundOn = Some page.Number))

                              let looks =
                                  page.Rolls
                                  |> List.choose (fun roll ->
                                      match roll with
                                      | Checked(_, check, dc, _, ok) when looking |> List.exists ((sprintf "%A" check).Contains) ->
                                          Some(dc, ok)
                                      | _ -> None)

                              yield looks, found ]

let private report name (picked: ((int * bool) list * bool) list) =
    printfn "%-32s %3d pages, clue found on %d" name picked.Length (picked |> List.filter snd |> List.length)

report "a looking check succeeded" (rows |> List.filter (fun (looks, _) -> looks |> List.exists snd))
report "looking checks all failed" (rows |> List.filter (fun (looks, _) -> not looks.IsEmpty && not (looks |> List.exists snd)))
report "no looking check" (rows |> List.filter (fun (looks, _) -> looks.IsEmpty))

for dc, rolls in rows |> List.collect fst |> List.groupBy fst |> List.sortBy fst do
    printfn "DC %d: %d looking rolls, %d succeeded" dc rolls.Length (rolls |> List.filter snd |> List.length)
