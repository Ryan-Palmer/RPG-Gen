// Every saved turn of our eval runs through `Writings` (docs/design/paper-read.md), no model: which lines read a writing, and which of those
// keep their roll. After `dotnet build RPGGen.slnx`: dotnet fsi spikes/paper-read/saved.fsx. Runs of a blind set or of the mechanics sheet
// are not opened.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let isOpen (run: string) =
    let name = (Path.GetFileName run).ToLowerInvariant()
    not (name.Contains "blind" || name.Contains "sheet" || name.Contains "mechanics")

let look (pages: Page list) =
    [ for before, page in List.pairwise pages do
          if page.Actions.Length > 0 && not (page.Input.StartsWith "/") then
              let earlier = pages |> List.takeWhile (fun other -> other.Number <= before.Number)
              let isMaybe = [ "read"; "seal"; "roll"; "fold"; "open"; "says"; "decipher"; "peruse"; "skim" ] |> List.exists ((page.Input + (page.Actions |> List.map _.Intent |> String.concat " ")).ToLowerInvariant().Contains)

              if isMaybe then
                  let world = Evolve.ofPages earlier

                  if world.Combat.IsNone then
                      let played =
                          page.Actions
                          |> List.map (fun action ->
                              action, page.Rolls |> List.filter (function Checked(who, _, _, _, _) | Refused(who, _) -> who = action.Actor | _ -> false))

                      for reading, isRead in Writings.onPage world earlier page.Input played do
                          let item = reading.Item |> Option.map _.Name |> Option.defaultValue "-"
                          let hard = match reading.Hard with Some hard -> string hard | None -> "plain"
                          $"{hard} | read then: {isRead} | {reading.Called} | {item} | {page.Input}" ]

let files = Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.filter (fun run -> isOpen run && File.Exists(Path.Combine(run, "pages.jsonl")))

let stories =
    files
    |> Array.collect (fun run ->
        File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
        |> Array.Parallel.choose (fun line -> match Json.deserialize<Scorecard.SavedPage> line with Ok saved -> Some saved | _ -> None)
        |> Array.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> Array.map (fun (_, saved) -> saved |> Array.map _.Page |> Array.sortBy _.Number |> Array.toList))

let found = stories |> Array.Parallel.collect (look >> List.toArray)
printfn "%d stories, %d turns, %d writings read" stories.Length (stories |> Array.sumBy (fun pages -> pages.Length - 1)) found.Length
for line, times in found |> Array.countBy id |> Array.sortBy fst do printfn "%d | %s" times (line.Replace('\n', ' '))
