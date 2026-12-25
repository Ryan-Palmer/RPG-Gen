// The files for the event readers of the whole-story test (docs/design/event-stories.md). No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-stories-469/sheets.fsx <out folder> <draw number> old=<run folder>,... new=<run folder>,...
// Writes <out>/stories/<code>.md (every page, then act 1's planned events, unmarked), <out>/key.json and counts.tsv by code.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let out = args[1]
let draw = Random(int args[2])

let stories =
    [ for arm in args |> Array.skip 3 do
          let parts = arm.Split '='

          for run in parts[1].Split ',' do
              match Images.readSet (Path.Combine(run, "pages.jsonl")) with
              | Error error -> failwithf "%A" error
              | Ok found ->
                  for scenario, seed, pages in found do
                      yield parts[0], Path.GetFileName run, scenario, seed, List.ofSeq pages ]
    |> List.sortBy (fun _ -> draw.Next())

Directory.CreateDirectory(Path.Combine(out, "stories")) |> ignore

let key, counts =
    stories
    |> List.mapi (fun index (arm, run, scenario, seed, pages) ->
        let code = $"S%02d{index + 1}"
        let arc = (Evolve.ofPages pages).Arc.Value

        let events =
            arc.Beats |> List.filter (fun beat -> beat.Act = 1) |> List.sortBy (fun _ -> draw.Next())

        let text =
            [ for page in pages do
                  yield $"## Page {page.Number}"
                  if page.Input <> "" then yield $"THE PLAYERS WROTE: {page.Input}"
                  yield ""
                  yield page.Narration
                  yield ""
              yield "# Planned events"
              for number, beat in List.indexed events do
                  yield $"{number + 1}. {beat.What}" ]

        File.WriteAllLines(Path.Combine(out, "stories", $"{code}.md"), text)

        // By code: the pages that the log calls reached or given, and the act's end.
        let logged =
            events
            |> List.indexed
            |> List.map (fun (number, beat) ->
                let given =
                    pages
                    |> List.tryFind (fun page ->
                        page.Events
                        |> List.exists (function
                            | BeatGiven(found, _) -> found = beat.Key
                            | _ -> false))
                    |> Option.map _.Number

                let at = beat.Reached |> Option.orElse given |> Option.map string |> Option.defaultValue "-"
                $"{number + 1}:{at}")
            |> String.concat " "

        let ended =
            arc.Acts
            |> List.tryPick (fun act -> if act.Number = 1 then act.Ended else None)
            |> Option.map string
            |> Option.defaultValue "-"

        $"\"{code}\": {{\"arm\": \"{arm}\", \"run\": \"{run}\", \"scenario\": \"{scenario}\", \"seed\": \"{seed}\"}}",
        $"{code}\t{arm}\t{scenario}\t{seed}\t{pages.Length - 1}\t{ended}\t{logged}")
    |> List.unzip

File.WriteAllText(Path.Combine(out, "key.json"), "{" + String.concat ",\n " key + "}")
File.WriteAllLines(Path.Combine(out, "counts.tsv"), "story\tarm\tscenario\tseed\tturns\tact 1 ended\tevent:page in the log" :: counts)
printfn $"{stories.Length} stories in {out}"
