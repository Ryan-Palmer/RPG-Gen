// #348 offline (no model, counts only): how long the party's moves took in the saved stories, by the page's clock.
// So: do stories have roads at all, or only stairs and yards? Usage: dotnet fsi spikes/travel-348/moves.fsx
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

type Move = { Story: string; New: bool; Joined: bool; Minutes: int; Hops: int }

let moves =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for name, seed, pages in found do
                      let pages = List.ofSeq pages
                      let turns = pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone)

                      if turns.Length >= 8 then
                          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                          let mutable seen = Set.empty

                          for before, page in List.zip (List.truncate pages.Length worlds) pages do
                              let gone = page.Events |> List.choose (function PartyMoved(toward, _) -> Some toward | _ -> None)
                              let rested = page.Events |> List.exists _.IsLongRestEnded

                              if page.Number > 0 && page.Round.IsNone && not rested && not gone.IsEmpty then
                                  let joined =
                                      before.Locations.TryFind before.PartyLocation
                                      |> Option.exists (fun place -> place.Exits |> List.exists (fun exit -> exit.To = gone.Head))

                                  { Story = $"{folder}/{name}/{seed}"
                                    New = not (seen.Contains (List.last gone))
                                    Joined = joined
                                    Hops = gone.Length
                                    Minutes = page.Events |> List.sumBy (function TimeAdvanced minutes -> minutes | _ -> 0) }

                              seen <- Set.union seen (Evolve.visited page.Events) ]

let share (part: Move list) (whole: Move list) = $"{part.Length} of {whole.Length} ({100 * part.Length / max 1 whole.Length}%%)"
printfn $"moves {moves.Length} in {(moves |> List.distinctBy _.Story).Length} stories of 8 or more turn pages that moved"

for title, some in [ "to a new place", moves |> List.filter _.New; "back to a known one", moves |> List.filter (_.New >> not) ] do
    printfn $"{title}: {some.Length}"

    for label, low, high in [ "under 10 minutes", 0, 10; "10 to 59", 10, 60; "1 to 3 hours", 60, 240; "4 to 8 hours", 240, 481; "longer", 481, 1000000 ] do
        printfn $"  {label}: {share (some |> List.filter (fun move -> move.Minutes >= low && move.Minutes < high)) some}"

let far = moves |> List.filter (fun move -> move.Minutes >= 60)
printfn $"stories with a move of an hour or more: {(far |> List.distinctBy _.Story).Length}"
printfn $"back to a place that is not next door: {share (moves |> List.filter (fun move -> not move.New && not move.Joined)) (moves |> List.filter (_.New >> not))}"
