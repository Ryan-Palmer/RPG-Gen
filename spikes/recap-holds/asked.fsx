/// Does a shorter account by code make the chronicler's next answer fit? In long stories, each entry from page 31 on is made to
/// fail (its account of the new pages kept, as after a cut-off answer), and the next due page is asked twice:
///   short: after the entry this build writes (about 1,200 letters);
///   full: after the entry as code wrote it at f25b2ef71 (up to 1,600 letters).
/// A whole answer that is only too long is folded two ways: as the build does (thrown away) and thinned itself to 1,200 letters.
/// Marks, written before this run and after a first run on f25b2ef71 (36 of its 77 answers were whole and too long):
///   1. The shorter account stays only if at least 4 more of the 19 next answers fit after it than after the full one; else code
///      writes up to 1,600 letters again. If fewer than 10 of 19 fit after either, no third length is tried: the answer's own
///      limit, or how much it is asked to retell, is then the thing to change.
///   2. The answer's own whole story is worth keeping if, over all too long answers, it holds more of the names in the entry
///      before than the build's fold does, and at least nine tenths as many of the new pages' names.
/// Run at 774015167: since then the build itself thins an answer that is too long, so it counts as one that fits.
/// Needs Gemma, through .run/gpu.sh. Answers are story text and go to <out>, outside the repository's files.
///   dotnet fsi spikes/recap-holds/asked.fsx <file with story folders> <out>
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let others, out =
    match fsi.CommandLineArgs |> List.ofArray |> List.tail with
    | [ others; out ] -> others, out
    | _ -> failwith "usage: asked.fsx <file with story folders> <out>"

let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
let mode = (ModelGuard.detect "before the recaps").Result
printfn "mode %s" (ModelGuard.modeName mode)
let clock = Stopwatch.StartNew()
let hasTime () = clock.Elapsed < TimeSpan.FromMinutes 8.0
let load folder id = Store.load (Store.StoriesRoot folder) id |> Result.defaultWith failwith

let write text = File.AppendAllText(out, text + "\n")

/// Names: words with a capital that do not begin a sentence, as often as they are told apart.
let names (text: string) =
    Text.RegularExpressions.Regex.Matches(text, @"(?<![.!?]\s)(?<!^)\b\p{Lu}[\p{L}'’-]{2,}")
    |> Seq.map _.Value
    |> Set.ofSeq

let ownThinned (pages: Page list) (reply: Schema.ChronicleReply) =
    TablePrompts.tidyChronicle
        pages
        { reply with
            WholeStory =
                Slice.shortAccount
                    1200
                    600
                    (String.Join(" ", reply.WholeStory.Split('\n', StringSplitOptions.TrimEntries))) }

/// One answer and the entries that the two arms make of it.
let ask (title: string) (story: Page list) =
    let last = List.last story
    let world = Evolve.ofPages story
    let party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name
    (ModelGuard.ensure (ModelGuard.live mode) "before a recap").Wait()

    let reply =
        (TableCalls.chronicle engine (TablePrompts.chronicleUser world.Bible.Title party story) CancellationToken.None)
            .Result

    let kept = reply |> Result.bind (TablePrompts.tidyChronicle story)

    let build =
        match kept with
        | Ok entry -> Some entry
        | Error _ -> TablePrompts.foldedChronicle story (reply |> Result.toOption |> Option.map _.ThesePages)

    let isTooLong =
        match reply, kept with
        | Ok answer, Error _ -> answer.WholeStory <> ""
        | _ -> false

    let own =
        if isTooLong then
            reply |> Result.bind (ownThinned story) |> Result.toOption |> Option.orElse build
        else
            build

    let given =
        Slice.latestChronicle story
        |> Option.map (fun (_, entry) -> entry.WholeStory)
        |> Option.defaultValue ""

    let since = story |> List.skip (max 0 (story.Length - 8)) |> List.map _.Summary |> String.concat " "
    let whole (entry: Chronicle option) = entry |> Option.map _.WholeStory |> Option.defaultValue ""
    let still from entry = Set.intersect (names from) (names (whole entry)) |> Set.count

    let how =
        match kept with
        | Ok _ -> "FITS"
        | Error _ when isTooLong -> "TOO LONG"
        | Error _ -> "CUT OFF"

    let length = reply |> Result.map _.WholeStory.Length |> Result.defaultValue 0

    printfn
        "%s | page %d | given %d | %s %d | old names %d: build %d, own %d | new names %d: build %d, own %d | letters %d, %d"
        title
        last.Number
        given.Length
        how
        length
        (names given).Count
        (still given build)
        (still given own)
        (names since).Count
        (still since build)
        (still since own)
        (whole build).Length
        (whole own).Length

    write
        $"## {title}, page {last.Number}, {how}\nGIVEN: {given}\nANSWER: {reply |> Result.map _.WholeStory}\nBUILD: {whole build}\nOWN: {whole own}\n"

    how

let withoutEntry (page: Page) = { page with Chronicle = None }

/// Code's entry as f25b2ef71 wrote it: the old story and the new pages in 1,600 letters.
let full (pages: Page list) (entry: Chronicle) =
    let before = (Slice.latestChronicle pages |> Option.get |> snd).WholeStory

    let summaries =
        pages
        |> List.filter (fun page -> page.Number >= entry.From)
        |> List.map _.Summary
        |> String.concat " "

    let added = if entry.ThesePages.Length * 3 >= summaries.Length then entry.ThesePages else summaries

    { entry with
        WholeStory = Slice.shortAccount 1600 (min added.Length 1200) $"{before} {added}" }

let cases =
    [ for line in File.ReadAllLines others do
          let path = line.Substring(line.IndexOf ' ' + 1).TrimEnd('/').Replace("/i/", "I:/")
          let pages = (load (Path.GetDirectoryName path) (Path.GetFileName path)).Pages
          let entries = pages |> List.filter _.Chronicle.IsSome

          for before, failed, due in
              List.zip3 (entries |> List.take (entries.Length - 2)) (entries[1 .. entries.Length - 2]) entries[2..] do
              // Only after a good entry: an old heap is another matter.
              if failed.Number >= 31 && before.Chronicle.Value.WholeStory.Length <= 1600 then
                  Path.GetFileName path, pages, failed, due ]

printfn "%d pairs" cases.Length

let fits =
    [ for title, pages, failed, due in cases do
          if hasTime () then
              let upTo = pages |> List.filter (fun page -> page.Number <= failed.Number)

              let bare =
                  upTo |> List.map (fun page -> if page.Number = failed.Number then withoutEntry page else page)

              let build = (TablePrompts.foldedChronicle bare (Some failed.Chronicle.Value.ThesePages)).Value

              let after (entry: Chronicle) =
                  pages
                  |> List.filter (fun page -> page.Number <= due.Number)
                  |> List.map (fun page ->
                      if page.Number = failed.Number then { page with Chronicle = Some entry }
                      elif page.Number = due.Number then withoutEntry page
                      else page)

              ask $"{title} | short" (after build), ask $"{title} | full" (after (full bare build)) ]

let fit choose = fits |> List.filter (choose >> (=) "FITS") |> List.length
printfn "pairs %d; fit after short %d, after full %d" fits.Length (fit fst) (fit snd)
printfn "%.0f s in all" clock.Elapsed.TotalSeconds
