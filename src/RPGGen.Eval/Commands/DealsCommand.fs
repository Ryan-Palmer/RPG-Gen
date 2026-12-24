/// The `deals` command: the page after a deal at the counter (#328, docs/design/trade-1b.md section 3, marks 3 to 5).
module RPGGen.Eval.DealsCommand

open System.IO
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let private scenes (set: string) = DealSet.load (Path.Combine(Context.repoRoot, "evals", "deals", $"{set}.json"))

let private problems (scenes: DealSet.Scene list) =
    [ for scene in scenes do
          match DealSet.page scene with
          | Error error -> $"{scene.Id}: {error}"
          | Ok page ->
              match DealSet.unpayable scene page with
              | Some problem -> $"{scene.Id}: {problem}"
              | None -> ()

          if (scene.Kind = DealSet.Second) <> scene.Second.IsSome then
              $"{scene.Id}: only a scene that buys more names a second thing"

      for id, count in scenes |> List.countBy _.Id do
          if count > 1 then
              $"{id}: {count} scenes" ]

/// `--check`: every deal struck by Core, and how many scenes of each kind. No model.
let check (set: string) =
    let scenes = scenes set

    SetRun.whenSound (problems scenes) (fun () ->
        for (kind, sale), count in
            scenes |> List.countBy (fun scene -> scene.Kind, not scene.Sold.IsEmpty) |> List.sort do
            printfn "%s %A, %s %d" set kind (if sale then "the party sold" else "bought only") count

        Task.FromResult 0)

/// The marks of these outcomes, and what else is read by hand.
let private readable (outcomes: DealSet.Outcome list) (marks: DealSet.Mark list) =
    [ for mark in marks do
          let verdict = if mark.Passed then "pass" else "FAIL"

          $"""{verdict}  {mark.Name}: with {Stats.format mark.With}, without {Stats.format mark.Without}  {String.concat " " mark.Ids}"""
      for outcome in outcomes |> List.filter DealSet.over do
          $"more than the price: {outcome.Id}, told {outcome.Told}: {-outcome.Coin} for {outcome.Price} gold"
      for outcome in outcomes do
          match outcome.Error with
          | Some error -> $"no page: {outcome.Id}, told {outcome.Told}: {error}"
          | None -> () ]

/// The scenes run in this many jobs, so that no job holds the GPU for long.
let parts = 3

/// Both arms of every scene of one part (of the whole set without one), once. `texts.md` in the run's folder holds the pages
/// with the line, for mark 4.
let run (set: string) (part: int option) (label: string) =
    let scenes = scenes set

    let chosen =
        scenes
        |> List.indexed
        |> List.filter (fun (index, _) -> part |> Option.forall (fun part -> index * parts / scenes.Length = part - 1))

    SetRun.whenSound (problems scenes) (fun () ->
        task {
            let! run = SetRun.start "deals" set $"{chosen.Length} scenes, both arms" 1 label

            let! outcomes = chosen |> SetRun.ask run (fun _ (index, scene) -> DealSet.play run.Engine index scene)

            let outcomes = List.concat outcomes

            let texts =
                [ for outcome in outcomes do
                      if outcome.Told && outcome.Kind <> DealSet.Second then
                          $"## {outcome.Id} ({outcome.Kind})\n\nDeal: {outcome.Deal}\n\nPlayer: {outcome.Input}\n\n{outcome.Narration}\n" ]

            File.WriteAllLines(Path.Combine(run.Folder, "texts.md"), texts)
            let marks = DealSet.marks outcomes
            return SetRun.finish run marks (readable outcomes marks)
        })

/// `deals score <run>,<run>,<run>`: the marks over the parts of one set, each scene once. No model.
let score (set: string) (runs: string list) =
    let outcomes =
        runs
        |> List.collect (fun run ->
            Path.Combine(RunsRoot.folder Context.repoRoot, run, "outcomes.jsonl")
            |> File.ReadAllLines
            |> Array.toList
            |> List.collect (fun line ->
                match Json.deserialize<DealSet.Outcome list> line with
                | Ok outcomes -> outcomes
                | Error error -> failwith $"{run}: {error}"))

    let wanted =
        [ for scene in scenes set do
              for told in [ true; false ] -> scene.Id, told ]

    let found = outcomes |> List.map (fun outcome -> outcome.Id, outcome.Told)

    if List.sort wanted <> List.sort found then
        eprintfn "the runs hold %d of the set's %d pages, or some twice" found.Length wanted.Length
        2
    else
        DealSet.marks outcomes |> readable outcomes |> List.iter (printfn "%s")
        0

let private talk () = TalkSet.load (Path.Combine(Context.repoRoot, "evals", "deals", "talk.json"))

let private talkProblems (items: TalkSet.Item list) =
    [ for item in items do
          match TalkSet.page item with
          | Error error -> $"{item.Id}: {error}"
          | Ok _ -> ()

          if not (List.contains item.Want DealTalk.answers) then
              $"{item.Id}: no answer {item.Want}"

      for id, count in items |> List.countBy _.Id do
          if count > 1 then
              $"{id}: {count} items" ]

/// `--set talk --check`: the deal question's tuning set. No model.
let checkTalk () =
    let items = talk ()

    SetRun.whenSound (talkProblems items) (fun () ->
        for want, count in items |> List.countBy _.Want do
            printfn "talk %s %d" want count

        Task.FromResult 0)

/// `--set talk`: the deal question alone (question B).
let runTalk (repeats: int) (label: string) =
    let items = talk ()

    SetRun.whenSound (talkProblems items) (fun () ->
        task {
            let! run = SetRun.start "deal talk" "talk" $"{items.Length} items" repeats label
            let! outcomes = items |> SetRun.ask run (TalkSet.ask run.Engine)

            let mistakes =
                [ for want, wrong, ids in TalkSet.mistakes outcomes ->
                      $"""{want} {if want = "ENDED" then "charged again" else "dropped"}: {Stats.format wrong}  {String.concat " " ids}""" ]

            return SetRun.finish run mistakes mistakes
        })
