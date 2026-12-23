// #288 offline (no model). Samples to read, in an order fixed by the seed: first arrivals at a new place, and act 1
// turn pages with the act's question beside the player's input (did they pursue it, did the page move it on).
// Usage: dotnet fsi spikes/player-paced/sample.fsx <arrivals.txt> <pursuit.txt>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let turnPage (page: Page) = page.Number > 0 && page.Round.IsNone
let cut (limit: int) (text: string) =
    let text = text.Replace("\n", " ")
    if text.Length > limit then text.Substring(0, limit) + "..." else text

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for name, seed, pages in found do
                      if not (name.StartsWith "foe-") && (Evolve.ofPages pages).Arc.IsSome
                         && (pages |> Seq.filter turnPage |> Seq.length) >= 8 then
                          $"{Path.GetFileName folder}/{name}/{seed}", List.ofSeq pages ]

let rows =
    [ for name, pages in stories do
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          let mutable seen = Set.singleton worlds[1].PartyLocation
          let mutable earlier = ""
          for before, page, after in List.zip3 (List.truncate pages.Length worlds) pages (List.tail worlds) do
              if turnPage page && not (World.partyDead after) then
                  let arrived = not (seen.Contains after.PartyLocation)
                  seen <- seen.Add after.PartyLocation
                  match before.Arc |> Option.bind StoryArc.current with
                  | Some act when act.Number = 1 ->
                      let goal =
                          before.Arc
                          |> Option.bind (StoryArc.turnOf 1)
                          |> Option.map _.What
                          |> Option.defaultValue ""
                      let here = after.Locations[after.PartyLocation]
                      let reached = StoryArc.eventsOf page |> List.exists _.IsBeatReached
                      yield name, page, arrived, reached, act, goal, here, earlier
                  | _ -> ()
              earlier <- page.Narration ]

let random = Random 288
let shuffle list = list |> List.sortBy (fun _ -> random.Next())

let arrivals =
    rows |> List.filter (fun (_, _, arrived, _, _, _, _, _) -> arrived) |> shuffle |> List.distinctBy (fun (name, _, _, _, _, _, _, _) -> name) |> List.truncate 40

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for index, (name, page, _, _, act, _, here, _) in List.indexed arrivals do
          yield $"#{index + 1} p{page.Number} | ACT QUESTION: {act.Question}"
          yield $"  PLACE: {here.Name} - {cut 120 here.Description}"
          yield $"  INPUT: {cut 120 page.Input}"
          yield $"  PAGE: {cut 420 page.Narration}" ]
)

let pursuit =
    rows |> List.filter (fun (name, _, _, _, _, _, _, _) -> name.Contains "-long" || name.Contains "-cooperative" || name.Contains "soak")
    |> shuffle |> List.truncate 200

File.WriteAllLines(
    fsi.CommandLineArgs[2],
    [ for index, (_, page, _, _, act, goal, _, earlier) in List.indexed pursuit do
          yield $"#{index + 1}"
          yield $"  ACT QUESTION: {act.Question}"
          yield $"  VILLAIN: {act.Front.Name}. TURNING POINT: {goal}"
          yield $"  LAST PAGE: {cut 350 earlier}"
          yield $"  INPUT: {cut 200 page.Input}"
          yield $"  PAGE: {cut 700 page.Narration}" ]
)

File.WriteAllLines(
    fsi.CommandLineArgs[2] + ".key",
    [ for index, (name, page, _, reached, _, _, _, _) in List.indexed pursuit -> $"{index + 1} {name} {page.Number} {reached}" ]
)
printfn "%d arrivals, %d pursuit rows of %d act 1 pages" arrivals.Length pursuit.Length rows.Length
