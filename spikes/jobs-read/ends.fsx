/// How the side jobs of the saved stories went (docs/design/jobs-read.md). No model.
///   dotnet fsi spikes/jobs-read/ends.fsx <evals/runs> [from]
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine

type Keyed = { Key: string; Repeat: int option; Page: Page }

let root = fsi.CommandLineArgs[1]
let from = fsi.CommandLineArgs |> Array.tryItem 2 |> Option.defaultValue "20261224"

let stories (folder: string) =
    match RPGGen.Eval.StoryJudge.readStories folder with
    | Ok found when not found.IsEmpty -> found |> List.map (fun story -> $"{story.Scenario}/{story.Seed}", story.Pages)
    | _ ->
        match RPGGen.Eval.Jsonl.read<Keyed> (Path.Combine(folder, "pages.jsonl")) with
        | Ok lines ->
            lines
            |> List.groupBy (fun line -> line.Key, line.Repeat)
            |> List.map (fun ((key, _), lines) -> key, lines |> List.map _.Page |> List.sortBy _.Number)
        | Error _ -> []

let jobs (run: string) (key: string, pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let last = List.last worlds
    let steps = List.zip pages worlds

    [ for hook in last.Hooks do
          match hook.Place, hook.Taken, hook.Holder with
          | Some place, Some(quest, taken), ContactPerson asker when last.Quests.ContainsKey quest ->
              let has test = steps |> List.exists (fun (page, world) -> test page world)
              let before = has (fun page world -> page.Number < taken && world.Hooks |> List.exists (fun one -> one.Key = hook.Key) && World.isAtJob world hook)
              let been = has (fun page world -> page.Number > taken && World.isAtJob world hook)
              let ended = steps |> List.tryFind (fun (page, _) -> Evolve.pageEvents page |> List.exists (function QuestEnded(id, _) -> id = quest | _ -> false))
              let person = last.Characters[asker]
              let thing = place.Thing |> Option.bind last.Items.TryFind |> Option.bind (World.keeperOf last)
              let status, outcome =
                  match last.Quests[quest].Status with
                  | Active -> "open", ""
                  | Completed said -> "done", said
                  | Failed said -> "failed", said
              let here = ended |> Option.map (fun (_, world) -> World.present world |> List.exists (fun one -> one.Id = asker))
              {| Run = run; Story = key; Job = hook.Key; Status = status; ByRefusal = outcome.Contains "that they will not do it"
                 Before = before; Been = been; Dead = (person.Life = Dead); Hostile = (person.Attitude = Hostile)
                 Fetch = place.Fetch.IsSome; AskerHere = here; EndedOn = ended |> Option.map (fun (page, _) -> page.Number)
                 Holder = (match thing with Some who when who = asker -> "asker" | Some who when List.contains who last.Party -> "party" | Some who when who = place.Against -> "against" | Some _ -> "other" | None -> "-")
                 Stood = place.Stood; Doubted = place.Doubted
                 Tried = steps |> List.filter (fun (page, _) -> page.Requested |> List.exists (function CompleteQuest(id, _) -> id = quest | _ -> false)) |> List.map (fun (page, _) -> page.Number)
                 Back = steps |> List.filter (fun (page, world) -> page.Number > taken && steps |> List.exists (fun (earlier, there) -> earlier.Number > taken && earlier.Number < page.Number && World.isAtJob there hook) && World.present world |> List.exists (fun one -> one.Id = asker)) |> List.length
                 Taken = taken; Pages = pages.Length; ToAgainst = (thing |> Option.exists ((<>) asker) && not (thing |> Option.exists (fun who -> List.contains who last.Party)))
                 Mark = pages |> List.tryItem taken |> Option.map _.Narration |> Option.defaultValue "" |}
          | _ -> () ]

let all =
    Directory.GetDirectories root
    |> Array.filter (fun folder -> Path.GetFileName folder >= from && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.filter (fun folder -> File.ReadLines(Path.Combine(folder, "pages.jsonl")) |> Seq.exists _.Contains("\"HookTaken\""))
    |> Array.sort
    |> Seq.collect (fun folder -> try stories folder |> List.collect (jobs (Path.GetFileName folder)) with _ -> printfn "unread %s" (Path.GetFileName folder); [])
    // Stories played on from the same page are one.
    |> Seq.distinctBy (fun job -> job.Job, job.Mark, job.Status, job.EndedOn, job.Pages)
    |> List.ofSeq

let count name test = printfn "%-52s %d" name (all |> List.filter test |> List.length)
printfn "jobs taken: %d" all.Length
for status in [ "open"; "done"; "failed" ] do count status (fun job -> job.Status = status)
count "failed, not by the party's refusal" (fun job -> job.Status = "failed" && not job.ByRefusal)
count "been at its place before it was taken" _.Before
count "the same, and still open" (fun job -> job.Before && job.Status = "open")
count "asker dead at the end" _.Dead
count "asker hostile at the end" _.Hostile
count "open, been there, 5 pages or more since it was taken" (fun job -> job.Status = "open" && job.Been && job.Pages - job.Taken > 5)
for job in all do
    if job.Before || job.Dead || job.Hostile || job.Status = "failed" && not job.ByRefusal then
        printfn "%s %s %A taken p%d of %d: %s, refusal %b, before %b, dead %b, hostile %b, fetch %b, ended %A, asker there %A" job.Run job.Story job.Job job.Taken job.Pages job.Status job.ByRefusal job.Before job.Dead job.Hostile job.Fetch job.EndedOn job.AskerHere

for job in all |> List.filter (fun job -> job.Status = "open" && job.Been && job.Pages - job.Taken > 5) do
    printfn "%s %s %A taken p%d of %d: thing %s, fetch %b, stood %b, doubted %b, pages back with the asker %d, end asked %A" job.Run job.Story job.Job job.Taken job.Pages job.Holder job.Fetch job.Stood job.Doubted job.Back job.Tried
