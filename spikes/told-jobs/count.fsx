// Jobs that ask to be told (docs/design/told-jobs.md): which would end later in the saved stories, and when. No model.
//   dotnet fsi spikes/told-jobs/count.fsx <evals/runs> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Saved

let runs, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let byHand =
    File.ReadAllLines others
    |> Seq.choose (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> Some(folder.Name, story.Pages)
            | Error _ -> None
        with _ -> None)

let ofRuns = stories runs |> Seq.map (fun (run, story) -> $"{run} {story.Scenario}/{story.Seed}", story.Pages)

type Keyed = { Key: string; Repeat: int option; Page: Page }

/// The job stories and trials of 24 and 25 December, which are saved by a key.
let keyed =
    Directory.GetDirectories runs
    |> Seq.filter (fun folder -> (Path.GetFileName folder).Contains "-334-" && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Seq.collect (fun folder ->
        match Jsonl.read<Keyed> (Path.Combine(folder, "pages.jsonl")) with
        | Ok lines ->
            lines
            |> List.groupBy (fun line -> line.Key, line.Repeat)
            |> List.map (fun ((key, _), lines) -> $"{Path.GetFileName folder} {key}", lines |> List.map _.Page |> List.sortBy _.Number)
        | Error error -> eprintfn "%s: %s" folder error; [])

/// The world with this quest open still, and its step taken.
let held (quest: QuestId) note (world: World) =
    { world with
        Quests = world.Quests |> Map.change quest (Option.map (fun one -> { one with Status = Active; Notes = one.Notes @ [ note ] })) }

let finds =
    [ for name, pages in Seq.concat [ byHand; ofRuns; keyed ] do
          let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
          let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          let last = List.last worlds

          for hook in last.Hooks do
              match hook.Holder, hook.Taken, hook.Place with
              | ContactPerson who, Some(quest, taken), Some place ->
                  let asker = last.Characters[who].Name
                  let ending =
                      List.indexed whole
                      |> List.tryFind (fun (_, page) ->
                          page |> Evolve.pageEvents |> List.exists (function QuestEnded(ended, Completed _) -> ended = quest | _ -> false))
                  match ending with
                  | None ->
                      let asks = hook.Goal.Contains $"tell {asker}"
                      let words = if asks then whole |> List.map (fun page -> $"\n   p{page.Number} {page.Input}") |> String.concat "" else ""
                      "never ended", asks, $"{name} [{hook.Goal}]{words}"
                  | Some(index, page) ->
                      let isAway = not (World.present worlds[index + 1] |> List.exists (fun one -> one.Id = who))
                      let before = worlds[index]
                      // The ops of the answer, or the end that code wrote.
                      let ops = if page.Requested |> List.exists (function CompleteQuest(one, _) -> one = quest | _ -> false) then page.Requested else page.Requested @ [ CompleteQuest(quest, "") ]
                      let now = JobTelling.waiting before Set.empty page.Input page.Beat ops
                      let isLater = now <> ops
                      if not isLater then
                          (if isAway then "as before, giver away" else "as before"), hook.Goal.Contains $"tell {asker}", $"{name} p{index} {asker}: {place.Done}\n   IN {page.Input}"
                      else
                          let note = now |> List.pick (function UpdateQuest(one, note) when one = quest -> Some note | _ -> None)
                          let later = List.indexed whole |> List.skip (index + 1)
                          let told =
                              later |> List.tryFind (fun (at, page) ->
                                  let _, done' = JobTelling.finish (held quest note worlds[at]) Set.empty whole[at - 1].Beat page.Input page.Beat page.Requested
                                  done'.Contains quest)
                          let text =
                              [ $"{name} p{index} {asker} ({last.Characters[who].Life}): {hook.Goal}"
                                $"   END p{index} IN {page.Input}"
                                $"           BEAT {page.Beat}"
                                match told with
                                | Some(at, page) -> $"   TOLD p{at} IN {page.Input}\n           BEAT {page.Beat}"
                                | None -> $"   NEVER TOLD in {later.Length} more pages"
                                for at, page in later do
                                    if (told |> Option.forall (fun (one, _) -> at < one)) && (Cues.namesSomeone asker (Id.character who) page.Input || World.present worlds[at] |> List.exists (fun one -> one.Id = who)) then
                                        $"   ... p{at} IN {page.Input}" ]
                          (if told.IsSome then "later, told" else "later, not told"), true, String.concat "\n" text
              | _ -> () ]

File.WriteAllLines(report, finds |> List.sort |> List.map (fun (kind, asks, text) -> $"## {kind} (asks to be told: {asks})\n{text}\n"))
for (kind, asks), all in finds |> List.groupBy (fun (kind, asks, _) -> kind, asks) |> List.sortBy fst do
    printfn "%s, asks to be told %b: %d" kind asks all.Length
