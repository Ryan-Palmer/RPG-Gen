/// #288: every time a danger was ended in saved stories, by which rule, and whether its foe was still there. No model.
/// dotnet fsi spikes/act-end-288/over.fsx <run label> ...
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private rows =
    [ for label in Array.skip 1 fsi.CommandLineArgs do
          let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last

          for story in StoryJudge.readStories folder |> Result.defaultValue [] do
              let pages = List.ofSeq story.Pages

              let calls =
                  File.ReadLines(Path.Combine(folder, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl"))
                  |> Seq.map (fun line ->
                      let call = JsonDocument.Parse(line).RootElement

                      let text (key: string) =
                          match call.TryGetProperty key with
                          | true, value -> value.ToString()
                          | _ -> ""

                      int (text "Number"), text "Stage", text "Odds")
                  |> List.ofSeq

              let worlds =
                  pages
                  |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  |> List.tail
                  |> Array.ofList

              for number in 1 .. pages.Length - 1 do
                  let before = worlds[number - 1].Notebook.Danger
                  let world = worlds[number]
                  let page = pages[number]

                  match before, world.Notebook.Danger with
                  | Some danger, Some now when not danger.Stage.IsOver && now.Stage.IsOver ->
                      let upTo = List.take (number + 1) pages
                      // The world as the plot step saw it: this page stored, the notebook not yet moved.
                      let seen =
                          { world with
                              Notebook.Danger = Some danger }

                      let foe = world.Characters.TryFind danger.Foe

                      let shares =
                          calls
                          |> List.filter (fun (at, stage, _) -> at = number && stage = "answercheck")
                          |> List.collect (fun (_, _, odds) ->
                              Regex.Matches(odds, @"NO (\d\.\d+)")
                              |> Seq.map (fun found -> float found.Groups[1].Value)
                              |> List.ofSeq)

                      let sureNo = not shares.IsEmpty && shares |> List.forall (fun no -> no >= 0.8)

                      let fought = upTo |> List.rev |> List.truncate Dangers.restPages |> List.exists _.Round.IsSome

                      let rule =
                          if fought then
                              "a fight was played"
                          elif (Dangers.live upTo seen).IsNone then
                              match foe with
                              | None -> "no such foe"
                              | Some foe when foe.Life = Dead -> "the foe is dead"
                              | Some foe when foe.Attitude <> Hostile -> "the foe is no longer hostile"
                              | Some foe when foe.Location <> world.PartyLocation ->
                                  if pages[number].Events |> List.exists _.IsPartyMoved then
                                      "the party left"
                                  else
                                      "the foe left"
                              | Some foe when not (Dangers.mayThreaten foe) -> "the foe cannot attack (bound, hidden)"
                              | _ when StoryArc.isSafe world -> "a safe place"
                              | _ when StoryArc.closing world -> "the book is closing"
                              | _ -> "not a fair fight (foes too strong, or the story's own)"
                          elif page.Events |> List.exists _.IsLongRestEnded then
                              "a long rest"
                          else
                              match danger.Stage, shares with
                              | _, [] -> "no answer to the question (lost step)"
                              | DangerStage.Warned _, _ when not sureNo -> "warned: the answer was not a sure no"
                              | DangerStage.Warned _, _ -> "warned: a won roll answered it"
                              | _, _ when not sureNo -> "striking: the answer was not a sure no"
                              | _ -> "striking: waited out (hero down or won rolls)"

                      let alive =
                          foe
                          |> Option.exists (fun foe ->
                              foe.Life = Alive && foe.Location = world.PartyLocation && foe.Attitude = Hostile)

                      let name = foe |> Option.map _.Name |> Option.defaultValue "?"
                      yield $"{label}/{story.Scenario}", number, rule, alive, $"{danger.Stage}", name, shares
                  | _ -> () ]

printfn $"dangers ended: {rows.Length}"

for (rule, alive), group in
    rows |> List.countBy (fun (_, _, rule, alive, _, _, _) -> rule, alive) |> List.sortByDescending snd do
    printfn $"  {group}\t{rule}; foe still here and hostile: {alive}"

for story, page, rule, alive, stage, foe, shares in rows do
    printfn $"{story} p{page} {stage} {foe} | {rule} | here {alive} | NO %A{shares}"
