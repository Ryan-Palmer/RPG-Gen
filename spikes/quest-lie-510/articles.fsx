/// #510: things in saved stories whose names differ by an article alone: how each came to be made. No model.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Story = { Scenario: string; Seed: int; Page: Page }

let tryRead text : 'a option = try Json.deserialize text |> Result.toOption with _ -> None

let stories =
    [ for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let path = Path.Combine(run, "pages.jsonl")

          if File.Exists path then
              let lines = File.ReadLines path |> Seq.choose (fun text -> (tryRead text: Story option)) |> Seq.toList
              for (scenario, seed), story in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  $"{Path.GetFileName run} {scenario} s{seed}", story |> List.map _.Page |> List.distinctBy _.Number ]

let made =
    [ for name, pages in stories do
          let things =
              [ for page in pages do
                    let ofArc = page.Arced |> Option.defaultValue [] |> List.choose (function ItemCreated item -> Some item.Id | _ -> None) |> Set.ofList
                    for event in Evolve.pageEvents page do
                        match event with
                        | ItemCreated item -> page.Number, ofArc.Contains item.Id, item
                        | _ -> () ]

          let bare (name: string) = (Slug.ofName name).Split (char "-") |> Array.except [ "the"; "a"; "an" ] |> String.concat "-"
          for _, same in things |> List.groupBy (fun (_, _, item) -> bare item.Name) do
              let names = same |> List.distinctBy (fun (_, _, item) -> Slug.ofName item.Name)
              if names.Length > 1 then name, names ]

printfn "stories %d, with two such things %d, one of them the arc's %d" stories.Length made.Length
    (made |> List.filter (fun (_, names) -> names |> List.exists (fun (_, isArc, _) -> isArc)) |> List.length)

for name, names in made do
    printfn "%s: %s" name (names |> List.map (fun (page, isArc, item) -> $"""{item.Name} [%A{item.Holder}] (p{page}{if isArc then ", arc" else ""})""") |> String.concat " / ")
