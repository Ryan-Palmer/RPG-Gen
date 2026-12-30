// #498, docs/design/told-places.md section 6. No model. What people say of a place that the log has, by its name, and
// whether the party comes there later: dotnet fsi spikes/told-there-498/count.fsx <out folder>
#load "../refs.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let out = fsi.CommandLineArgs[1]
let bare (name: string) = Regex.Replace(name, "^the ", "", RegexOptions.IgnoreCase)
let names (place: string) (text: string) = text.Contains(bare place, StringComparison.OrdinalIgnoreCase)

let stories =
    Directory.GetDirectories runs
    |> Array.toList
    |> List.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, "20261227-12") > 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> List.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (fun ((scenario, _), saved) -> Path.GetFileName run, scenario, saved |> List.map _.Page |> List.sortBy _.Number))
    |> List.filter (fun (_, _, pages) -> pages.Length >= 10 && pages.Head.Number = 0)
    |> List.distinctBy (fun (_, _, pages) -> pages |> List.map _.Narration |> List.truncate 6)

/// The line of whoever answered on the page, as code put it after the beat.
let line (page: Page) =
    let found = Regex.Match(page.Beat, "([A-Z][^.“”]*?) says: “([^”]+)”")
    if found.Success then Some(found.Groups[1].Value, found.Groups[2].Value) else None

let tellings =
    [ for run, scenario, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty |> List.tail
          let along = List.zip pages worlds
          for page, world in along do
              match line page with
              | None -> ()
              | Some(who, says) ->
                  for place in world.Locations.Values do
                      if place.Id <> world.PartyLocation && names place.Name says then
                          let came = along |> List.tryFind (fun (later, there) -> later.Number > page.Number && there.PartyLocation = place.Id)
                          let been = along |> List.exists (fun (earlier, there) -> earlier.Number < page.Number && there.PartyLocation = place.Id)
                          run, scenario, page, who, says, place, been, came, pages, world ]
    |> List.distinctBy (fun (_, _, _, _, says, place, _, _, _, _) -> says, place.Id)

let pagesOf = stories |> List.sumBy (fun (_, _, pages) -> pages.Length)
let lines = stories |> List.sumBy (fun (_, _, pages) -> pages |> List.filter (line >> Option.isSome) |> List.length)
printfn "stories %d, pages %d, pages with somebody's line %d" stories.Length pagesOf lines
let cameTo = tellings |> List.filter (fun (_, _, _, _, _, _, _, came, _, _) -> came.IsSome)
printfn "lines that name another place of the log: %d; the party comes there later: %d; for the first time: %d" tellings.Length cameTo.Length (cameTo |> List.filter (fun (_, _, _, _, _, _, been, _, _, _) -> not been) |> List.length)
Directory.CreateDirectory out |> ignore
let text =
    [ for index, (run, scenario, page, who, says, place, been, came, pages, _) in List.indexed cameTo do
          let later, _ = came.Value
          $"## {index + 1} {run} {scenario}: told p{page.Number}, there p{later.Number}, been={been}\nPLACE {place.Name}: {place.Description}\n{who}: {says}\nINPUT: {later.Input}\nROLLS {later.Rolls.Length}\nPAGE: {later.Narration}\n" ]
File.WriteAllLines(Path.Combine(out, "came.md"), text)
File.WriteAllLines(Path.Combine(out, "all.txt"), [ for run, _, page, who, says, place, been, came, _, _ in tellings -> $"{place.Name} | been={been} came={came.IsSome} | {who}: {says}" ])
