// More tuning lines for step A (#507), only from the places that were read. No model.
//   dotnet fsi spikes/earned-507/tune2.fsx <.run/507/key.jsonl> <seen.jsonl> <seen-lines.tsv> <out folder>
// `real`: saved lines both readers of the count called asking a person. `look`: saved lines both called looking.
// `swap`: a written asking line beside another hidden truth of the same notebook; its label comes from a labeller.
#load "rows.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Rows

type Spot = { Id: string; Truth: string; Pages: Page list }

let args = fsi.CommandLineArgs
let out = args[4]

let answers reader =
    [ for file in 1..4 do
          for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "answers", $"answers-{file}{reader}.txt")) do
              let found = Regex.Match(line, @"^s(\d+) (\d+) told=(\w+) asks=(\w+)")
              if found.Success then (int found.Groups[1].Value, int found.Groups[2].Value), found.Groups[4].Value ]
    |> Map.ofList

let first, second = answers "a", answers "b"

let item kind id asks truth (before: Page list) (input: string) =
    let company = Asked.company (PlayersView.world before (Evolve.ofPages before))

    let people =
        match Addressed.answerers (PlayersView.world before (Evolve.ofPages before)) company input with
        | Addressed.Only people | Addressed.Perhaps people -> people
        | Addressed.AnyoneHere -> company

    {| Id = id; Kind = kind; Asks = asks; Truth = truth; People = people |> List.map _.Name; Page = (List.last before).Narration; Input = input |}

let saved =
    [ for index, row in read args[1] |> List.indexed do
          for page in turns row do
              match first.TryFind(index + 1, page.Number), second.TryFind(index + 1, page.Number) with
              | Some one, Some other when one = other && one <> "no" ->
                  let stories = Images.readSet $"I:/Repos/RPGGen/evals/runs/{row.Run}/pages.jsonl" |> Result.defaultValue []

                  for scenario, seed, pages in stories do
                      if $"{scenario} s{seed}" = row.Story then
                          let kind = if one = "person" then "real" else "look"
                          item kind $"c{index + 1}p{page.Number}-{kind}" (one = "person") row.Truth (List.truncate page.Number pages) page.Input
              | _ -> () ]
    |> List.filter (fun item -> not item.People.IsEmpty)

let lines = File.ReadAllLines args[3] |> Array.map _.Split('\t') |> Array.filter (fun parts -> parts.Length = 4)

let swaps =
    [ for line in File.ReadAllLines args[2] do
          let spot = Json.deserialize<Spot> line |> Result.defaultWith failwith

          for parts in lines |> Array.filter (fun parts -> parts[0] = spot.Id) do
              let others =
                  (Evolve.ofPages spot.Pages).Notebook.Secrets |> List.map _.Truth |> List.filter ((<>) spot.Truth) |> List.truncate 2

              for index, truth in List.indexed others do
                  item "swap" $"{spot.Id}x{index + 1}-swap" false truth spot.Pages parts[2] ]

File.WriteAllLines(Path.Combine(out, "saved.jsonl"), saved |> List.map Json.serialize)
File.WriteAllLines(Path.Combine(out, "swap-items.jsonl"), swaps |> List.map Json.serialize)
File.WriteAllLines(Path.Combine(out, "swap-label-key.tsv"), swaps |> List.mapi (fun index item -> $"L{index + 1}\t{item.Id}"))

File.WriteAllText(
    Path.Combine(out, "swap-label.md"),
    swaps
    |> List.mapi (fun index item ->
        let people = String.concat "; " item.People
        $"# L{index + 1}\nTRUTH: {item.Truth}\nPEOPLE THERE: {people}\n\nLAST PAGE: {item.Page.Trim()}\n\nTHE PLAYER WRITES: {item.Input}\n\n")
    |> String.concat ""
)

printfn $"{saved |> List.countBy _.Kind}; swaps {swaps.Length}"
for item in saved do if item.Kind = "real" then printfn $"{item.Id} | {item.Truth} | {item.Input}"
