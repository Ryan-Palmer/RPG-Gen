// #557: every saved page where typed words were read as an ask to join (`joinasked`) or as a doubt (`joinoutside`), and
// whether a step that such a page skips had anything to ask there: a truth that waits (#507), somebody here who may tell what
// they hide (#444), a job nobody has told (#334), an act two heroes share (#440). "Had" is an upper limit: each step
// but the last then asks the model. No model.
//   dotnet fsi spikes/join-misread-557/steps.fsx
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let marked (name: string) (page: Page) = page.Timings.TryFind name |> Option.exists (fun value -> value > 0.0)

let turns =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Seq.filter (fun run -> Path.GetFileName run >= "20261222-15")
    |> Seq.filter (fun run -> File.Exists $"{run}/pages.jsonl")
    // Only the runs that hold such a page: folding every world is slow.
    |> Seq.map (fun run -> run, File.ReadAllText $"{run}/pages.jsonl")
    |> Seq.filter (fun (_, text) -> text.Contains "\"joinasked\":1" || text.Contains "\"joinoutside\":1")
    |> Seq.collect (fun (run, _) ->
        match RPGGen.Eval.StoryJudge.readStories run with
        | Ok stories -> stories |> List.collect (fun story -> Saved.turns (Path.GetFileName run, story))
        | Error _ -> [])
    |> Seq.filter (fun turn -> marked "joinasked" turn.Page || marked "joinoutside" turn.Page)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let had (turn: Saved.Turn) =
    let world, pages = turn.Before, turn.Earlier
    let company = Asked.company (PlayersView.world pages world)

    [ if not company.IsEmpty && not (Notebook.waiting world).IsEmpty then
          "truth"
      if not (Truths.mayTell pages company).IsEmpty then
          "hides"
      if not (JobOffer.untold world pages.Length).IsEmpty then
          "job"
      if Helping.joined world turn.Page.Actions <> turn.Page.Actions then
          "shared" ]

for (kind, input), same in
    turns
    |> List.groupBy (fun turn -> (if marked "joinasked" turn.Page then "ASKED" else "DOUBT"), turn.Page.Input)
    |> List.sortBy fst do
    let steps = same |> List.collect had |> List.countBy id |> List.map (fun (step, count) -> $"{step} {count}") |> String.concat ", "
    let line = input.Replace("\n", " ")
    printfn $"{kind} {same.Length} pages; had: {steps} | {line[.. min 110 (line.Length - 1)]}"

printfn $"{turns.Length} different pages"
