/// The `deals` command: the page after a deal at the counter (#328, docs/design/trade-1b.md section 3, marks 3 to 5).
module RPGGen.Eval.DealsCommand

open System.IO
open System.Threading.Tasks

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
        for kind, count in scenes |> List.countBy _.Kind do
            printfn "%s %A %d" set kind count

        Task.FromResult 0)

/// Both arms of every scene, once. `texts.md` in the run's folder holds the pages with the line, for mark 4.
let run (set: string) (label: string) =
    let scenes = scenes set

    SetRun.whenSound (problems scenes) (fun () ->
        task {
            let! run = SetRun.start "deals" set $"{scenes.Length} scenes, both arms" 1 label

            let! outcomes =
                scenes
                |> List.indexed
                |> SetRun.ask run (fun _ (index, scene) -> DealSet.play run.Engine index scene)

            let outcomes = List.concat outcomes

            let texts =
                [ for outcome in outcomes do
                      if outcome.Told && outcome.Kind <> DealSet.Second then
                          $"## {outcome.Id} ({outcome.Kind})\n\nDeal: {outcome.Deal}\n\nPlayer: {outcome.Input}\n\n{outcome.Narration}\n" ]

            File.WriteAllLines(Path.Combine(run.Folder, "texts.md"), texts)
            let marks = DealSet.marks outcomes

            return
                [ for mark in marks do
                      let verdict = if mark.Passed then "pass" else "FAIL"

                      $"""{verdict}  {mark.Name}: with {Stats.format mark.With}, without {Stats.format mark.Without}  {String.concat " " mark.Ids}"""
                  for outcome in outcomes |> List.filter DealSet.over do
                      $"more than the price: {outcome.Id}, told {outcome.Told}: {-outcome.Coin} for {outcome.Price} copper"
                  for outcome in outcomes do
                      match outcome.Error with
                      | Some error -> $"no page: {outcome.Id}, told {outcome.Told}: {error}"
                      | None -> () ]
                |> SetRun.finish run marks
        })
