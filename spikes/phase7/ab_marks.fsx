// #211 step 4 (docs/design/story-arc.md §11): the A/B marks that a scorecard does not give.
//   places <run> <out.json>              the safe-place question (ArcPrompts.safeQuestion, both orders, Notebook.yes) on
//                                        every place each story's party stood in, for runs with no judgement (head);
//                                        needs LM Studio
//   stalls <run> [places.json]           mark 7: stuck pages and the longest unlinked run outside safe places, with the
//                                        places file's answers folded into each story's opening (new runs carry theirs)
//   pairs <out.md> <key.json> <new> <headA> <headB>   mark 4: the blind pairs sheet (pages only, order shuffled) and
//                                        its key
//   agency <run> <out.md> <key.json>     mark 6: 20 turn pages on which a beat was the aim, spread over the stories
//   revisions <run> <out.md>             mark 5: each revision with the pages before it and the arc after it; and the
//                                        counts (mid-act revisions per 10 turn pages, mean edits, throughline mid-act)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Agents.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.Abstractions.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/Microsoft.Extensions.AI.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/OpenAI.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Judged =
    { Scenario: string
      Seed: int
      Place: string
      Safe: bool }

let runsRoot =
    Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "..", "..", "..", "evals", "runs") |> Path.GetFullPath

let folderOf (run: string) =
    if Directory.Exists run then run else Path.Combine(runsRoot, run)

/// Each story of a run: (scenario, seed), its pages.
let stories (run: string) =
    File.ReadAllLines(Path.Combine(folderOf run, "pages.jsonl"))
    |> Array.toList
    |> List.map (fun line -> Json.deserialize<Scorecard.SavedPage> line |> Result.defaultWith failwith)
    |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
    |> List.map (fun (key, saved) -> key, saved |> List.map _.Page |> List.sortBy _.Number)

let turnPage (page: Page) = page.Number > 0 && page.Round.IsNone

/// A deterministic shuffle (the key file records the order).
let shuffle (seed: int) (items: 'item list) =
    let rng = Random seed
    items |> List.map (fun item -> rng.Next(), item) |> List.sortBy fst |> List.map snd

let pageText (page: Page) = $"[page {page.Number}] The player: {page.Input}\n{page.Narration}"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "places"; run; out ] ->
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
    let engine = Shared.create http Llm.defaults

    let judged =
        stories run
        |> List.collect (fun ((scenario, seed), pages) ->
            let world = Evolve.ofPages pages
            let visited = pages |> List.collect Evolve.pageEvents |> Evolve.visited

            [ for place in visited do
                  match World.tryLocation place world with
                  | Some location ->
                      let odds =
                          (Shared.yesNoOdds engine "safecheck" ArcPrompts.safeRule (ArcPrompts.safeQuestion location) CancellationToken.None)
                              .GetAwaiter()
                              .GetResult()

                      let safe = Notebook.yes odds
                      printfn "%s s%d %s %b" scenario seed location.Name safe

                      { Scenario = scenario
                        Seed = seed
                        Place = Id.location place
                        Safe = safe }
                  | None -> () ])

    File.WriteAllText(out, Json.serialize judged)
| "stalls" :: run :: rest ->
    let judged: Judged list =
        match rest with
        | [ file ] -> Json.deserialize<Judged list> (File.ReadAllText file) |> Result.defaultWith failwith
        | _ -> []

    let metrics =
        stories run
        |> List.map (fun ((scenario, seed), pages) ->
            let answers =
                judged
                |> List.filter (fun judgement -> judgement.Scenario = scenario && judgement.Seed = seed)
                |> List.map (fun judgement -> PlaceJudged(LocationId judgement.Place, judgement.Safe))

            let pages =
                match pages with
                | opening :: rest -> { opening with Events = opening.Events @ answers } :: rest
                | [] -> []

            let story = Metrics.ofStory pages 0 0
            printfn "%s s%d: stuck %d (safe %d) of %d turn pages, longest unlinked run %d" scenario seed story.Stalls.StuckPages story.Stalls.SafeStuckPages story.Pages story.Threads.LongestUnlinkedRun
            story)

    printfn
        "TOTAL: stuck pages outside safe places %d, in safe places %d, of %d turn pages; longest unlinked run %d"
        (metrics |> List.sumBy _.Stalls.StuckPages)
        (metrics |> List.sumBy _.Stalls.SafeStuckPages)
        (metrics |> List.sumBy _.Pages)
        (metrics |> List.map _.Threads.LongestUnlinkedRun |> List.fold max 0)
