// #211 step 3 (docs/design/story-arc.md §11): the beat question's labelled set.
//   harvest <out.json> <run> [<run> ...]   turn pages whose Resolver note held a "next turn" line (StoryArc.nextTurn
//                                          on the world before the page), from saved story runs; Label left empty
//   sheet <set.json> <out.md>              the readers' sheet: event, player's words, page text; no odds, no label
//   ask <set.json> <out.json>              the play question (ArcPrompts.beatQuestion, both orders) on each item
//   score <set.json> <odds.json> [threshold=0.8]   accepted YES/NO against the labels, tune and confirm halves
// Items alternate tune, confirm in harvest order. Needs LM Studio only for `ask`.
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

type Item =
    { Key: string
      Half: string
      Event: string
      Input: string
      Beat: string
      Narration: string
      /// "reached", "not", or "" before labelling.
      Label: string }

type Asked = { Key: string; Odds: Map<string, float> option list }

/// The set file's shape, as the other labelled sets: an object with its items.
type BeatSet = { items: Item list }

let runsRoot = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "..", "..", "..", "evals", "runs") |> Path.GetFullPath

let folderOf (run: string) =
    if Directory.Exists run then run else Path.Combine(runsRoot, run)

let read<'T> (path: string) = Json.deserialize<'T> (File.ReadAllText path) |> Result.defaultWith failwith
let write (path: string) value = File.WriteAllText(path, Json.serialize value)

let harvest (runs: string list) =
    runs
    |> List.collect (fun run ->
        File.ReadAllLines(Path.Combine(folderOf run, "pages.jsonl"))
        |> Array.toList
        |> List.map (fun line -> Json.deserialize<Scorecard.SavedPage> line |> Result.defaultWith failwith)
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.collect (fun ((scenario, seed), saved) ->
            let pages = saved |> List.map _.Page
            let worlds = Pacing.worldsOf pages

            [ for index in 1 .. pages.Length - 1 do
                  let page = pages[index]

                  if page.Round.IsNone then
                      match StoryArc.nextTurn worlds[index - 1] with
                      | Some beat ->
                          { Key = $"{Path.GetFileName(folderOf run)}/{scenario}/s{seed}/p{page.Number}"
                            Half = ""
                            Event = beat.What
                            Input = page.Input
                            Beat = page.Beat
                            Narration = page.Narration
                            Label = "" }
                      | None -> () ]))
    |> List.mapi (fun index item -> { item with Half = (if index % 2 = 0 then "tune" else "confirm") })

let accepted (threshold: float) (odds: Map<string, float> option list) = Odds.allAtLeast threshold [ "YES"; "NO" ] "YES" odds

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| "harvest" :: out :: runs ->
    let items = harvest runs
    write out { items = items }
    printfn "%d items" items.Length
| [ "sheet"; set; out ] ->
    let items = (read<BeatSet> set).items

    File.WriteAllLines(
        out,
        [ for item in items do
              yield $"## {item.Key}"
              yield $"EVENT: {item.Event}"
              yield $"PLAYER: {item.Input}"
              yield "PAGE:"
              yield item.Narration
              yield "" ]
    )
| "ask" :: set :: out :: only ->
    // An optional half: only its items are asked (a wording round on the tune half).
    let items =
        (read<BeatSet> set).items
        |> List.filter (fun item -> only |> List.forall (fun half -> item.Half = half))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
    let engine = Shared.create http Llm.defaults

    let asked =
        items
        |> List.map (fun item ->
            let beat: Beat =
                { Key = BeatKey "x"
                  Act = 1
                  What = item.Event
                  Lead = ""
                  Turn = false
                  Needs = []
                  Routes = []
                  Opened = None
                  Pushed = None
                  Reached = None
                  Lost = None }

            let odds =
                (Shared.yesNoOdds engine "beatcheck" ArcPrompts.beatRule (ArcPrompts.beatQuestion beat.What item.Input item.Beat) CancellationToken.None)
                    .GetAwaiter()
                    .GetResult()

            printfn "%s %A" item.Key (odds |> List.map (Option.map (fun map -> map.TryFind "YES")))
            { Key = item.Key; Odds = odds })

    write out asked
| "score" :: set :: odds :: rest ->
    let threshold = rest |> List.tryHead |> Option.map float |> Option.defaultValue 0.8
    let items = (read<BeatSet> set).items
    let asked: Asked list = read odds
    let byKey = asked |> List.map (fun ask -> ask.Key, ask.Odds) |> Map.ofList

    for half in [ "tune"; "confirm"; "all" ] do
        let chosen = items |> List.filter (fun item -> half = "all" || item.Half = half)
        let yes label = chosen |> List.filter (fun item -> item.Label = label && byKey.TryFind item.Key |> Option.exists (accepted threshold))
        let count label = chosen |> List.filter (fun item -> item.Label = label) |> List.length
        printfn "%s at %.2f: reached accepted %d of %d; NO accepted %d of %d" half threshold (yes "reached").Length (count "reached") (yes "not").Length (count "not")

        for item in yes "not" do
            printfn "  false yes: %s" item.Key
| _ -> eprintfn "usage: harvest <out> <run>... | sheet <set> <out> | ask <set> <out> | score <set> <odds> [threshold]"
