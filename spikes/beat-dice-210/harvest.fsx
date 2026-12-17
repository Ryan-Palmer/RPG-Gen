// #210: every round page with a combatant standing at the round's start whose dice have no attack, from saved story
// runs, as JSONL for reading by hand: the dice, the beat, the narration and what FightMetrics.attackWithoutDice flags.
// Usage: dotnet fsi spikes/beat-dice-210/harvest.fsx <out.jsonl> <run folder>...
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let output, folders = List.head args, List.tail args

let rows =
    [ for folder in folders do
          let run = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)
          let lines = File.ReadAllLines(Path.Combine(folder, "pages.jsonl")) |> Array.toList
          let parsed = lines |> List.map Json.deserialize<Scorecard.SavedPage>

          let failed = parsed |> List.filter Result.isError |> List.length

          if failed > 0 then
              eprintfn "%s: %d of %d lines do not read as Page" run failed lines.Length

          let saved = parsed |> List.choose Result.toOption

          for (scenario, seed), lines in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
              let pages = lines |> List.map _.Page

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  match page.Round, worlds[index - 1].Combat |> Option.orElse worlds[index].Combat with
                  | Some round, Some combat ->
                      let before = worlds[index - 1]
                      let unarmed = FightMetrics.unarmedTurns before page combat

                      if not unarmed.IsEmpty then
                          let nameOf id =
                              before.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (string id)

                          let flagged text =
                              FightMetrics.attackWithoutDice before combat page text |> List.map nameOf

                          yield
                              {| Run = run
                                 Scenario = scenario
                                 Seed = seed
                                 Page = page.Number
                                 Round = round
                                 Unarmed = unarmed |> List.map nameOf
                                 Dice = Slice.rolls worlds[index] page.Rolls
                                 // Refused orders of combatants with no attack in the dice (#210's refused turns).
                                 Refused =
                                     page.Rolls
                                     |> List.choose (function
                                         | Refused(who, why) when List.contains who unarmed -> Some $"{nameOf who}: {why}"
                                         | _ -> None)
                                 // Turns whose order code changed (#210 round 2): an Attack order that rolled nothing (code's
                                 // dodge), and the page's count of foe orders code changed.
                                 Changed =
                                     page.Actions
                                     |> List.filter (fun action ->
                                         action.Kind.IsAttack && List.contains (Unrolled action.Actor) page.Rolls)
                                     |> List.map (fun action -> nameOf action.Actor)
                                 FoeFallbacks = page.Timings.TryFind "foefallbacks" |> Option.defaultValue 0.0
                                 Said = page.Input
                                 BeatHit = flagged page.Beat
                                 NarrationHit = flagged page.Narration
                                 Beat = page.Beat
                                 Narration = page.Narration |}
                  | _ -> () ]

File.WriteAllLines(output, rows |> List.map (fun row -> JsonSerializer.Serialize row))

let beatHits = rows |> List.filter (fun row -> not row.BeatHit.IsEmpty) |> List.length
let narrationHits = rows |> List.filter (fun row -> not row.NarrationHit.IsEmpty) |> List.length
printfn "%d pages; beat flagged %d, narration flagged %d" rows.Length beatHits narrationHits
