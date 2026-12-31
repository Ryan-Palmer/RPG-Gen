// Hand-overs that the page tells and the log leaves out: a job that ended with its thing still in the pack, a plain gift, and a
// second copy of a job's thing. No model.
//   dotnet fsi spikes/letters-leave/count.fsx <evals/runs> <first run> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
// First: the rule before the mend, as a module of its own (7c926e0d9 is the commit before it):
//   git show 7c926e0d9:src/RPGGen.Core/Rules/JobEnd.fs | sed 's/^module RPGGen.Core.JobEnd/&Before/' > .run/JobEndBefore.fs
#load "../story-bugs/saved.fsx"
#load "../../.run/JobEndBefore.fs"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Saved

let runs, first, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]

let worlds run story (pages: Page list) =
    let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    [ for index, page in List.indexed whole do
          if index > 0 then
              { Run = run; Story = story; Page = page; Earlier = List.take index whole; Before = worlds[index]; After = worlds[index + 1] } ]

let byHand =
    File.ReadAllLines others
    |> Seq.collect (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            // The notebook, the map and the counter are merged into the pages.
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> story.Pages |> worlds "hand" path
            | Error _ -> []
        with _ -> [])
    |> List.ofSeq

let pages =
    Seq.append
        byHand
        (stories runs
         |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet-2"))
         |> Seq.collect (fun story -> try turns story with _ -> []))
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let isFight (turn: Turn) = turn.Before.Combat.IsSome || turn.After.Combat.IsSome
let inParty (world: World) who = List.contains who world.Party
let holder (world: World) (item: Item) = Denials.holderOf world Set.empty (Id.item item.Id)

/// The page ends a job that is only to bring its thing to the asker: where is the thing after it, and was the asker there?
let ended (turn: Turn) =
    [ for hook in turn.Before.Hooks do
          match hook.Holder, hook.Taken, hook.Place with
          | ContactPerson who, Some(quest, _), Some place when World.isOpenJob turn.Before hook && turn.After.Quests[quest].Status.IsCompleted ->
              let where =
                  match place.Thing |> Option.bind turn.After.Items.TryFind with
                  | None -> "no thing known"
                  | Some item ->
                      match World.keeperOf turn.After item with
                      | Some keeper when keeper = who -> "with the asker"
                      | Some keeper when inParty turn.After keeper -> if World.present turn.After |> List.exists (fun one -> one.Id = who) then "STILL WITH A HERO, asker here" else "still with a hero, asker away"
                      | Some _ -> "with somebody else"
                      | None -> "lies somewhere"
              $"job ended ({place.Fetch}): {where}", turn, $"{quest} {place.Thing}"
          | _ -> () ]

let gives =
    Regex(@"\b(?:giv\w*|gave|hand(?:s|ed|ing)?|pass(?:es|ed|ing)?|offer\w*|deliver\w*|present(?:s|ed|ing)?|return(?:s|ed|ing)?|bring\w*|brought|lay\w*|laid|puts?|press(?:es|ed|ing)?|leav\w*|lend\w*|lent|surrender\w*|toss\w*|slid\w*|hold(?:s|ing)? out)\b", RegexOptions.IgnoreCase)
let sentences (text: string) = Regex.Split(text, @"(?<=[.!?;])\s+")

/// The player gives a hero's named thing, somebody is there to take it, and it stays with a hero.
let gifts (turn: Turn) =
    let before, page = turn.Before, turn.Page
    let takers = World.present before @ World.present turn.After |> List.distinctBy _.Id |> List.filter (fun one -> not (inParty before one.Id) && Sheet.canAct one)
    if isFight turn || takers.IsEmpty then [] else
    [ for item in before.Items.Values do
          match holder before item, turn.After.Items.TryFind item.Id with
          | Some who, Some after when inParty before who && not (item.Tags.Contains "destroyed") && sentences page.Input |> Array.exists (fun one -> Cues.namesThing one item && gives.IsMatch one) ->
              let hasOp = page.Requested @ (page.Rejected |> List.map _.Op) @ (page.FirstOps |> Option.defaultValue []) |> List.exists (function TransferItem(id, _) | DestroyItem(id, _) -> id = item.Id | _ -> false)
              let named = takers |> List.filter (fun taker -> Cues.namesSomeone taker.Name (Id.character taker.Id) page.Input)
              let to' = (if named.IsEmpty then takers else named) |> List.map _.Name |> String.concat "/"
              let stays = holder turn.After { after with Id = item.Id } |> Option.exists (inParty before)
              (if not stays then "gift: went" elif hasOp then "gift: stays, the answer had an op for it" else "gift: STAYS, no op")
              + (if named.IsEmpty then ", nobody named" else ""), turn, $"{Id.character who} {item.Name} -> {to'}"
          | _ -> () ]

