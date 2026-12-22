/// #281: the cause check (Settle.settleCauses) asked about the Poisoned and Frightened on a story run's saved turn pages.
/// It shows what the check drops, not how the story would then have gone on.
///   dotnet fsi spikes/no-cause-281/cause-pages.fsx <run>[,<run>...]              (no model: counts only)
///   dotnet fsi spikes/no-cause-281/cause-pages.fsx <run>[,<run>...] <out folder>  (asks; writes verdicts.tsv, and sheet.md for a
///                                                                             reader, who sees no verdict)
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.toList |> List.tail
let runs = RunsRoot.folder Context.repoRoot

type Asked =
    { Story: string
      Number: int
      World: World
      Said: string
      Page: Page
      /// The page's accepted ops.
      Ops: Op list }

/// Each turn page with the world before it.
let pages =
    [ for name in args.Head.Split ',' do
          let folder = Directory.GetDirectories runs |> Array.filter _.EndsWith("-" + name) |> Array.exactlyOne

          let saved =
              File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
              |> Array.toList
              |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)

          for (scenario, seed), lines in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
              let told, _ =
                  (Evolve.empty, lines |> List.map _.Page |> List.sortBy _.Number)
                  ||> List.mapFold (fun world page ->
                      let rejected = page.Rejected |> List.map _.Op

                      { Story = $"{name} {scenario} {seed}"
                        Number = page.Number
                        World = world
                        Said = if page.Round.IsSome then Commands.roundSaid world page.Actions else page.Input
                        Page = page
                        Ops = page.Requested |> List.filter (fun op -> not (List.contains op rejected)) },
                      Evolve.fold world (Evolve.pageEvents page))

              yield! told |> List.filter (fun asked -> asked.Number > 0) ]

/// A party member failed a check on the page.
let failed (asked: Asked) =
    asked.Page.Rolls
    |> List.exists (function
        | Checked(who, _, _, _, false) -> List.contains who asked.World.Party
        | _ -> false)

let onHero (asked: Asked) op =
    Causes.askedAbout op |> Option.exists (fun (who, _) -> List.contains who asked.World.Party)

let gives (list: Asked list) = list |> List.sumBy (fun asked -> asked.Ops |> List.choose Causes.askedAbout |> List.length)
let count test list = list |> List.filter test |> List.length
let failures = pages |> List.filter failed

let show (name: string) (opsOf: Asked -> Op list) =
    printfn "%s: after a failed check (%d pages): a hero is Poisoned or Frightened on %d; no op at all on %d" name failures.Length (failures |> count (fun asked -> opsOf asked |> List.exists (onHero asked))) (failures |> count (opsOf >> List.isEmpty))

printfn "%d turn pages, %d conditions to ask about, %d of them on a round of a fight" pages.Length (gives pages) (pages |> List.filter _.Page.Round.IsSome |> gives)
show "as saved" _.Ops

match args.Tail with
| [] -> ()
| out :: _ ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the run").Result
    Directory.CreateDirectory out |> ignore

    let settled =
        [ for asked in pages do
              if gives [ asked ] > 0 then
                  let answer: Resolution =
                      { Beat = asked.Page.Beat
                        Time = Moments 6
                        Ops = asked.Ops
                        Illustration = { Shot = ""; Mood = "" }
                        Summary = "" }

                  let kept, verdicts, _ = (Settle.settleCauses engine asked.World asked.Said answer CancellationToken.None).Result
                  asked, kept.Ops, verdicts ]

    (ModelGuard.ensure (ModelGuard.live mode) "after the run").Wait()
    let keptOps = settled |> List.map (fun (asked, ops, _) -> (asked.Story, asked.Number), ops) |> Map.ofList
    show "with the check" (fun asked -> keptOps.TryFind(asked.Story, asked.Number) |> Option.defaultValue asked.Ops)

    let each = [ for asked, _, verdicts in settled do for op, keep, odds in verdicts -> asked, op, keep, odds ]

    File.WriteAllLines(
        Path.Combine(out, "verdicts.tsv"),
        [ for index, (asked, op, keep, odds) in List.indexed each ->
              String.concat "\t" [ string (index + 1); (if keep then "keep" else "drop"); asked.Story; string asked.Number; Json.serialize op; Json.serialize odds ] ]
    )

    File.WriteAllLines(
        Path.Combine(out, "sheet.md"),
        [ for index, (asked, op, _, _) in List.indexed each ->
              $"## {index + 1}\n\nPlayer: {asked.Said}\n\nWhat happened: {asked.Page.Beat}\n\nGiven: {Json.serialize op}\n" ]
    )

    printfn "dropped %d of %d; sheet and verdicts in %s" (each |> count (fun (_, _, keep, _) -> not keep)) each.Length out
