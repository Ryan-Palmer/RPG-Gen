// The sentence that a person says (#469, docs/design/way-to-event.md): saved pages on which a person of the plan is
// asked, played again as one whole turn each. A try on which code told no way in a person's mouth is played again with
// other dice, up to three times. No new try after 150 s.
//   bash <main>/.run/gpu.sh <who> dotnet fsi spikes/way-said-469/play.fsx <out folder> <run folder>:<page>...
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let clock = Diagnostics.Stopwatch.StartNew()

for number, spec in fsi.CommandLineArgs[2..] |> Array.indexed do
    let cut = spec.LastIndexOf ':'
    let run, at = spec.Substring(0, cut), int (spec.Substring(cut + 1))

    let pages =
        Images.readSet (Path.Combine(run, "pages.jsonl"))
        |> Result.defaultWith (fun error -> failwithf "%A" error)
        |> List.ofSeq
        |> List.collect (fun (_, _, pages) -> List.ofSeq pages)

    let before = List.takeWhile (fun (page: Page) -> page.Number < at) pages
    let saved = pages |> List.find (fun page -> page.Number = at)

    let rec attempt (seed: uint64) =
        if seed < 3UL && clock.Elapsed.TotalSeconds < 150.0 then
            let header: StoryHeader =
                { LogVersion = Store.currentLogVersion
                  Id = "way-said"
                  Title = "The Story"
                  Seed = 469UL + seed
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }

            match (Pipeline.turn engine header before saved.Input ignore CancellationToken.None).Result with
            | Error error -> printfn $"{number + 1} seed {seed}: failed {error}"
            | Ok page ->
                let person =
                    World.present (Evolve.ofPages before)
                    |> List.tryFind (fun person ->
                        WayClue.told page.Events |> Option.exists (fun words -> words.Contains(person.Name, StringComparison.OrdinalIgnoreCase)))

                let words = defaultArg (WayClue.told page.Events) "-"
                printfn $"{number + 1} seed {seed}: {clock.Elapsed.TotalSeconds:F0} s; way: {words}"

                match person with
                | Some person ->
                    File.WriteAllText(
                        Path.Combine(out, $"P{number + 1}.md"),
                        $"THE PLAYERS WROTE: {saved.Input}\n\n{page.Narration}\n\nTHE NEWS: {words}\nTHE PERSON: {person.Name}\n"
                    )
                | None -> attempt (seed + 1UL)

    attempt 0UL

printfn $"{clock.Elapsed.TotalSeconds:F0} s in all"
