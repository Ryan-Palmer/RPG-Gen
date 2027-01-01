// Whose spells every saved line is offered, by the build in the Eval's bin: run it on two builds and compare. No model.
//   dotnet fsi spikes/named-spell-caster/survey.fsx <list of pages.jsonl files> <rows.tsv>
// The rows hold the players' own words: keep them in .run, never in the repo.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

/// The pages of one file, by story.
let storiesOf (file: string) =
    [ for line in File.ReadAllLines file do
          if line.StartsWith "{" then
              use doc = JsonDocument.Parse line

              let text (name: string) =
                  match doc.RootElement.TryGetProperty name with
                  | true, value -> value.ToString()
                  | _ -> ""

              let inner =
                  match doc.RootElement.TryGetProperty "Page" with
                  | true, page when page.ValueKind = JsonValueKind.Object -> page
                  | _ -> doc.RootElement

              match Json.deserialize<Page>(inner.GetRawText()) with
              | Ok page -> (text "Scenario", text "Seed"), page
              | Error _ -> () ]
    |> List.groupBy fst
    |> List.map (snd >> List.map snd)

let rowsOf (file: string) =
    [ for pages in storiesOf file do
          for index, page in List.indexed pages do
              if index > 0 && page.Input <> "" then
                  let world = Evolve.ofPages (List.truncate index pages)

                  let offered =
                      Spellcasting.offeredCasters world page.Input world.Party
                      |> List.map Id.character
                      |> String.concat ","

                  let input = page.Input.Replace("\t", " ").ReplaceLineEndings " "
                  $"{file}\t{page.Number}\t{offered}\t{input}" ]

let rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.Parallel.collect (fun file ->
        try
            rowsOf file |> Array.ofList
        with error ->
            [| $"FAILED {file} {error.Message.ReplaceLineEndings String.Empty}" |])

File.WriteAllLines(fsi.CommandLineArgs[2], Array.sort rows)
printfn "%d rows, %d files failed" rows.Length (rows |> Array.filter _.StartsWith("FAILED") |> Array.length)
