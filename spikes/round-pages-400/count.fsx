// #400: every fall, death, yield and flight on the saved round pages, and whether the page says so (no model). Usage:
//   dotnet fsi spikes/round-pages-400/count.fsx <runs folder> <from yyyymmdd> <out.tsv>
// The output holds stories' text, so it stays out of the repo.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let folder, from, out = args[0], args[1], args[2]

let stories =
    Directory.GetDirectories folder
    |> Array.filter (fun path ->
        let name = Path.GetFileName path
        name.Length > 8 && System.String.CompareOrdinal(name.Substring(0, 8), from) >= 0 && File.Exists(Path.Combine(path, "pages.jsonl")))
    |> Array.sort
    |> Array.Parallel.collect (fun path ->
        match Images.readSet (Path.Combine(path, "pages.jsonl")) with
        | Ok set -> set |> List.map (fun (scenario, seed, pages) -> Path.GetFileName path, scenario, seed, pages) |> List.toArray
        | Error _ -> [||])

let rows =
    stories
    |> Array.Parallel.collect (fun (run, scenario, seed, pages) ->
        try
            pages
            |> List.fold
                (fun (world: World, out) page ->
                    let events = Evolve.pageEvents page
                    let after = Evolve.fold world events

                    if page.Round.IsNone then
                        after, out
                    else
                        let life (world: World) id = world.Characters.TryFind id |> Option.map _.Life
                        let fight = world.Combat |> Option.orElse (events |> List.tryPick (function FightBegan fight -> Some fight | _ -> None))
                        let changes =
                            [ for combatant in fight |> Option.map _.Order |> Option.defaultValue [] do
                                  let hero = combatant.Side = PartySide
                                  let left = events |> List.tryPick (function CombatantLeft(who, how) when who = combatant.Id -> Some how | _ -> None)
                                  match life world combatant.Id, life after combatant.Id with
                                  | was, now when was = now ->
                                      match left with
                                      | Some LeftHow.Fled -> combatant.Id, "fled", hero
                                      | Some LeftHow.Yielded -> combatant.Id, "yielded", hero
                                      | None ->
                                          if not hero && was = Some Alive && events |> List.exists (function AttitudeChanged(who, attitude) when who = combatant.Id -> attitude <> Hostile | _ -> false)
                                          then combatant.Id, "yielded", hero
                                  | _, Some Down -> combatant.Id, "fell", hero
                                  | _, Some Dead -> combatant.Id, "died", hero
                                  | _ -> () ]
                        let clean (text: string) = text.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ")
                        after,
                        [ $"PAGE\t{run}\t{scenario}\t{seed}\t{page.Number}\t\t\t\t" ]
                        @ (changes |> List.map (fun (who, what, hero) ->
                            let side = if hero then "hero" else "foe"
                            $"{what}\t{run}\t{scenario}\t{seed}\t{page.Number}\t{side}\t{after.Characters[who].Name}\t{clean page.Narration}\t{clean page.Beat}"))
                        @ out)
                (Evolve.empty, [])
            |> snd |> List.toArray
        with _ -> [||])
    |> Array.distinctBy (fun row -> let cells = row.Split '\t' in if cells[0] = "PAGE" then row else cells[0] + cells[6] + cells[7])

File.WriteAllLines(out, rows)
rows |> Array.countBy (fun row -> row.Split('\t')[0], row.Split('\t')[5]) |> Array.iter (printfn "%A")
