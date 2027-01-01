// One of a job's thing (docs/design/one-job-thing.md): every saved page that the rules change. No model.
//   dotnet fsi spikes/one-job-thing/count.fsx <evals/runs> <file with paths of other pages.jsonl> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Saved

let runs, others, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let byHand =
    File.ReadAllLines others
    |> Seq.choose (fun path ->
        try
            let folder = DirectoryInfo(Path.GetDirectoryName path)
            match Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name with
            | Ok story -> Some(folder.Name, story.Pages)
            | Error _ -> None
        with _ -> None)

let ofRuns = stories runs |> Seq.map (fun (run, story) -> $"{run} {story.Scenario}/{story.Seed}", story.Pages)

type Keyed = { Key: string; Repeat: int option; Page: Page }

/// The job stories and trials of 24 and 25 December, which are saved by a key.
let keyed =
    Directory.GetDirectories runs
    |> Seq.filter (fun folder -> (Path.GetFileName folder).Contains "-334-" && File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Seq.collect (fun folder ->
        match Jsonl.read<Keyed> (Path.Combine(folder, "pages.jsonl")) with
        | Ok lines ->
            lines
            |> List.groupBy (fun line -> line.Key, line.Repeat)
            |> List.map (fun ((key, _), lines) -> $"{Path.GetFileName folder} {key}", lines |> List.map _.Page |> List.sortBy _.Number)
        | Error error -> eprintfn "%s: %s" folder error; [])

let names (world: World) op =
    match op with
    | TransferItem(item, Destination target) ->
        let name = world.Items.TryFind item |> Option.map (fun one -> $"{one.Name} ({one.Holder})") |> Option.defaultValue "?"
        $"{name} -> {target}"
    | CreateItem made -> $"made {made.Name} at {made.Destination}"
    | other -> string other

/// A kind that begins with "~" is only counted.
let all =
    [ for name, pages in Seq.concat [ byHand; ofRuns; keyed ] do
          let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
          let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

          for index, page in List.indexed whole do
              if index > 0 && page.Round.IsNone then
                  let before = worlds[index]
                  "~pages", ""
                  let hasThing =
                      before.Hooks |> List.exists (fun hook -> World.isOpenJob before hook && hook.Place |> Option.exists _.Thing.IsSome)
                  let tell kind (was: Op list) (now: Op list) =
                      if was <> now then
                          let gone = was |> List.except now |> List.map (names before) |> String.concat "; "
                          let come = now |> List.except was |> List.map (names before) |> String.concat "; "
                          [ kind, $"{name} p{index}\n   IN {page.Input}\n   BEAT {page.Beat}\n   - {gone}\n   + {come}" ]
                      else []
                  for what, ops in [ "", page.Requested; " (first answer)", Option.defaultValue [] page.FirstOps ] |> List.distinctBy snd do
                      if hasThing then
                          if what = "" then "~thing", ""
                          yield! tell $"1 a part or a promise{what}" ops (JobEnd.partly before page.Input ops)
                          yield! tell $"2 taken{what}" ops (JobEnd.recorded before Set.empty (fun _ -> true) page.Actions page.Rolls page.Input $"{page.Beat} {page.Summary}" ops)
                      let ops = JobEnd.partly before page.Input ops
                      match CoinKept.oneSided before (List.take index whole) page.Actions page.Input ops with
                      | Some(payer, gold, paid) ->
                          "~lone", ""
                          let taker = ops |> List.pick (function ChangeGold(who, _) -> before.Characters.TryFind who | _ -> None)
                          let isPlain = CoinKept.isPlainlyPaid payer taker gold page.Input
                          (if isPlain then "3 plainly paid" else "4 coin for one side, asked") + what, $"{name} p{index}\n   IN {page.Input}\n   BEAT {page.Beat}\n   {payer.Name} pays {taker.Name} {gold}"
                      | None -> () ]

let finds = all |> List.filter (fun (kind, _) -> not (kind.StartsWith "~"))
let count kind = all |> List.filter (fst >> (=) kind) |> List.length

let pair (text: string) = text.Substring(text.IndexOf '\n')
File.WriteAllLines(report, finds |> List.distinctBy (fun (kind, text) -> kind, pair text) |> List.sort |> List.map (fun (kind, text) -> $"## {kind}\n{text}\n"))
printfn "%d pages, %d with an open job's thing, %d answers with coin for one side" (count "~pages") (count "~thing") (count "~lone")
for kind, all in finds |> List.groupBy fst |> List.sortBy fst do
    printfn "%s: %d, different %d" kind all.Length (all |> List.distinctBy (snd >> pair) |> List.length)
