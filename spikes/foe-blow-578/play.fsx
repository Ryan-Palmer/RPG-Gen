// #578, the live check: saved pages whose `Damage` was a being's blow, written again by this build. After a build:
//   dotnet fsi play.fsx pick               (no model: every such page of the count, once, to cases.tsv; newest first)
//   dotnet fsi play.fsx play <out.jsonl>   (Gemma, through gpu.sh: the page again, with the same words)
//   dotnet fsi play.fsx fallen <out.jsonl> (Gemma: the page after a fall, where a cruel foe now leaves)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let cases = Path.Combine(__SOURCE_DIRECTORY__, "cases.tsv")

let blows (turn: Saved.Turn) =
    let world = { turn.After with Combat = None }

    turn.Page.Requested
    |> List.choose (function
        | Damage(who, reason, _, kind) when
            turn.Page.Round.IsNone
            && turn.Before.Combat.IsNone
            && List.contains who turn.Before.Party
            && turn.Page.Events |> List.exists (function Damaged(hurt, _, _, why, _) -> hurt = who && why = reason | _ -> false)
            && (Blow.striker world who reason kind).IsSome
            ->
            Some reason
        | _ -> None)

/// The turn a line names; only its own run is read.
let turnOf (run: string, story: string, number: int) =
    match StoryJudge.readStories (Path.Combine(runs, run)) with
    | Ok found ->
        found
        |> List.filter (fun one -> $"{one.Scenario}/{one.Seed}" = story)
        |> List.collect (fun one -> Saved.turns (run, one))
        |> List.find (fun turn -> turn.Page.Number = number)
    | Error why -> failwith $"{run}: {why}"

let play (lines: (string * string * int) list) (out: string) =
    let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults

    for run, story, number in lines do
        let turn = turnOf (run, story, number)

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = story
              Title = turn.After.Bible.Title
              Seed = Rng.scenarioSeed (story.Split('/')[0]) (int (story.Split('/')[1]))
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        match (Pipeline.turn engine header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result with
        | Ok page ->
            let question =
                match Dangers.question (turn.Earlier @ [ page ]) with
                | Some(Dangers.Threatens foe) -> $"threatens? {foe.Name}"
                | Some(Dangers.Answered foe) -> $"answered? {foe.Name}"
                | None -> "none"

            File.AppendAllText(out, Json.serialize {| Run = run; Story = story; Asked = question; Page = page |} + "\n")
            let isRefused = page.FirstRejected |> Option.defaultValue [] |> List.exists (fun no -> no.Errors |> List.exists _.Contains("blow takes no hit points"))
            printfn $"{run} {story} p{number}: refused {isRefused}"
        | Error why -> printfn $"{run} {story} p{number}: ERROR {why}"

match List.ofArray fsi.CommandLineArgs |> List.skip 1 with
| [ "pick" ] ->
    [ for folder in Directory.GetDirectories runs |> Array.sortDescending do
          // Cheap first: most runs hold no such op at all.
          let path = Path.Combine(folder, "pages.jsonl")
          if File.Exists path && (File.ReadLines path |> Seq.exists _.Contains("\"Damage\":")) then
              match StoryJudge.readStories folder with
              | Ok found ->
                  for story in found do
                      for turn in Saved.turns (Path.GetFileName folder, story) do
                          if not (blows turn).IsEmpty then turn
              | Error _ -> () ]
    // The same words in the same story are one page.
    |> List.distinctBy (fun turn -> turn.Story, turn.Page.Input)
    |> List.map (fun turn -> $"{turn.Run}\t{turn.Story}\t{turn.Page.Number}")
    |> fun lines ->
        File.WriteAllLines(cases, lines)
        printfn $"{lines.Length} cases"
| [ "play"; out ] ->
    let lines = File.ReadAllLines cases |> Array.map (fun line -> let cells = line.TrimEnd().Split('\t') in cells[0], cells[1], int cells[2]) |> List.ofArray
    play lines out
| [ "fallen"; out ] ->
    play
        [ "20261228-001100-hunt3-1", "javelin/1", 5
          "20261229-115755-play-29-unseen-compass-6", "compass-36/6", 23 ]
        out
| other -> printfn "%A" other
