// #498: the arrivals of saved stories, with what was told before each. No model. dotnet fsi spikes/told-there-498/arrivals.fsx <out.json>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

type Case =
    { Id: string; Run: string; Scenario: string; Page: int; Place: string; About: string; Input: string
      Event: bool; Road: bool; First: bool; Lines: ToldPlace.Telling list; Told: string }

let stories =
    Directory.GetDirectories runs
    |> Array.toList
    |> List.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, "20261227-12") > 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> List.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (fun ((scenario, seed), saved) -> Path.GetFileName run, $"{scenario}-s{seed}", saved |> List.map _.Page |> List.sortBy _.Number))
    |> List.filter (fun (_, scenario, pages) -> pages.Length >= 10 && pages.Head.Number = 0 && not (scenario.StartsWith "slate") && not (scenario.StartsWith "night"))
    |> List.distinctBy (fun (_, _, pages) -> pages |> List.map _.Narration |> List.truncate 6)

let cases =
    [ for run, scenario, pages in stories do
          let worlds = Pacing.worldsOf pages
          for index in 1 .. pages.Length - 1 do
              let before, after, page = worlds[index - 1], worlds[index], pages[index]
              let place = after.PartyLocation
              if before.PartyLocation <> place && before.Locations.ContainsKey place && page.Round.IsNone then
                  let earlier = List.truncate index pages
                  let lines = ToldPlace.since earlier before place
                  { Id = ""; Run = run; Scenario = scenario; Page = page.Number
                    Place = before.Locations[place].Name; About = before.Locations[place].Description; Input = page.Input
                    Event = page.Events |> List.exists _.IsBeatGiven; Road = page.Events |> List.exists _.IsRoadTaken
                    First = worlds |> List.truncate index |> List.forall (fun world -> world.PartyLocation <> place)
                    Lines = lines; Told = page.Narration } ]
    |> List.distinctBy (fun case -> case.Place, case.Lines, case.Told)
    |> List.mapi (fun index case -> { case with Id = sprintf "A%04d" (index + 1) })

let count test = cases |> List.filter test |> List.length
printfn "stories %d, arrivals %d" stories.Length cases.Length
printfn "with a telling %d; with an event %d; both %d; by road %d; first %d; typed not 'We go' %d" (count (fun c -> not c.Lines.IsEmpty)) (count _.Event) (count (fun c -> c.Event && not c.Lines.IsEmpty)) (count _.Road) (count _.First) (count (fun c -> not (c.Input.StartsWith "We go")))
printfn "lines each: %A" (cases |> List.countBy _.Lines.Length |> List.sort)
File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize cases)
