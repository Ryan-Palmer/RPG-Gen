// #223 live check (docs/design/sequel-books.md §8 and §9): the next book's opening after saved eval stories, through the
// app's own `Pipeline.sequel`. No saved story has ended, so each one's acts are marked as ended and the app writes its own
// closing page (`Pipeline.turn`: one real turn). Writes evals/runs/<stamp>-<label>/: openings.txt (what the reader judges),
// code.txt (what code picked, checked and spent; not for the reader), pages.jsonl (each closing page as seed 0, then the
// openings) and settings.json. Model: Gemma, in play or eval mode.
// Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/sequel-books-223/openings.fsx <label> <repeats, 0 for a dry run> <run folder>/<scenario>/<seed> ...
#load "../refs.fsx"

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let label, repeats, stories =
    match fsi.CommandLineArgs |> Array.toList |> List.tail with
    | label :: repeats :: stories when not stories.IsEmpty -> label, int repeats, stories
    | _ -> failwith "usage: openings.fsx <label> <repeats> <run folder>/<scenario>/<seed> ..."

let wanted (result: Result<'T, string>) =
    match result with
    | Ok value -> value
    | Error error -> failwith error

/// The story's pages, the last one ending every act: the next page closes the book.
let lastPageDue (story: string) =
    let parts = story.Replace('\\', '/').Split('/')
    let folder = String.Join("/", Array.take (parts.Length - 2) parts)
    let scenario, seed = parts[parts.Length - 2], int parts[parts.Length - 1]

    let _, _, pages =
        Images.readSet (Path.Combine(folder, "pages.jsonl"))
        |> wanted
        |> List.find (fun (name, number, _) -> name = scenario && number = seed)

    let last = List.last pages

    let ended =
        [ for act in (Evolve.ofPages pages).Arc.Value.Acts do
              if act.Began.IsNone then
                  ActBegan(act.Number, last.Number)

              if act.Ended.IsNone then
                  ActEnded(act.Number, last.Number) ]

    let due =
        List.take (pages.Length - 1) pages
        @ [ { last with
                Arced = Some(Option.defaultValue [] last.Arced @ ended) } ]

    if not (StoryArc.closing (Evolve.ofPages due)) then
        failwith $"{story} would not close on its next page"

    $"{scenario}-{seed}", due

/// The book with `page` its last.
let closedBy (pages: Page list) (page: Page) =
    pages
    @ [ { page with
            Arced = Some(Option.defaultValue [] page.Arced @ [ BookClosed page.Number ]) } ]

let sequelOf (pages: Page list) =
    Sequel.ofBook (Evolve.ofPages pages).Bible.Title pages |> wanted

/// What the players do in every book's last turn.
let lastWords = "Together we see this through to its end."

let nameOf (world: World) (entity: EntityRef) =
    match entity with
    | EntityRef.Character id -> world.Characters[id].Name
    | EntityRef.Item id -> world.Items[id].Name
    | EntityRef.Location id -> world.Locations[id].Name
    | EntityRef.Quest id -> world.Quests[id].Title

let joined (names: string seq) =
    if Seq.isEmpty names then "none" else String.Join("; ", names)

/// What the reader needs of the first book: how it ended and what goes on.
let before (pages: Page list) (sequel: Sequel.Sequel) =
    let finished = Evolve.ofPages pages
    let world = sequel.World

    let secrets = Set.toList sequel.Secrets

    let left =
        finished.Party
        |> List.filter (fun id -> not (List.contains id world.Party))
        |> List.map (fun id -> finished.Characters[id].Name)

    let dead =
        world.Characters.Values |> Seq.filter (fun who -> who.Life = Dead) |> Seq.map _.Name

    let people =
        [ for who in world.Characters.Values do
              if not (List.contains who.Id world.Party) then
                  $"  - {who.Name} ({who.Life}, {who.Attitude}, at {world.Locations[who.Location].Name}): {who.Description}" ]

    secrets |> List.map (nameOf world),
    Seq.toList dead,
    [ yield $"FIRST BOOK'S THROUGHLINE: {sequel.Finished.Throughline}"
      yield $"FIRST BOOK'S ENDING QUESTION: {sequel.Finished.Ending}"
      yield "ITS ACTS:"
      yield! sequel.Finished.Acts |> List.map (fun act -> $"  {act.Number}. {act.Question} Front: {act.Front.Name}, wanting {act.Front.Wants}")
      yield "ITS LAST PAGE:"
      yield (List.last pages).Narration
      yield ""
      yield "ITS TALE, AS LATER PAGES WILL KNOW IT:"
      yield! sequel.Tale |> List.map (fun line -> $"  - {line}")
      yield "THE WORLD'S LORE:"
      yield! world.Lore |> List.map (fun lore -> $"  - {lore}")
      yield "CARRIED FACTS:"
      yield! world.Facts |> Map.toList |> List.map (fun (key, value) -> $"  - {key}: {value}")
      yield $"THE PARTY: {world.Party |> List.map (fun id -> world.Characters[id].Name) |> joined}"
      yield $"LEFT BEHIND (dead members): {joined left}"
      yield $"DEAD: {joined dead}"
      yield $"THE FIRST BOOK ENDED AT: {world.Locations[world.PartyLocation].Name}"
      yield "OTHER PEOPLE:"
      yield! people
      yield "PROMISES OWED TO THE PARTY:"
      yield!
          world.Promises
          |> List.map (fun promise -> $"  - from {nameOf world (EntityRef.Character promise.From)}: {promise.Cp} cp, for {promise.For}")
      yield $"SECRETS THE PLAYERS NEVER LEARNED: {secrets |> List.map (nameOf world) |> joined}" ]

/// The new arc and page for the reader, and the marks code can judge apart.
let after (secrets: string list) (dead: string list) (sequel: Sequel.Sequel) (page: Page) =
    let world = Evolve.ofPages [ page ]
    let old = Invariants.check Evolve.empty sequel.World |> Set.ofList
    let broken = Invariants.check Evolve.empty world |> List.filter (old.Contains >> not)
    let start = world.Locations[world.PartyLocation].Name

    let oldPlace =
        sequel.World.Locations.Values |> Seq.exists (fun place -> StoryArc.sameName place.Name start)

    match world.Arc with
    | None -> [ "THE PAGE:"; page.Narration ], [ "mark 1 FAILS: no arc was kept" ]
    | Some arc ->
        let present = arc.Opening.Present |> List.choose (fun key -> StoryArc.tryCast key arc)
        let presentNames = present |> List.map _.Name |> Set.ofList
        let known = sequel.World.Characters.Values |> Seq.map _.Name |> Set.ofSeq

        let detailed =
            arc.Acts |> List.exists (fun act -> act.Number = 1 && act.Detailed)

        // Names of the first book that the players do know are no secret when the new arc casts them.
        let castUnseen =
            arc.Cast
            |> List.filter (fun entry ->
                match StoryArc.entityOf entry with
                | Some entity -> (PlayersView.unrevealed [ { page with Narration = ""; Summary = ""; Shot = None } ] "" world).Contains entity
                | None -> true)
            |> List.map _.Name

        let told =
            secrets @ castUnseen
            |> List.distinct
            |> List.filter (fun name -> not (presentNames.Contains name) && page.Narration.Contains name)

        let deadCast = arc.Cast |> List.map _.Name |> List.filter (fun name -> List.contains name dead)

        let twice =
            world.Characters.Values |> Seq.countBy _.Name |> Seq.filter (fun (_, count) -> count > 1) |> Seq.map fst

        let total = page.Timings |> Map.tryFind "total" |> Option.defaultValue 0.0

        [ yield $"THE NEW BOOK STARTS AT: {start}"
          yield $"THROUGHLINE: {arc.Throughline}"
          yield $"ENDING QUESTION: {arc.Ending}"
          yield $"OPENING SITUATION: {arc.Opening.Situation}"
          yield $"PRESENT: {present |> List.map _.Name |> joined}"
          yield "ACTS:"
          yield! arc.Acts |> List.map (fun act -> $"  {act.Number}. {act.Question} Front: {act.Front.Name}, wanting {act.Front.Wants}")
          yield "BEATS:"
          yield! arc.Beats |> List.map (fun beat -> $"  - act {beat.Act}: {beat.What}")
          yield "CAST:"
          yield!
              arc.Cast
              |> List.map (fun entry ->
                  let from = if known.Contains entry.Name then "from the first book" else "new"
                  $"  - {entry.Name} ({entry.Kind}, {from}): {entry.Role}")
          yield ""
          yield "THE PAGE:"
          yield page.Narration ],
        [ $"act 1 detailed {detailed}; words {page.Narration.Length} characters; new invariant breaks {joined broken}"
          $"secrets and unseen cast named on the page: {joined told}; of them carried: {told |> List.filter (fun name -> List.contains name secrets) |> joined}"
          $"dead people in the cast: {joined deadCast}; people made twice: {joined twice}"
          $"starts at {start}, an old place {oldPlace}"
          $"seconds: %.1f{total}" ]

let books = stories |> List.map lastPageDue

if repeats = 0 then
    for name, due in books do
        // Closed by hand here: the real run writes the last page.
        let pages = closedBy (List.take (due.Length - 1) due) (List.last due)
        let _, _, lines = before pages (sequelOf pages)
        printfn "=== %s ===\n%s\n" name (String.Join("\n", lines))
else
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let repoRoot = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded mode))
    let write (file: string) (lines: string list) = File.AppendAllLines(Path.Combine(folder, file), lines)
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let engine = Shared.create http Llm.defaults

    // Why an arc was not kept, and what its checks did: only the spans say.
    let said = ConcurrentQueue<string>()

    use listener =
        new ActivityListener(
            ShouldListenTo = (fun source -> source.Name = Telemetry.sourceName),
            Sample = SampleActivity<ActivityContext>(fun _ -> ActivitySamplingResult.AllDataAndRecorded),
            ActivityStopped =
                Action<Activity>(fun activity ->
                    for tag in
                        [ "rpggen.arc_problem"
                          "rpggen.check"
                          "rpggen.old_threats"
                          "rpggen.picks"
                          "rpggen.place_problem" ] do
                        match activity.GetTagItem tag with
                        | null -> ()
                        | value -> said.Enqueue $"SPAN {activity.OperationName} {tag}: {value}"

                    if activity.Status = ActivityStatusCode.Error then
                        said.Enqueue $"SPAN {activity.OperationName} failed: {activity.StatusDescription}")
        )

    ActivitySource.AddActivityListener listener

    let header: StoryHeader =
        { LogVersion = Store.currentLogVersion
          Id = "last-page"
          Title = "last page"
          Seed = 223UL
          Created = DateTimeOffset.UnixEpoch
          Parent = None
          Style = None
          Difficulty = None
          Follows = None }

    for index, (name, due) in List.indexed books do
        (ModelGuard.ensure (ModelGuard.live mode) $"before {name}").GetAwaiter().GetResult()
        let clock = Stopwatch.StartNew()

        let last =
            (Pipeline.turn engine header due lastWords ignore CancellationToken.None).GetAwaiter().GetResult() |> wanted

        let pages = closedBy due last
        write "pages.jsonl" [ Json.serialize {| Scenario = name; Seed = 0; Page = List.last pages |} ]
        write "code.txt" [ $"######## {name}: its last page in %.1f{clock.Elapsed.TotalSeconds} s" ]
        let sequel = sequelOf pages
        let secrets, dead, lines = before pages sequel
        write "openings.txt" [ $"######## {name}"; yield! lines; "" ]

        for repeat in 1..repeats do
            (ModelGuard.ensure (ModelGuard.live mode) $"before {name} {repeat}").GetAwaiter().GetResult()
            write "openings.txt" [ $"---- {name}, opening {repeat}" ]

            said.Clear()
            // As the app's: any 64 bits, and the same on every run of this script.
            let seed = uint64 (Random(223 * (index + 1) + repeat).NextInt64())
            let clock = Stopwatch.StartNew()

            let opened =
                (Pipeline.sequel engine seed sequel ignore CancellationToken.None).GetAwaiter().GetResult()

            let took = $"%.1f{clock.Elapsed.TotalSeconds} s in all"
            write "code.txt" [ $"---- {name}, opening {repeat}: {took}"; yield! said ]

            match opened with
            | Error error ->
                write "openings.txt" [ "NO OPENING"; "" ]
                write "code.txt" [ $"mark 1 FAILS: {error}" ]
            | Ok page ->
                let told, checks = after secrets dead sequel page
                write "openings.txt" [ yield! told; "" ]
                write "code.txt" checks
                write "pages.jsonl" [ Json.serialize {| Scenario = name; Seed = repeat; Page = page |} ]

            printfn "%s %d done %s" name repeat (DateTime.Now.ToString "HH:mm:ss")

    printfn "written: %s" folder
