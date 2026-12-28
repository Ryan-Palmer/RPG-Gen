// A won roll that ended a danger: what was rolled, and what it was set against (#570). No model.
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private rows = File.ReadLines ".run/ends.jsonl" |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement) |> List.ofSeq
let private text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()

let private found =
    [ for run, group in rows |> List.filter (fun row -> text row "Why" = "a won roll") |> List.groupBy (fun row -> text row "Run") do
          let stories = Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) |> Result.defaultValue []

          for row in group do
              for scenario, seed, pages in stories do
                  if $"{scenario}/{seed}" = text row "Story" then
                      let number = row.GetProperty("Page").GetInt32()
                      let page = pages |> List.find (fun page -> page.Number = number)
                      let world = Evolve.ofPages (pages |> List.filter (fun one -> one.Number <= number))
                      let foe = world.Characters.Values |> Seq.find (fun one -> one.Name = text row "Foe")

                      let against id =
                          if id = ObstacleId(Id.character foe.Id) then "the foe"
                          elif Obstacles.here world |> List.exists (fun one -> one.Id = id && one.Obstacle.IsWay) then "a way out"
                          else "another"

                      yield
                          [ for roll in page.Rolls do
                                match roll with
                                | Checked(actor, check, _, _, true) when List.contains actor world.Party ->
                                    for action in page.Actions do
                                        match action.Kind with
                                        | Check(_, asked, _, _, target) when action.Actor = actor && asked = check ->
                                            let target = target |> Option.map against |> Option.defaultValue "nothing"
                                            $"%A{check} against {target}"
                                        | Contest(mine, _, theirs) when action.Actor = actor -> $"{mine} as a check, a contest with {theirs}"
                                        | _ -> ()
                                | Contested(actor, _, other, _, true) when List.contains actor world.Party ->
                                    for action in page.Actions do
                                        match action.Kind with
                                        | Contest(mine, _, _) when action.Actor = actor ->
                                            let target = if other = foe.Id then "the foe" else "another"
                                            $"contest: %A{mine} against {target}"
                                        | _ -> ()
                                | Attacked(_, target, _, _, _, true, _, _) when target = foe.Id -> "a hit"
                                | _ -> () ] ]

for won, count in found |> List.countBy (List.sort >> String.concat "; ") |> List.sortByDescending snd do
    printfn "%2d %s" count won
