// #539, marks S1 to S3: #509's strike question, once, as play asks it, on the lines of count.fsx that it had not been asked (strikes.cjs).
//   bash gpu.sh 539 bash spikes/harmless-clubs-429/build.sh <build> ../named-blows-539/ask.fsx <runs> <folder of count.fsx> <ids already asked, by comma>
#load "words.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "ask.fsx")) |> Array.tail
let asked = args[2].Split ',' |> Set.ofArray

let aims =
    File.ReadLines(Path.Combine(args[1], "reader1.txt"))
    |> Seq.map (fun line -> let parts = line.Split ' ' in parts[0], (parts[1].Replace("?", ""), parts[2].Replace("?", "")))
    |> Map.ofSeq

let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)) Llm.defaults
let started = Diagnostics.Stopwatch.StartNew()

let answers =
    [ for line in File.ReadLines(Path.Combine(args[1], "key.jsonl")) do
          let row = JsonDocument.Parse(line).RootElement
          let text (name: string) = row.GetProperty(name).GetString()
          let id = text "id"
          let aim, keep = aims[id]
          let group = if aim = "N" then (if keep.Contains(text "struck") then "S1 helped" else "S2 no blow") else "S3 a blow"

          // The Silent Guard's line means a blow at somebody else: in no mark.
          if not (asked.Contains id) && (aim = "N" || aim.Contains(text "struck")) then
              match StoryJudge.readStories (Path.Combine(args[0], text "run")) with
              | Error error -> failwithf "%s: %A" id error
              | Ok stories ->
                  let story = stories |> List.find (fun one -> $"{one.Scenario}/{one.Seed}" = text "story")
                  let number = row.GetProperty("page").GetInt32()
                  let page = story.Pages |> List.find (fun page -> page.Number = number)
                  let world = story.Pages |> List.takeWhile (fun page -> page.Number < number) |> Evolve.ofPages
                  let act = page.Actions |> List.find (fun (act: PlannedAction) -> act.Kind.IsAttack && world.Characters[act.Actor].Name = text "hero")
                  let settled, calls = (SideQuestions.askStrike engine world page.Input act CancellationToken.None).Result
                  let has name = calls |> List.exists (fun call -> call.Agent = name)
                  if not (has "strikeasked") then failwith $"{id}: not asked"
                  let gone = settled <> act
                  printfn "%s | %s | %s%s | %s: %s" id group (if gone then "TAKEN AWAY" else "stays") (if has "strikefailed" then " (no odds)" else "") (text "hero") page.Input
                  group, gone ]

printfn ""
for group, some in answers |> List.groupBy fst |> List.sortBy fst do
    printfn "%s: asked %d, taken away %d" group some.Length (some |> List.filter snd |> List.length)
printfn "%d lines, %.0f s" answers.Length started.Elapsed.TotalSeconds
