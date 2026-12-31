// Every accepted `Heal` for a hero on the saved pages, and which of today's code rules leaves it out. No model.
//   dotnet fsi spikes/bandage-582/heals.fsx <runs folder> <first run> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, first, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let stories =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then yield! Saved.turns story ]

/// The sheet runs. Sheet 2 is blind: a run of it would be left out by its scenes.
let sheets =
    [ for folder in Directory.GetDirectories runs do
          let file = Path.Combine(folder, "outcomes.jsonl")
          if String.CompareOrdinal(Path.GetFileName folder, first) >= 0 && File.Exists file then
              match Jsonl.read<MechanicsSheet.Outcome> file with
              | Error _ -> ()
              | Ok outcomes ->
                  for one in outcomes do
                      if List.contains one.Scene MechanicsScenes.names.Value then
                          let start = (MechanicsScenes.scene one.Scene).Page
                          let begins = Evolve.fold Evolve.empty (Evolve.pageEvents start)
                          let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) begins

                          for index, page in List.indexed one.Pages do
                              let turn: Saved.Turn =
                                  { Run = Path.GetFileName folder
                                    Story = $"{one.Id}/{one.Repeat}"
                                    Page = page
                                    Earlier = start :: List.take index one.Pages
                                    Before = worlds[index]
                                    After = worlds[index + 1] }

                              turn ]

let turns = stories @ sheets |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested, turn.Page.Rolls)

let rows =
    [ for turn in turns do
          let page = turn.Page
          let refused = page.Rejected |> List.map _.Op
          let accepted = page.Requested |> List.filter (fun op -> not (List.contains op refused))
          let events = Evolve.pageEvents page

          for op in accepted do
              match op with
              | Heal(who, why, size) when List.contains who turn.Before.Party ->
                  // The dice's own events come before the answer's: up to the last heal of this one.
                  let last = events |> List.tryFindIndexBack (function Healed(one, _, _) -> one = who | _ -> false)
                  match last with
                  | None -> ()
                  | Some index ->
                      let mechanics = List.take index events
                      let world = Evolve.fold turn.Before mechanics
                      if world.Characters[who].Life <> Dead then
                          let played = page.Actions |> List.map (fun act -> act, [])
                          let _, applied = Rulings.dropApplied world mechanics played [ op ]
                          let _, tended = Rulings.dropTended Set.empty accepted
                          let _, stable, _ = Rulings.dropStable world mechanics played page.Rolls page.Input accepted
                          let gone = List.exists (fun (no: Rejection) -> no.Op = op)
                          let state =
                              if gone applied then "applied" elif gone tended then "tended" elif gone stable then "STABLE"
                              elif accepted |> List.exists (function TendWound(_, one, _, _) -> one = who | _ -> false) then "care"
                              elif FirstAid.byHealer world [ page.Input; why ] accepted who then
                                  let near = World.present world |> List.filter (fun one -> not (List.contains one.Id world.Party) && [ page.Input; why ] |> List.exists (Cues.namesSomeone one.Name (Id.character one.Id)))
                                  if near |> List.forall (fun one -> one.Attitude = Hostile || not (Sheet.canAct one)) then "FOE" else "healer"
                              elif (FirstAid.asked world page.Input accepted op).IsSome then "asked" else "other"
                          let kinds = page.Actions |> List.map (fun act -> $"{Id.character act.Actor}:{(string act.Kind).Split([| ' '; '('; '\n'; '\r' |])[0]}") |> String.concat " "
                          let checks = page.Rolls |> List.choose (function Checked(actor, SkillCheck Medicine, _, _, won) -> Some $"medicine {Id.character actor} {won}" | _ -> None) |> String.concat ", "
                          state, $"{state} | {turn.Run} {turn.Story} p{page.Number} {Id.character who} {size} | {world.Characters[who].Hp.Current}/{world.Characters[who].Hp.Max} | {kinds} | {checks}\n     SAID {page.Input}\n     WHY {why}"
              | _ -> () ]

printfn "turns %d (sheets %d); heals of a hero that stood: %d" turns.Length sheets.Length rows.Length
for state, some in rows |> List.groupBy fst do printfn "  %s %d" state some.Length
File.WriteAllLines(report, rows |> List.sortBy fst |> List.map snd)
