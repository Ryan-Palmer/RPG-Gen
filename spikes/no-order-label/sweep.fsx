// #301/#318, no model: what each hero without an order did on every saved round page, against what today's build shows:
// the fight strip (StoryView.pageDice) and the DM screen (DmScreen.actionWords). The Narrator's note says "keeps on guard" of
// an attack only when it left no roll ("attack", "no roll" here).
//   dotnet fsi -r:<Eval bin>/... -r:<Server bin>/RPGGen.Server.dll sweep.fsx <runs>
#load "../harmless-clubs-429/people.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let runs = fsi.CommandLineArgs |> Array.last

let pages =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          if File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match StoryJudge.readStories folder with
              | Error _ -> ()
              | Ok stories ->
                  for story in stories do
                      let whole = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

                      if whole |> List.exists (fun page -> page.Round.IsSome) then
                          let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                          for index, page in List.indexed whole do
                              if page.Round.IsSome then
                                  $"{Path.GetFileName folder}/{story.Scenario}/{story.Seed}/{index}", worlds[index], worlds[index + 1], page ]

let rows =
    [ for where, before, after, page in pages do
          for who in page.Defaulted |> Option.defaultValue [] do
              let orders = page.Actions |> List.filter (fun order -> order.Actor = who)

              let did =
                  match orders |> List.filter (fun order -> not order.Kind.IsUseFeature) with
                  | [] -> "nothing saved"
                  | order :: _ ->
                      match order.Kind with
                      | Attack _ -> "attack"
                      | Cast(spell, _) -> $"cast {Id.spell spell}"
                      | Dodge _ -> "guard"
                      | Flee _ -> "flee"
                      | kind -> $"{kind}".Split(' ')[0]

              let dice =
                  page.Rolls
                  |> List.choose (function
                      | Attacked(attacker, _, _, _, _, _, _, _) when attacker = who -> Some "struck"
                      | Closed(mover, _, _) when mover = who -> Some "closed in"
                      | Unrolled one when one = who -> Some "no roll"
                      | Refused(one, _) when one = who -> Some "refused"
                      | Skipped(one, _) when one = who -> Some "lost turn"
                      | _ -> None)
                  |> List.tryHead
                  |> Option.defaultValue "other dice"

              let strip =
                  (StoryView.pageDice id after before page).Order
                  |> Option.defaultValue []
                  |> List.tryFind (fun one -> one.Id = Id.character who)
                  |> Option.bind _.Defaulted
                  |> Option.defaultValue "(no mark)"

              let screen = orders |> List.map (DmScreen.actionWords after) |> String.concat " + "

              (did, dice, strip), where, screen ]

printfn "%d round pages, %d heroes without an order" pages.Length rows.Length

for shape, group in rows |> List.groupBy (fun (shape, _, _) -> shape) |> List.sortByDescending (snd >> List.length) do
    let _, where, screen = group.Head
    printfn "%5d %A\n        e.g. %s | %s" group.Length shape where screen
