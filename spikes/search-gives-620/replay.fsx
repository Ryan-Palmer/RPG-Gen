// `LetGo.dropUntold` over the saved pages: which takings by somebody helpless it leaves out, and of these which the build before let through. No model.
//   dotnet fsi spikes/search-gives-620/replay.fsx <runs folder> <first run> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let runs, first, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let turns =
    [ for story in Saved.stories runs do
          if String.CompareOrdinal(fst story, first) >= 0 then yield! Saved.turns story ]

/// The runs of lines from the seen sheets, by name: sheet 2 is blind and stays unread.
let seen = System.Text.RegularExpressions.Regex @"-(546|shout|379|412|586|604|588|584|611|582)-"

let sheetTurns =
    [ for folder in Directory.GetDirectories runs do
          let file = Path.Combine(folder, "outcomes.jsonl")
          if seen.IsMatch(Path.GetFileName folder + "-") && not (folder.Contains "sheet-2") && File.Exists file then
              match RPGGen.Eval.Jsonl.read<RPGGen.Eval.MechanicsSheet.Outcome> file with
              | Error _ -> ()
              | Ok outcomes ->
                  for one in outcomes do
                      if List.contains one.Scene RPGGen.Eval.MechanicsScenes.names.Value then
                          let start = RPGGen.Eval.MechanicsScenes.scene one.Scene
                          let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) (Evolve.fold Evolve.empty (Evolve.pageEvents start.Page))
                          for index, page in List.indexed one.Pages do
                              ({ Saved.Turn.Run = Path.GetFileName folder
                                 Story = one.Id
                                 Page = page
                                 Earlier = start.Page :: List.take index one.Pages
                                 Before = worlds[index]
                                 After = worlds[index + 1] }: Saved.Turn) ]

let every = turns @ sheetTurns |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)

let lines =
    [ for turn in every do
          let page = turn.Page
          let refused = page.Rejected |> List.map _.Op
          let accepted = page.Requested |> List.filter (fun op -> not (List.contains op refused))
          // The rules see the world after the page's own blows: a foe that fell on this page counts as fallen.
          let world = { turn.Before with Characters = turn.Before.Characters |> Map.map (fun id person -> { person with Life = turn.After.Characters[id].Life }) }
          let plan = page.Beat :: (page.Actions |> List.map _.Intent)
          let _, dropped = LetGo.dropUntold world page.Input plan accepted

          for no in dropped do
              match no.Op with
              | TransferItem(id, Destination who) ->
                  let text = page.Input :: plan
                  let paid = accepted |> List.exists (function ChangeGold(who, sum) -> sum > 0 && List.contains who world.Party | _ -> false)
                  let old = paid || LetGo.tells text turn.Before.Items[id]
                  let taker = world.Characters.TryFind(CharacterId who)
                  (if old then "NEW " else "same"), $"{turn.Run} {turn.Story} p{page.Number} {Id.item id} -> {who} sold {(PayerGear.sold world turn.Earlier page.Input accepted no.Op).IsSome} equipped {world.Characters.Values |> Seq.exists (fun one -> one.Equipped.Contains id)} ({taker |> Option.map (fun one -> one.Life, one.Attitude, Map.keys one.Conditions |> List.ofSeq)})\n     {page.Input}\n     ACTS {page.Actions |> List.map _.Intent}\n     BEAT {page.Beat}"
              | _ -> () ]

printfn "sheet pages %d" sheetTurns.Length
printfn "pages %d; left out %d, let through before %d" every.Length lines.Length (lines |> List.filter (fst >> (=) "NEW ") |> List.length)
File.WriteAllLines(report, lines |> List.filter (fst >> (=) "NEW ") |> List.map (fun (tag, text) -> tag + text))
