// What the two rules of jobs-in-play.md section 3a did in a run of `jobs play` (#334). No model, no job's secret printed.
// dotnet fsi spikes/side-quests-272/stops.fsx <run folder>
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"

open System.IO
open System.Text.Json.Nodes
open RPGGen.Core
open RPGGen.Engine

let node (parent: JsonNode) (name: string) =
    parent[name] |> Option.ofObj |> Option.defaultWith (fun () -> failwith name)

File.ReadAllLines(Path.Combine(fsi.CommandLineArgs[1], "pages.jsonl"))
|> Array.toList
|> List.map (fun line ->
    let parsed = JsonNode.Parse line |> Option.ofObj |> Option.get
    let page = (node parsed "Page").ToJsonString() |> Json.deserialize<Page>
    (node parsed "Key").GetValue<string>(), page |> Result.defaultWith failwith)
|> List.groupBy fst
|> List.iter (fun (key, keyed) ->
    let pages = keyed |> List.map snd
    printfn "%s" key

    for number in 1 .. pages.Length - 1 do
        let before = List.truncate number pages
        let page = pages[number]
        let world = Evolve.ofPages before
        let after = Evolve.fold world (Evolve.pageEvents page)
        let sights = JobVisit.told world before after page.Rolls

        [ match JobVisit.speaker world before page.Rolls with
          | Some speaker when speaker.IsLast -> $"{Id.character speaker.Person}'s last page"
          | Some speaker -> $"{Id.character speaker.Person}'s first page"
          | None -> ()
          if page.Beat.Contains "stands in the party's way, and will not have it." then
              "code says that they stand in the way"
          if page.Events |> List.exists _.IsGoalRefused then
              "goal stopped"
          for sight in sights |> List.filter _.IsNew do
              if page.Narration.Contains sight.Shown then
                  "sight added by code"
              else
                  "sight told by the storyteller"
          if sights |> List.exists (_.IsNew >> not) then
              "sight told again after a failed look"
          if page.Events |> List.exists _.IsQuestEnded then
              "job ended" ]
        |> function
            | [] -> ()
            | found -> printfn "  p%d: %s" number (String.concat ", " found))