/// The answer makes a thing with the name of a job's own thing while that one is elsewhere. The page may be the one that takes the job.
let copies (turn: Turn) =
    let created = Evolve.pageEvents turn.Page |> List.choose (function ItemCreated item -> Some item | _ -> None)
    [ for hook in turn.After.Hooks do
          match hook.Place |> Option.bind _.Thing |> Option.bind turn.Before.Items.TryFind with
          | Some thing ->
              for made in created do
                  if made.Id <> thing.Id && Names.thingKey made.Name = Names.thingKey thing.Name then
                      "second copy of a job's thing", turn, $"{made.Name}; the true one {thing.Holder}, made {made.Holder}, party at {turn.Before.PartyLocation}"
          | None -> () ]

/// The same for any thing: its op is refused because it lies elsewhere, and the answer makes another of its name.
let remade (turn: Turn) =
    let created = Evolve.pageEvents turn.Page |> List.choose (function ItemCreated item -> Some item | _ -> None)
    let refusals = turn.Page.Rejected @ (turn.Page.FirstRejected |> Option.defaultValue [])
    [ for no in refusals |> List.distinct do
          match no.Op with
          | TransferItem(id, _) when no.Errors |> List.exists _.Contains("only within one place") ->
              for made in created do
                  if made.Id <> id && turn.Before.Items.TryFind id |> Option.exists (fun item -> Names.thingKey item.Name = Names.thingKey made.Name) then
                      "refused from elsewhere and made again", turn, $"{made.Name}"
          | _ -> () ]

/// The thing of a quest or a job, still with a hero, its giver here and the thing named by the player: does the code of today ask?
let leftOver (turn: Turn) =
    let before, page = turn.Before, turn.Page
    let here = World.present before |> List.filter (fun one -> not (inParty before one.Id) && Sheet.canAct one)
    let answer = page.FirstOps |> Option.defaultValue page.Requested
    let today = if (QuestTerms.asked before answer).IsSome || (QuestTerms.unmoved before answer).IsSome then "asked today" else "NOT asked today"
    let moved (item: Item) = page.Requested |> List.exists (function TransferItem(id, _) | DestroyItem(id, _) -> id = item.Id | _ -> false)
    if isFight turn then [] else
    [ for quest in before.Quests.Values do
          let ofJob =
              before.Hooks |> List.tryPick (fun hook ->
                  match hook.Taken, hook.Holder, hook.Place |> Option.bind _.Thing |> Option.bind before.Items.TryFind with
                  | Some(id, _), ContactPerson who, Some item when id = quest.Id -> Some(item, who)
                  | _ -> None)
          let pairs =
              match ofJob with
              | Some(item, who) -> [ for one in here do if one.Id = who then item, one ]
              | None -> [ for item in QuestPaid.named before quest do for one in here do if QuestPaid.names quest one then item, one ]
          for item, one in pairs do
              if holder before item |> Option.exists (inParty before) && Cues.namesThing page.Input item && not (moved item) then
                  let state = if quest.Status = Active then "open" else "over"
                  $"thing named, not moved: {state}, job {ofJob.IsSome}, {today}", turn, $"{item.Name} -> {one.Name}" ]

/// The mend: where does `finish` answer otherwise than before it?
let mended (turn: Turn) =
    let page, world = turn.Page, turn.Before
    let scene = turn.Earlier |> List.tryLast |> Option.map (fun last -> $"{last.Input} {last.Beat} {last.Narration}") |> Option.defaultValue ""
    [ for ops in List.distinct [ page.Requested; page.FirstOps |> Option.defaultValue page.Requested ] do
          let now, before = JobEnd.finish world Set.empty scene page.Input page.Beat ops, JobEndBefore.finish world Set.empty scene page.Input page.Beat ops
          if now <> before then "THE MEND", turn, $"{List.except (fst before) (fst now)}" ]

let rows = pages |> List.collect (fun turn -> ended turn @ gifts turn @ copies turn @ remade turn @ leftOver turn @ mended turn)
let pagesOf some = some |> List.distinctBy (fun (_, turn, _) -> turn.Run, turn.Story, turn.Page.Number) |> List.length
printfn "pages %d, of them by hand %d in %d stories" pages.Length (pages |> List.filter (fun turn -> turn.Run = "hand") |> List.length) (byHand |> List.distinctBy _.Story).Length
for kind, some in rows |> List.groupBy (fun (kind, _, _) -> kind) |> List.sortBy fst do printfn "%s: %d on %d pages" kind some.Length (pagesOf some)
File.WriteAllLines(report, rows |> List.filter (fun (kind, _, _) -> not (kind.StartsWith "gift: went")) |> List.sortBy (fun (kind, _, _) -> kind) |> List.map (fun (kind, turn, what) ->
    let ops = turn.Page.Requested |> List.map (fun op -> (string op).Replace('\n', ' ')) |> String.concat "; "
    let no = turn.Page.Rejected |> List.map (fun one -> $"{one.Op} BECAUSE {one.Errors}") |> String.concat "; "
    $"{kind} | {turn.Run} {turn.Story} p{turn.Page.Number} | {what}\n   SAID {turn.Page.Input}\n   BEAT {turn.Page.Beat}\n   OPS {ops}\n   NO {no.Replace('\n', ' ')}"))
