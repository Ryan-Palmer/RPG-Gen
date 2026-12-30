/// #582: how often an answer makes a thing of the same name as one that a hero here holds (`FoundTwice.ownAnew`). No model.
///   dotnet fsi count.fsx <report>      the saved runs with whole stories; the cases, with their words, go to the report only
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Story = { Scenario: string; Seed: int; Page: Page }

let read text = try Json.deserialize text |> Result.toOption with _ -> None

let pages =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              let lines = File.ReadLines path |> Seq.filter ((<>) "") |> Seq.choose (fun text -> (read text: Story option)) |> Seq.toList

              for (scenario, seed), story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let told = story |> List.map _.Page
                  let worlds = told |> List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty

                  for world, page in List.zip (List.take told.Length worlds) told do
                      let events = page.Events |> List.takeWhile (fun _ -> false)
                      let world = Evolve.fold world events
                      let made = page.Requested |> List.exists _.IsCreateItem
                      let found = if made then FoundTwice.ownAnew world page.Requested else []
                      let byWords = if made then FoundTwice.letGo page.Input (page.Requested |> List.mapi (fun index op -> index, op, world)) else []
                      Path.GetFileName run, scenario, seed, page, found, byWords ]

let asked = pages |> List.filter (fun (_, _, _, _, found, _) -> not found.IsEmpty)
let distinct = asked |> List.distinctBy (fun (_, _, _, page, _, _) -> page.Input, page.Beat)

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for run, scenario, seed, page, found, byWords in distinct do
          $"## {run} {scenario} s{seed} p{page.Number} words {byWords.Length}"
          $"IN: {page.Input}"
          $"BEAT: {page.Beat}"
          for at, item, take in found do
              $"  {item.Name} x{item.Quantity} of %A{item.Holder} -> %A{page.Requested[at]} | %A{take}" ]
)

printfn "%d pages, %d make a thing, %d asked (%d different), the pattern fires on %d"
    pages.Length
    (pages |> List.filter (fun (_, _, _, page, _, _) -> page.Requested |> List.exists _.IsCreateItem) |> List.length)
    asked.Length distinct.Length
    (pages |> List.filter (fun (_, _, _, _, _, byWords) -> not byWords.IsEmpty) |> List.length)
