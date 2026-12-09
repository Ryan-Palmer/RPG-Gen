/// The fake engine: canned turns with no model calls, for UI work and Playwright while the GPU is busy.
/// It replays a saved story's pages in order and streams the same events as the real pipeline, with
/// realistic pauses between stages and the narration in small deltas.
module RPGGen.Server.FakeEngine

open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend

/// Pauses, in milliseconds at pace 1.0, before each stage's event.
let private pauses =
    {| Interpret = 700
       Roll = 500
       Resolve = 1200
       Delta = 35 |}

/// Narration cut into deltas of a few words each; the deltas joined are exactly the narration.
let deltas (narration: string) =
    Regex.Matches(narration, @"\S+\s*|\s+")
    |> Seq.map _.Value
    |> Seq.chunkBySize 3
    |> Seq.map String.Concat
    |> Seq.toList

/// The story so far follows the canned log page for page (so the canned page's events apply cleanly).
let private followsCanned (canned: Page list) (pages: Page list) =
    pages.Length < canned.Length
    && List.forall2 (fun (page: Page) (cannedPage: Page) -> page.Events = cannedPage.Events) pages (List.take pages.Length canned)

/// The page the fake engine writes after `pages`. While the story follows the canned log, the next canned page
/// with its events; after that (or for any other story), a canned page's words and dice with no events, so the
/// world stays as it was. Timings carry a "fake" mark so no latency report mistakes it for a real turn.
let nextPage (canned: Page list) (pages: Page list) (input: string) : Page =
    let number = pages.Length

    let page =
        if followsCanned canned pages then
            canned[number]
        else
            let turns = List.tail canned

            { turns[(max 0 (number - 1)) % turns.Length] with
                Requested = []
                Rejected = []
                Repaired = false
                FirstOps = None
                FirstRejected = None
                Events = [] }

    { page with
        Number = number
        Input = input
        Timings = page.Timings.Add("fake", 1.0) }

/// The fake engine's suggested moves (#43): the same three every time, so Playwright can find them.
let suggestions: Schema.Suggestions =
    { Bold = "Climb down the cliff face to the ledge"
      Careful = "Search the clifftop for tracks before moving on"
      Strange = "Ask the wind where the compass went" }

/// A fake backend over canned pages (at least the opening and one turn). `pace` scales every pause:
/// 1.0 is realistic, 0.0 is instant (unit tests).
let create (title: string) (canned: Page list) (pace: float) : Backend =
    let pause (milliseconds: int) (cancel: CancellationToken) =
        if pace <= 0.0 then
            Task.CompletedTask
        else
            Task.Delay(TimeSpan.FromMilliseconds(float milliseconds * pace), cancel)

    let narrate (page: Page) (emit: Emit) (cancel: CancellationToken) =
        task {
            emit (Pipeline.Stage "narrating")

            for delta in deltas page.Narration do
                do! pause pauses.Delta cancel
                emit (Pipeline.NarrationDelta delta)

            emit (Pipeline.PageReady page)
            return Ok page
        }

    let party =
        let world = Evolve.ofPages [ canned.Head ]
        world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name

    { Tales =
        [ { Key = "canned"
            Title = title
            Genre = "the canned story (fake engine)"
            Party = party } ]
      Opening =
        fun _ _ emit cancel ->
            task {
                do! pause pauses.Interpret cancel
                return! narrate { canned.Head with Timings = canned.Head.Timings.Add("fake", 1.0) } emit cancel
            }
      Turn =
        fun _ pages input emit cancel ->
            task {
                let world = Evolve.ofPages pages

                // A slash command is parsed as in the real pipeline: refused with its reason (no page), or the
                // canned page carries the command's actions in place of the Interpreter's.
                match Commands.ofInput world input with
                | Some(Error reason) -> return Error reason
                | command ->
                // The canned fight (#102): a turn that mentions wolves starts it, and each turn while it runs plays
                // the next round, with its own orders; any other turn is the next canned page.
                match FakeFight.next world pages.Length input with
                | Some(Error reason) -> return Error reason
                | fight ->
                    let page =
                        match fight, command with
                        | Some(Ok round), _ -> round
                        | _, Some(Ok actions) -> { nextPage canned pages input with Actions = actions }
                        | _ -> nextPage canned pages input

                    if command.IsNone then
                        emit (Pipeline.Stage "interpreting")
                        do! pause pauses.Interpret cancel

                    // The dice lines name the round's wolves, which round 1's own events bring in.
                    let named = if page.Round.IsSome then Evolve.fold world page.Events else world

                    emit (Pipeline.Interpreted page.Actions)
                    emit (Pipeline.Stage "rolling")
                    do! pause pauses.Roll cancel
                    emit (Pipeline.Rolled(Prompts.rolls named page.Rolls))
                    emit (Pipeline.Stage "resolving")
                    do! pause pauses.Resolve cancel
                    emit (Pipeline.Resolved(page.Beat, page.Summary, page.Rejected.Length, page.Shot))
                    return! narrate page emit cancel
            }
      Suggest =
        fun _ cancel ->
            task {
                do! pause pauses.Interpret cancel
                return Ok suggestions
            } }

/// The canned story in `folder` (story.json + pages.jsonl), checked to hold an opening and at least one turn.
let load (folder: string) : Result<Store.Story, string> =
    let full = Path.GetFullPath folder

    match Path.GetDirectoryName full |> Option.ofObj with
    | None -> Error $"no parent folder for {full}"
    | Some parent ->
        Store.load (Store.StoriesRoot parent) (Path.GetFileName full)
        |> Result.bind (fun story ->
            if story.Pages.Length < 2 then
                Error $"{full}: a canned story needs an opening and at least one turn"
            else
                Ok story)
