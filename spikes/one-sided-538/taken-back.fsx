// #538: the rule TakenBack on every saved run that this build reads, on the ops each page kept. No model.
//   dotnet fsi spikes/one-sided-538/taken-back.fsx     (after dotnet build src/RPGGen.Eval)
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

let read (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Trim() <> "")
    |> Seq.map (fun line ->
        let row = JsonDocument.Parse(line).RootElement

        let text (name: string) =
            match row.TryGetProperty name with
            | true, value -> value.ToString()
            | _ -> ""

        (text "Key", text "Scenario", text "Seed", text "Repeat"), row.GetProperty("Page").Deserialize<Page> Json.options)
    |> Seq.toList
    |> List.groupBy fst

/// The runs from before gold only (#329), through the Eval's own reader.
let readOld (file: string) =
    match Images.readSet file with
    | Ok stories ->
        Some [ for scenario, seed, pages: Page list in stories -> ("", string scenario, string seed, ""), pages |> List.map (fun page -> ("", string scenario, string seed, ""), page) ]
    | Error _ -> None

/// Without the narrowing: the same sums, whatever the words, the goods and the size.
let isLike (recent: Map<CharacterId, int64> list) (party: CharacterId list) (page: Page) =
    let paid =
        TakenBack.recent [ page ] |> List.head

    paid.Count >= 2
    && paid |> Map.forall (fun who gold -> gold < 0L && List.contains who party)
    && recent |> List.exists (Map.filter (fun who _ -> List.contains who party) >> (=) (paid |> Map.map (fun _ gold -> -gold)))

let mutable unread = 0

let rows =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              match (try Some(read file) with _ -> (try readOld file with _ -> None)) with
              | None -> unread <- unread + 1
              | Some stories ->
                  for (key, scenario, seed, _), rows in stories do
                      let pages = rows |> List.map snd |> List.sortBy _.Number
                      let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for index, (page, world) in List.zip pages (worlds |> List.take pages.Length) |> List.indexed do
                          let recent = TakenBack.recent (List.take index pages)

                          let pays =
                              Evolve.pageEvents page
                              |> List.exists (function
                                  | GoldChanged(who, gold) -> gold < 0 && List.contains who world.Party
                                  | _ -> false)

                          if pays then
                              // The ops that Core let through, each with the world before the page.
                              let refused = page.Rejected |> List.map _.Op
                              let ops = page.Requested |> List.filter (fun op -> not (List.contains op refused))

                              let denials =
                                  { Denials.ofPage world [] with
                                      Said = page.Input
                                      Recent = recent }

                              {| Name = $"{Path.GetFileName folder} {key}{scenario} s{seed} p{page.Number}"
                                 Page = page
                                 Caught = page.Round.IsNone && not (TakenBack.suspected denials (ops |> List.mapi (fun at op -> at, op, world))).IsEmpty
                                 Like = isLike recent world.Party page |} ]

let pages = rows |> List.distinctBy _.Page.Narration
let caught = pages |> List.filter _.Caught
printfn $"{unread} runs not read; a hero pays on {pages.Length} different pages; caught {caught.Length}"

for row in caught do
    printfn $"CAUGHT {row.Name} | {row.Page.Input}"

for row in pages |> List.filter (fun row -> row.Like && not row.Caught) do
    printfn $"LEFT   {row.Name} | {row.Page.Input}"