| [ "pairs"; out; keyFile; newRun; headA; headB ] ->
    let byKey run = stories run |> Map.ofList
    let fresh, a, b = byKey newRun, byKey headA, byKey headB

    let pairs =
        [ for KeyValue(key, pages) in fresh do
              match a.TryFind key with
              | Some other -> yield "new-vs-head-a", key, pages, other
              | None -> ()

              match b.TryFind key with
              | Some other -> yield "new-vs-head-b", key, pages, other
              | None -> ()

          for KeyValue(key, pages) in a do
              match b.TryFind key with
              | Some other -> yield "control", key, pages, other
              | None -> () ]
        |> shuffle 211
        |> List.mapi (fun index (kind, key, first, second) ->
            let swapped = Random(1000 + index).Next 2 = 1
            let x, y = if swapped then second, first else first, second
            index + 1, kind, key, swapped, x, y)

    let story (pages: Page list) =
        pages |> List.filter turnPage |> List.map pageText |> String.concat "\n\n"

    File.WriteAllLines(
        out,
        [ for number, _, _, _, x, y in pairs do
              yield $"# Pair {number}"
              yield "## Story X"
              yield story x
              yield "## Story Y"
              yield story y
              yield "" ]
    )

    File.WriteAllText(
        keyFile,
        Json.serialize (
            pairs
            |> List.map (fun (number, kind, (scenario, seed), swapped, _, _) ->
                // X is the first of the pair's kind name (new, or head-a in a control) unless swapped.
                {| Pair = number
                   Kind = kind
                   Scenario = scenario
                   Seed = seed
                   XIsFirst = not swapped |})
        )
    )

    printfn "%d pairs" pairs.Length
| [ "agency"; run; out; keyFile ] ->
    let candidates =
        stories run
        |> List.collect (fun ((scenario, seed), pages) ->
            let worlds = Pacing.worldsOf pages

            [ for index in 1 .. pages.Length - 1 do
                  if turnPage pages[index] && (StoryArc.aim worlds[index - 1]).IsSome then
                      yield scenario, seed, pages[index] ])

    let step = max 1 (candidates.Length / 20)
    let chosen = candidates |> List.indexed |> List.filter (fun (index, _) -> index % step = 0) |> List.map snd |> List.truncate 20

    File.WriteAllLines(
        out,
        [ for number, (_, _, page) in List.indexed chosen do
              yield $"## Item {number + 1}"
              yield pageText page
              yield "" ]
    )

    File.WriteAllText(
        keyFile,
        Json.serialize (chosen |> List.mapi (fun index (scenario, seed, page) -> {| Item = index + 1; Scenario = scenario; Seed = seed; Page = page.Number |}))
    )

    printfn "%d of %d aim pages" chosen.Length candidates.Length
| [ "revisions"; run; out ] ->
    let all = stories run

    let lines, counts =
        all
        |> List.map (fun ((scenario, seed), pages) ->
            let worlds = Pacing.worldsOf pages
            let turns = pages |> List.filter turnPage |> List.length

            let revised =
                pages
                |> List.indexed
                |> List.choose (fun (index, page) ->
                    let edits =
                        StoryArc.eventsOf page
                        |> List.choose (fun event ->
                            match event with
                            | ArcEdited(edit, cause) -> Some(edit, cause)
                            | _ -> None)

                    if edits.IsEmpty then None else Some(index, page, edits))

            let midAct = revised |> List.filter (fun (_, _, edits) -> edits |> List.exists (fun (_, cause) -> not cause.IsActBreak))

            let text =
                [ for index, page, edits in revised do
                      let cause = snd edits.Head
                      yield $"## {scenario} s{seed} page {page.Number}: {cause}"
                      yield "### The story so far"

                      for earlier in pages |> List.truncate (index + 1) |> List.filter turnPage do
                          yield $"- page {earlier.Number}: {earlier.Summary}"

                      yield "### The last page"
                      yield pageText page
                      yield "### The edits"

                      for edit, _ in edits do
                          yield $"- %A{edit}"

                      yield "### The plan after them"

                      match worlds[index].Arc with
                      | Some arc -> yield ArcPrompts.arcText arc
                      | None -> ()

                      yield "" ]

            let editCounts = revised |> List.map (fun (_, _, edits) -> edits.Length)

            let throughline =
                revised
                |> List.sumBy (fun (_, _, edits) ->
                    edits
                    |> List.filter (fun (edit, cause) -> edit.IsRewordThroughline && not cause.IsActBreak)
                    |> List.length)

            printfn
                "%s s%d: %d revisions (%d mid-act) in %d turn pages (%.2f mid-act per 10), edits %A, throughline mid-act %d"
                scenario
                seed
                revised.Length
                midAct.Length
                turns
                (if turns = 0 then 0.0 else 10.0 * float midAct.Length / float turns)
                editCounts
                throughline

            text, editCounts)
        |> List.unzip

    let edits = List.concat counts
    printfn "TOTAL: %d revisions, mean edits %.2f" edits.Length (if edits.IsEmpty then 0.0 else List.averageBy float edits)
    File.WriteAllLines(out, List.concat lines)
| _ -> eprintfn "usage: places <run> <out> | stalls <run> [places] | pairs <out> <key> <new> <headA> <headB> | agency <run> <out> <key> | revisions <run> <out>"
