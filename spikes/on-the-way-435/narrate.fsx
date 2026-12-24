// #435: writes the drawn pages again, with the fact line as it was (head) and as this build has it (new). Only the Storyteller is called.
// The line failed its marks and was taken out: this script builds only against commit 7e4103d5.
//   dotnet fsi spikes/on-the-way-435/narrate.fsx dry tune|set <out>          (no model: checks every request)
//   dotnet fsi spikes/on-the-way-435/narrate.fsx play tune|set <out> <seeds>  (through the GPU queue)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../same-images-381/common.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Common

let part, set, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let runs = "I:/Repos/RPGGen/evals/runs"

type Drawn =
    { Id: string
      Run: string
      Story: string
      Page: int
      Group: string
      Place: string }

let drawn =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, set + ".json")) |> Json.deserialize<Drawn list> |> orFail

let turns =
    let stories =
        drawn
        |> List.map _.Run
        |> List.distinct
        |> List.map (fun run -> run, StoryJudge.readStories (Path.Combine(runs, run)) |> orFail)
        |> Map.ofList

    drawn
    |> List.map (fun item ->
        let story = stories[item.Run] |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = item.Story)

        let source =
            { Code = item.Id
              Group = item.Group
              Run = item.Run
              Scenario = story.Scenario
              Seed = story.Seed
              Pages = story.Pages.Length }

        item, turnsOf source story.Pages |> List.find (fun turn -> turn.Number = item.Page))

let newRequest (turn: Turn) =
    let parts = narratorParts turn
    Prompts.narrateUser parts.Slice turn.Page.Input parts.Beat parts.Facts parts.Worn

let requests =
    turns
    |> List.map (fun (item, turn) ->
        let request = newRequest turn
        let line = $"the party goes to {item.Place}{Slice.thereAtTheEnd}"

        if request.Split(Slice.thereAtTheEnd).Length <> 2 || not (request.Contains line) then
            failwith $"{item.Id}: the line is not there once"

        item, turn, [ "head", request.Replace(Slice.thereAtTheEnd, ""); "new", request ])

let facts (turn: Turn) =
    (narratorParts turn).Facts |> List.map _.Replace(Slice.thereAtTheEnd, "")

printfn $"{requests.Length} pages, each request differs only in the line"

if part = "dry" then
    let _, _, arms = requests.Head
    printfn "%s" ((snd arms[1]).Substring(max 0 ((snd arms[1]).Length - 1500)))
else
    Directory.CreateDirectory out |> ignore
    let mode = (ModelGuard.detect "before the pages").Result
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
    let client = Llm.chatClient http Llm.defaults
    let agent = Llm.agent client "narrator" Prompts.narrator 0.9f

    let tell (request: string) =
        task {
            let! items = Llm.stream agent request CancellationToken.None |> TaskSeq.toListAsync

            let text =
                items
                |> List.choose (function
                    | Llm.Delta(text, _) -> Some text
                    | _ -> None)
                |> String.Concat
                |> _.Trim()

            // As `Pipeline.narrate`.
            let text = if text = "thought" || text.StartsWith "thought\n" then text.Substring(7).Trim() else text
            return if items |> List.exists _.IsCapped then "" else text
        }

    let written =
        [ for seed in 1 .. int fsi.CommandLineArgs[4] do
              for item, turn, arms in requests do
                  for arm, request in (if seed % 2 = 0 then List.rev arms else arms) -> seed, item, turn, arm, request ]
        |> TaskSeq.ofList
        |> TaskSeq.mapAsync (fun (seed, item, turn, arm, request) ->
            task {
                let! text = tell request
                let here = turn.Before.Locations[turn.Before.PartyLocation]

                return
                    Json.serialize
                        {| Id = item.Id
                           Seed = seed
                           Arm = arm
                           Group = item.Group
                           Place = item.Place
                           Input = turn.Page.Input
                           Party = turn.Before.Party |> List.map (fun who -> turn.Before.Characters[who].Name)
                           Here = here.Name
                           HereIs = here.Description
                           Beat = turn.Page.Beat
                           Facts = facts turn
                           Text = text |}
            })
        |> TaskSeq.toListAsync
        |> _.Result

    File.WriteAllLines(Path.Combine(out, "pages.jsonl"), written)
    printfn $"{written.Length} pages in {out}"
    (ModelGuard.ensure (ModelGuard.live mode) "after the pages (the result is not valid)").Wait()
