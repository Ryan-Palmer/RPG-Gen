/// #281: the cause check (Settle.settleCauses) asked about the heroes' Poisoned and Frightened on a story run's saved turn
/// pages. It shows what the check drops, not how the story would then have gone on.
///   dotnet fsi spikes/no-cause-281/cause-pages.fsx <run>[,<run>...]              (no model: counts only)
///   dotnet fsi spikes/no-cause-281/cause-pages.fsx <run>[,<run>...] sheets <out>  (no model: the two sheets blind readers label)
///   dotnet fsi spikes/no-cause-281/cause-pages.fsx <run>[,<run>...] ask <out>     (asks the model; writes verdicts.tsv)
///   dotnet fsi spikes/no-cause-281/cause-pages.fsx <run>[,<run>...] score <out>   (causes-1.tsv, causes-2.tsv, costs.tsv and verdicts.tsv)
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

let about (asked: Asked) op = Causes.askedAbout asked.World.Party op
let count test list = list |> List.filter test |> List.length
let failures = pages |> List.filter failed

/// Every condition asked about, in page order.
let gives =
    [ for asked in pages do
          for op in asked.Ops do
              match about asked op with
              | Some(_, condition) -> asked, op, condition
              | None -> () ]

/// Failed-check pages that change nothing once their hero conditions go.
let onlyConditions =
    failures |> List.filter (fun asked -> not asked.Ops.IsEmpty && asked.Ops |> List.forall (about asked >> Option.isSome))

let shown (opsOf: Asked -> Op list) (name: string) =
    let hit = failures |> count (fun asked -> opsOf asked |> List.exists (about asked >> Option.isSome))
    let bare = failures |> count (opsOf >> List.isEmpty)
    printfn "%s: of %d pages with a failed check, a hero is Poisoned or Frightened on %d; no op at all on %d" name failures.Length hit bare

printfn "%d turn pages; heroes' conditions: %A" pages.Length (gives |> List.countBy (fun (_, _, condition) -> condition))
shown _.Ops "as saved"
printfn "failed-check pages whose only ops are such conditions: %d" onlyConditions.Length

let labels (path: string) = File.ReadAllLines path |> Array.filter ((<>) "") |> Array.map (fun line -> (line.Split('\t')[1]).Trim()) |> Array.toList

match args.Tail with
| [ "sheets"; out ] ->
    Directory.CreateDirectory out |> ignore

    File.WriteAllLines(
        Path.Combine(out, "causes.md"),
        [ for index, (asked, op, _) in List.indexed gives ->
              $"## {index + 1}\n\nPlayer: {asked.Said}\n\nWhat happened: {asked.Page.Beat}\n\nGiven: {Json.serialize op}\n" ]
    )

    File.WriteAllLines(
        Path.Combine(out, "costs.md"),
        [ for index, asked in List.indexed onlyConditions -> $"## {index + 1}\n\nPlayer: {asked.Said}\n\nWhat happened: {asked.Page.Beat}\n" ]
    )
| [ "ask"; out ] ->
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the run").Result

    let verdicts =
        [ for asked in pages do
              if asked.Ops |> List.exists (about asked >> Option.isSome) then
                  let answer: Resolution =
                      { Beat = asked.Page.Beat
                        Time = Moments 6
                        Ops = asked.Ops
                        Illustration = { Shot = ""; Mood = "" }
                        Summary = "" }

                  let _, settled, _ = (Settle.settleCauses engine asked.World asked.Said answer CancellationToken.None).Result

                  for op, keep, odds in settled ->
                      let verdict = if keep then "keep" else "drop"
                      String.concat "\t" [ asked.Story; verdict; string asked.Number; Json.serialize op; Json.serialize odds ] ]

    (ModelGuard.ensure (ModelGuard.live mode) "after the run").Wait()
    File.WriteAllLines(Path.Combine(out, "verdicts.tsv"), verdicts)
    printfn "asked %d" verdicts.Length
| [ "score"; out ] ->
    let verdicts = labels (Path.Combine(out, "verdicts.tsv"))

    // Caused or not only where both readers say so.
    let first, second = labels (Path.Combine(out, "causes-1.tsv")), labels (Path.Combine(out, "causes-2.tsv"))
    let causes = List.map2 (fun one other -> if one = other then one else "unclear") first second
    printfn "the cause readers agree on %d of %d" (List.zip first second |> count (fun (one, other) -> one = other)) first.Length
    let costs = labels (Path.Combine(out, "costs.tsv"))
    let judged = List.zip3 gives causes verdicts

    let dropped =
        judged
        |> List.filter (fun (_, _, verdict) -> verdict = "drop")
        |> List.map (fun ((asked, op, _), _, _) -> (asked.Story, asked.Number), op)
        |> List.groupBy fst
        |> List.map (fun (page, ops) -> page, ops |> List.map snd)
        |> Map.ofList

    let kept (asked: Asked) =
        let gone = dropped.TryFind(asked.Story, asked.Number) |> Option.defaultValue []
        asked.Ops |> List.filter (fun op -> not (List.contains op gone))

    shown kept "with the check"
    printfn "%A" (judged |> List.countBy (fun ((_, _, condition), cause, verdict) -> condition, cause, verdict) |> List.sort)

    printfn "real ones by scenario, player's line and hero (kept, dropped):"

    for (scenario, said, who), real in
        judged
        |> List.filter (fun (_, cause, _) -> cause = "caused")
        |> List.groupBy (fun ((asked, op, _), _, _) -> asked.Story.Split(' ')[1], asked.Said, about asked op |> Option.map fst) do
        let keeps = real |> count (fun (_, _, verdict) -> verdict = "keep")
        printfn "   %d, %d: %s | %s | %A" keeps (real.Length - keeps) scenario said who

    let bare = List.zip onlyConditions costs |> List.filter (fst >> kept >> List.isEmpty)
    printfn "pages that now change nothing: %d; the reader says: %A" bare.Length (bare |> List.countBy snd)
| _ -> ()
