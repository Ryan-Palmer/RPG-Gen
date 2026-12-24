// #385 marks: saved turn pages whose words give an act to a member who cannot act, each turn taken again by the build
// this script stands beside (head: the same script in a checkout of v2).
//   dotnet fsi spikes/story-bugs/fallen-live.fsx pick <runs folder>            (no model: writes fallen-cases.tsv)
//   dotnet fsi spikes/story-bugs/fallen-live.fsx play <runs folder> <out.jsonl>  (Gemma, through gpu.sh)
#load "saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let part, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let cases = Path.Combine(__SOURCE_DIRECTORY__, "fallen-cases.tsv")

let unable (turn: Saved.Turn) =
    turn.Before.Party
    |> List.filter (fun id -> turn.Before.Characters.TryFind id |> Option.exists (Sheet.canAct >> not))

let refused (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.exists (function
        | Refused(who, why) -> List.contains who (unable turn) && (why.EndsWith "cannot act right now" || why.EndsWith " is dead")
        | _ -> false)

let recent =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, "20261219") >= 0)
    |> Array.sort

type Told =
    { Case: string
      Unable: string
      Input: string
      Beat: string
      Page: string }

match part with
| "pick" ->
    let found =
        [ for folder in recent do
              match StoryJudge.readStories folder with
              | Ok stories ->
                  for story in stories do
                      // One page a story, the first, so that one long fallen party does not fill the set.
                      match Saved.turns (Path.GetFileName folder, story) |> List.tryFind (fun turn -> turn.Page.Round.IsNone && refused turn) with
                      | Some turn -> turn, (unable turn).Length = turn.Before.Party.Length
                      | None -> ()
              | Error _ -> () ]

    let take count whole =
        let some = found |> List.filter (fun (_, all) -> all = whole) |> List.map fst
        printfn $"whole party {whole}: {some.Length} stories"
        some |> List.randomSampleWith (Random 385) (min count some.Length)

    let picked = take 28 false @ take 12 true

    File.WriteAllLines(
        cases,
        picked |> List.map (fun turn -> String.Join("\t", turn.Run, turn.Story, turn.Page.Number))
    )
| _ ->
    let http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let engine = Shared.create http Llm.defaults

    for line in File.ReadAllLines cases do
        match line.Split '\t' with
        | [| run; name; number |] ->
            let scenario, seed = let parts = name.Split '/' in parts[0], int parts[1]

            let story =
                StoryJudge.readStories (Path.Combine(runs, run))
                |> Result.defaultWith failwith
                |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)

            let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = int number)

            let header: StoryHeader =
                { LogVersion = Store.currentLogVersion
                  Id = name
                  Title = turn.Before.Bible.Title
                  Seed = Rng.scenarioSeed scenario seed
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }

            let states =
                unable turn
                |> List.map (fun id -> let who = turn.Before.Characters[id] in $"{who.Name} ({who.Life})")
                |> String.concat ", "

            match (Pipeline.turn engine header turn.Earlier turn.Page.Input ignore CancellationToken.None).Result with
            | Ok page ->
                let told = { Case = line; Unable = states; Input = turn.Page.Input; Beat = page.Beat; Page = page.Narration }
                File.AppendAllText(fsi.CommandLineArgs[3], Json.serialize told + "\n")
            | Error error -> printfn $"{line}: {error}"
        | _ -> failwith line
