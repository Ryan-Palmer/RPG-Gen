// #383: the event question "are the heroes at this place on this page?" in saved runs: how often it is not a sure yes on a
// page during which the log's party stood still. No model. Build first. dotnet fsi there.fsx <part of the runs' names>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let part = fsi.CommandLineArgs[1]

let rows =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter _.Contains(part) do
          match RPGGen.Eval.StoryJudge.readStories run with
          | Error _ -> ()
          | Ok stories ->
              for story in stories do
                  let calls = Path.Combine(run, "stories", $"{story.Scenario}-s{story.Seed}", "calls.jsonl")

                  if File.Exists calls then
                      let answers =
                          File.ReadLines calls
                          |> Seq.filter _.Contains("\"eventcheck\"")
                          |> Seq.choose (fun line ->
                              let call = JsonDocument.Parse(line).RootElement
                              let yes = Regex.Match(call.GetProperty("Odds").ToString(), @"YES (\d\.\d+)")
                              if yes.Success && call.GetProperty("Question").GetString().Contains "right at it now" then
                                  Some(call.GetProperty("Number").GetInt32(), float yes.Groups[1].Value)
                              else None)
                          |> Seq.groupBy fst
                          |> Map.ofSeq

                      for turn in Saved.turns (Path.GetFileName run, story) do
                          match answers.TryFind turn.Page.Number with
                          | Some found ->
                              let moved = turn.Page.Events |> List.exists _.IsPartyMoved
                              let sure = Seq.length found = 2 && found |> Seq.forall (fun (_, yes) -> yes >= 0.8)
                              moved, sure, World.placeName turn.After turn.After.PartyLocation, story.Scenario, story.Seed, turn.Page.Number
                          | None -> () ]

for moved in [ true; false ] do
    let these = rows |> List.filter (fun (one, _, _, _, _, _) -> one = moved)
    printfn "party moved on the page %b: asked %d, not a sure yes %d" moved these.Length (these |> List.filter (fun (_, sure, _, _, _, _) -> not sure) |> List.length)

for moved, sure, place, scenario, seed, page in rows do
    if not moved && not sure then printfn "  %s s%d p%d %s" scenario seed page place
