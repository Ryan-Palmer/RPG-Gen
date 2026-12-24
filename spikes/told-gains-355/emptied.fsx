// #355 offline (no model): the party's coin goes up and a treasure they held before the page is still theirs after it.
// So: is a held purse counted out into coin and kept as well? One row for each page, copies once.
// Also: how many of the saved answers today's rules would still refuse (not known here: what a person asked said, or whose gift the words told).
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/told-gains-355/emptied.fsx
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              let lines =
                  File.ReadLines file
                  |> Seq.choose (fun line ->
                      try
                          let saved = (JsonDocument.Parse line).RootElement

                          match saved.TryGetProperty "Page", saved.TryGetProperty "Scenario" with
                          | (true, page), (true, scenario) ->
                              Json.deserialize<Page>(page.GetRawText())
                              |> Result.toOption
                              |> Option.map (fun page -> $"""{scenario.GetString()}/{saved.GetProperty("Seed")}""", page)
                          | _ -> None
                      with _ -> None)
                  |> Seq.toList

              for story, pages in lines |> List.groupBy fst do
                  Path.GetFileName folder, story, pages |> List.map snd |> List.sortBy _.Number |> List.distinctBy _.Number ]

let ours (world: World) (item: Item) =
    not (item.Tags.Contains "destroyed")
    && Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who world.Party)

let rows =
    [ for run, story, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.truncate pages.Length

          for before, page in List.zip worlds pages do
              let after = Evolve.fold before (Evolve.pageEvents page)
              let up = page.Events |> List.choose (function GoldChanged(who, cp) when cp > 0 && List.contains who before.Party -> Some cp | _ -> None)

              if page.Number > 0 && not up.IsEmpty then
                  let held =
                      before.Items.Values
                      |> Seq.filter (fun item -> Promises.worth item > 0 && ours before item)
                      |> Seq.filter (fun item -> after.Items.TryFind item.Id |> Option.exists (ours after))
                      |> Seq.toList

                  run, story, page, List.sum up, up, held ]
    |> List.distinctBy (fun (_, _, page, _, _, _) -> page.Narration)

printfn "pages where the party's coin goes up: %d; with a treasure held before and after: %d" rows.Length (rows |> List.filter (fun (_, _, _, _, _, held) -> not held.IsEmpty)).Length

let show title pick =
    let hits = rows |> List.choose (fun (run, story, page, sum, up, held) -> held |> List.tryFind (pick page sum up) |> Option.map (fun item -> run, story, page, sum, item))
    printfn "\n%s: %d" title hits.Length
    for run, story, page, sum, item in hits do
        printfn "  %s %s p%d | +%d cp | %s %d cp | paid=%b rolls=%d | %s" run story page.Number sum item.Name (Promises.worth item)
            (page.Events |> List.exists (function PromiseKept _ | PromisePaid _ | QuestEnded _ -> true | _ -> false)) page.Rolls.Length page.Input

show "the coin is exactly the treasure's worth, and the words name it" (fun page sum up item -> (sum = Promises.worth item || List.contains (Promises.worth item) up) && Cues.namesThing page.Input item)
show "exactly its worth, not named" (fun page sum up item -> (sum = Promises.worth item || List.contains (Promises.worth item) up) && not (Cues.namesThing page.Input item))
show "another sum, and the words name it" (fun page sum up item -> sum <> Promises.worth item && not (List.contains (Promises.worth item) up) && Cues.namesThing page.Input item)

// ---------- today's rules on the saved first answers ----------
let rollActor (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Initiative _ -> None

let gains (op: Op) =
    match op with
    | ChangeGold(_, cp) -> cp > 0
    | CreateItem _
    | TransferItem _
    | PromiseReward _ -> true
    | _ -> false

let refusedToday =
    [ for run, story, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.truncate pages.Length

          for before, page in List.zip worlds pages do
              if page.Number > 0 && page.Round.IsNone then
                  let played = page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))

                  let context: Decide.Context =
                      { Rng = Rng.seeded 7UL
                        AttackedThisPage = Set.empty
                        Denials = Some { Denials.ofPage before played with Said = page.Input }
                        MayStopFighting = Set.empty
                        RoundPage = false
                        Budget = Decide.Budget.Unchecked }

                  let applied = Decide.applyInOrder context before (page.FirstOps |> Option.defaultValue page.Requested)

                  for refused in applied.Rejected do
                      if gains refused.Op && refused.Errors |> List.exists Denials.isDenial then
                          run, story, page.Number, (List.find Denials.isDenial refused.Errors), page.Input ]
    |> List.distinctBy (fun (_, story, _, reason, input) -> story, reason, input)

printfn "\ntoday's rules refuse a gain on %d different pages" refusedToday.Length
for reason, group in refusedToday |> List.groupBy (fun (_, _, _, reason, _) -> reason.Substring(0, min 60 reason.Length)) |> List.sortByDescending (snd >> List.length) |> List.truncate 25 do
    printfn "%4d %s" group.Length reason
for run, story, page, reason, input in refusedToday |> List.truncate 40 do
    printfn "- %s %s p%d %s | %s" run story page (reason.Substring(0, min 90 reason.Length)) (input.Substring(0, min 120 input.Length))
