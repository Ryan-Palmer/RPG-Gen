// #269: does the chronicler condense when the entry it is given was written by code? Needs LM Studio with Gemma
// (through .run/gpu.sh). Each case is a saved story: the saved entries up to the first page the run refused, a code
// entry there (TablePrompts.foldedChronicle), and the real chronicler asked at the next due point, 8 pages on. Depth 2
// adds a second code entry there and asks 8 pages later. Marks are in #269's note: an answer condenses when the app
// would keep it (TablePrompts.tidyChronicle). Replies are story text: they go to the given file, outside the repository.
//
// Build first, then: dotnet fsi spikes/phase6/chronicle_condense.fsx <replies out> <run folder>...
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out, folders =
    match fsi.CommandLineArgs |> Array.tail |> Array.toList with
    | out :: folders -> out, folders
    | [] -> failwith "usage: <replies out> <run folder>..."

let atMost = 30

let private refusal = Regex(@"^\s*(\S+) s(\d+) p(\d+) NO CHRONICLE:")

type Case =
    { Story: string
      Depth: int
      Pages: Page list }

/// `pages` up to `asked`, their entries the saved ones before `folds`' first page, then a code entry on each of `folds`.
let asking (pages: Page list) (folds: int list) (asked: int) =
    let first = List.head folds

    let saved =
        pages
        |> List.filter (fun page -> page.Number <= asked)
        |> List.map (fun page -> if page.Number < first then page else { page with Chronicle = None })

    folds
    |> List.fold
        (fun (story: Page list) at ->
            let entry =
                TablePrompts.foldedChronicle (story |> List.filter (fun page -> page.Number <= at)) None
                |> Option.get

            story
            |> List.map (fun page -> if page.Number = at then { page with Chronicle = Some entry } else page))
        saved

let cases =
    let all =
        [ for folder in folders do
              let firstRefused =
                  File.ReadAllLines(Path.Combine(folder, "log.txt"))
                  |> Array.choose (fun line ->
                      let found = refusal.Match line

                      if found.Success then
                          Some((found.Groups[1].Value, int found.Groups[2].Value), int found.Groups[3].Value)
                      else
                          None)
                  |> Array.groupBy fst
                  |> Array.map (fun (story, hits) -> story, hits |> Array.map snd |> Array.min)
                  |> Map.ofArray

              let stories =
                  File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
                  |> Array.filter (fun line -> line.Trim() <> "")
                  |> Array.map (fun line ->
                      match Json.deserialize<Scorecard.SavedPage> line with
                      | Ok saved -> saved
                      | Error error -> failwith error)
                  |> Array.toList
                  |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)

              for (scenario, seed), lines in stories do
                  let pages = lines |> List.map _.Page |> List.sortBy _.Number
                  let last = (List.last pages).Number

                  match firstRefused.TryFind((scenario, seed)) with
                  | None -> ()
                  | Some at ->
                      for depth in [ 1; 2 ] do
                          let asked = at + 8 * depth

                          if asked <= last then
                              yield
                                  { Story = $"{Path.GetFileName folder}/{scenario}-s{seed}"
                                    Depth = depth
                                    Pages = asking pages [ for fold in 0 .. depth - 1 -> at + 8 * fold ] asked } ]

    all |> List.sortBy _.Depth |> List.truncate atMost

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
let mode = (ModelGuard.detect "before the condense check").Result
printfn "mode %s, %d cases" (ModelGuard.modeName mode) cases.Length

let oneLine (text: string) =
    String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

let results =
    [ for case in cases do
          (ModelGuard.ensure (ModelGuard.live mode) "before a chronicle").Wait()
          let world = Evolve.ofPages case.Pages
          let party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name
          let prompt = TablePrompts.chronicleUser world.Bible.Title party case.Pages
          let previous = Slice.latestChronicle case.Pages |> Option.get |> snd
          let appended = (TablePrompts.foldedChronicle case.Pages None |> Option.get).WholeStory.Length
          let watch = Stopwatch.StartNew()
          let reply = (TableCalls.chronicle engine prompt CancellationToken.None).Result
          let seconds = watch.Elapsed.TotalSeconds
          File.AppendAllText(out, Json.serialize {| Story = case.Story; Depth = case.Depth; Reply = reply |} + "\n")

          let length =
              match reply with
              | Ok answer -> Some (oneLine answer.WholeStory).Length
              | Error _ -> None

          let condensed =
              reply |> Result.bind (TablePrompts.tidyChronicle case.Pages) |> Result.isOk

          printfn
              "d%d %-70s given %5d, appended would be %5d, answered %s, %.0f s, %s"
              case.Depth
              case.Story
              previous.WholeStory.Length
              appended
              (length |> Option.map string |> Option.defaultValue "unread")
              seconds
              (if condensed then "CONDENSED" else "not")

          yield case.Depth, condensed, length |> Option.map (fun chars -> float chars / float appended), seconds ]

for depth in [ 1; 2 ] do
    let group = results |> List.filter (fun (d, _, _, _) -> d = depth)

    if not group.IsEmpty then
        let condensed = group |> List.filter (fun (_, ok, _, _) -> ok) |> List.length
        let shares = group |> List.choose (fun (_, _, share, _) -> share) |> List.sort

        printfn
            "depth %d: condensed %d of %d; answer against appended, median %.2f; %.0f s in all"
            depth
            condensed
            group.Length
            (if shares.IsEmpty then nan else shares[shares.Length / 2])
            (group |> List.sumBy (fun (_, _, _, seconds) -> seconds))
