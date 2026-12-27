// #380: the readers' files. dotnet fsi spikes/first-mystery-380/sample.fsx <first.jsonl> <runs folder> <out folder>
// 150 plans by lot, of ordinary stories only (no set fights, stand-offs or retold older books); each gives its first secret, its
// beat's What and the opening's situation, mixed. The first 48 of them with 10 to 24 pages give their pages.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let source, runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let random = Random 380
let text (name: string) (row: JsonElement) = match row.TryGetProperty name with | true, value -> value.GetString() | _ -> ""

let plans =
    File.ReadAllLines source
    |> Array.toList
    |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
    |> List.filter (fun row ->
        row.GetProperty("FromLead").GetBoolean()
        && [ "bell-"; "compass-"; "greyhollow-"; "lone-" ] |> List.exists (text "Story" row).StartsWith
        && not ((text "Run" row).Contains "-395"))
    |> List.randomShuffleWith random
    |> List.truncate 150

Directory.CreateDirectory(Path.Combine(out, "stories")) |> ignore

let texts =
    [ for index, plan in List.indexed plans do
          for part in [ "Truth"; "What"; "Situation" ] do
              if text part plan <> "" then index, part, text part plan ]
    |> List.randomShuffleWith random
    |> List.mapi (fun index (plan, part, words) -> $"s%03d{index + 1}", plan, part, words)

File.WriteAllLines(Path.Combine(out, "texts.jsonl"), texts |> List.map (fun (id, _, _, words) -> Json.serialize {| id = id; text = words |}))

let read =
    plans
    |> List.indexed
    |> List.filter (fun (_, plan) -> let pages = plan.GetProperty("Pages").GetInt32() in pages >= 10 && pages <= 24)
    |> List.truncate 48

for number, (_, plan) in List.indexed read do
    let story = text "Story" plan

    let pages =
        File.ReadLines(Path.Combine(runs, text "Run" plan, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.filter (fun saved -> $"{saved.Scenario}-s{saved.Seed}" = story)
        |> Seq.map _.Page
        |> Seq.sortBy _.Number

    File.WriteAllText(
        Path.Combine(out, "stories", $"p%02d{number + 1}.md"),
        String.concat
            "\n\n"
            [ yield "FIRST MYSTERY (the plan): " + text "Truth" plan
              for page in pages do
                  yield $"## Page {page.Number}\nPlayer: {page.Input}\n\n{page.Narration}" ]
    )

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    [ for id, plan, part, _ in texts -> $"{id}\t{plan}\t{part}"
      for number, (plan, _) in List.indexed read -> $"p%02d{number + 1}\t{plan}\tpages"
      for index, plan in List.indexed plans -> String.Join("\t", "plan", index, text "Run" plan + "/" + text "Story" plan) ]
)

printfn $"{plans.Length} plans, {texts.Length} texts, {read.Length} stories"
