/// Stories on disk: stories/<id>/story.json (header) + pages.jsonl (one page per line, append-only) + pictures.jsonl
/// (one line per drawn page picture, since a page is stored before its picture is drawn) + voice.jsonl (one line per
/// page read aloud, #14, for the same reason) + asides.jsonl (#120) + chronicle.jsonl (#29, one line per chronicle
/// entry, written after its page) + notebook.jsonl (#30, the DM's notebook as the plot step left it after a page).
/// memory.jsonl (#31) is only a memo of text to vector for retrieval: nothing reads it as part of the story.
/// The world is never stored; it is the fold of the pages' events.
module RPGGen.Engine.Store

open System
open System.IO
open FsToolkit.ErrorHandling
open RPGGen.Core

let currentLogVersion = 1

type Story =
    { Header: StoryHeader
      Pages: Page list }

    member story.World = Evolve.ofPages story.Pages
    member story.Summaries = story.Pages |> List.map _.Summary |> List.filter (fun summary -> summary <> "")

/// A page's drawn picture, recorded beside the page log in pictures.jsonl: the page is stored and shown first, and
/// pages.jsonl is append-only. `load` puts each picture on its page. Paths are relative to the story folder.
type Picture =
    {
        Number: int
        Image: string
        ImagePrompt: string
        /// The picture's timings under the page's stage names (picture, picture-free, portrait-<id>), in seconds.
        Timings: Map<string, float>
    }

/// The page with its picture: the path, the prompt, and the picture's timings beside the page's own.
let withPicture (picture: Picture) (page: Page) =
    { page with
        Image = Some picture.Image
        ImagePrompt = Some picture.ImagePrompt
        Timings =
            picture.Timings
            |> Map.fold (fun timings stage seconds -> Map.add stage seconds timings) page.Timings }

/// A page's narration read aloud (#14), recorded beside the page log in voice.jsonl, as pictures are: the page is
/// stored first and spoken after. `load` puts each on its page (Page.Audio). The path is relative to the story folder.
type Voice =
    {
        Number: int
        Audio: string
        /// The sentences spoken, and the audio's length in seconds.
        Sentences: int
        Seconds: float
        /// The voice's timings under the page's stage names (voice, voice-first), in seconds.
        Timings: Map<string, float>
    }

/// Where page `number`'s audio is kept, relative to the story folder.
let voicePath (number: int) = $"voice/{number}.wav"

/// The page with its audio, and the voice's timings beside the page's own.
let withVoice (voice: Voice) (page: Page) =
    { page with
        Audio = Some voice.Audio
        Timings = voice.Timings |> Map.fold (fun timings stage seconds -> Map.add stage seconds timings) page.Timings }

/// The folder that holds one sub-folder per story.
type StoriesRoot = StoriesRoot of string

/// What `read` gives for the file, or None if it cannot be read (a folder being written, or not a story at all).
/// The exception, which names the path, goes no further: errors from here reach HTTP replies.
let private tryRead (read: string -> 'a) (path: string) =
    try
        Some(read path)
    with _ ->
        None

/// True for a sharing or lock violation: another handle on the file shuts this open out (Windows; #141).
let private isSharing (error: exn) =
    match error with
    | :? IOException as io -> (io.HResult &&& 0xFFFF) = 32 || (io.HResult &&& 0xFFFF) = 33
    | _ -> false

/// True for a move refused over a file that another handle holds open (Windows gives "access denied"), or a sharing
/// violation.
let private isMoveRefused (error: exn) =
    match error with
    | :? UnauthorizedAccessException -> true
    | _ -> isSharing error

/// The waits, in milliseconds, before each new try of a write that another handle shut out: about a second in all,
/// since a write given up can cost a whole model turn. Readers hold a file for milliseconds.
let private writeWaits = [ 10; 20; 40; 80; 160; 320; 500 ]

/// The waits before each new try of a read: a third of a second in all.
let private readWaits = [ 10; 20; 40; 80; 160 ]

/// `action ()`, tried again after each wait in `waits` while it fails with an error `retryable` accepts. The last
/// error is thrown.
[<TailCall>]
let rec private retrying (retryable: exn -> bool) (waits: int list) (action: unit -> 'a) : 'a =
    let outcome =
        try
            Ok(action ())
        with error ->
            Error error

    match outcome, waits with
    | Ok value, _ -> value
    | Error error, wait :: later when retryable error ->
        Threading.Thread.Sleep wait
        retrying retryable later action
    | Error error, _ -> raise error

/// The file's text. Opened as File.ReadAllText opens it, except that writers, a replace and a delete may share it
/// (#141): a read never shuts out a page being stored or a tear-out (a tear-out's move waits for it; replaceLines).
/// Tried again while a writer that shares nothing holds the file.
let private readShared (path: string) =
    retrying isSharing readWaits (fun () ->
        use stream =
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite ||| FileShare.Delete)

        use reader = new StreamReader(stream)
        reader.ReadToEnd())

let private tryReadText = tryRead readShared

/// The lines of a JSON-lines `text` that read as 'a, in order. Blank lines, and a line that does not read (a write cut
/// short), are skipped.
let private linesOf<'a> (text: string) =
    text.Split '\n'
    |> Array.map _.TrimEnd('\r')
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.choose (fun line -> Json.deserialize<'a> line |> Result.toOption)
    |> Array.toList

/// The lines of the file at `path` that read as 'a (linesOf). No file, or one that cannot be read: none.
let private recorded<'a> (path: string) = tryReadText path |> Option.map linesOf<'a> |> Option.defaultValue []

/// The longest story id accepted: a stamp, a title slug (cut by newStoryId) and a suffix, with room to spare.
let maxIdLength = 120

/// An id with the shape Store gives (newStoryId): runs of lower-case letters and digits joined by single
/// hyphens. Anything else from a URL ("..", "a\\b", upper case) names no story and never becomes a path.
let isStoryId (id: string) = id.Length > 0 && id.Length <= maxIdLength && Slug.ofName id = id

let folder (StoriesRoot root) (id: string) = Path.Combine(root, id)
let private headerPath root id = Path.Combine(folder root id, "story.json")
let private pagesPath root id = Path.Combine(folder root id, "pages.jsonl")
let private picturesPath root id = Path.Combine(folder root id, "pictures.jsonl")
let private asidesPath root id = Path.Combine(folder root id, "asides.jsonl")
let private voicesPath root id = Path.Combine(folder root id, "voice.jsonl")
let private chroniclePath root id = Path.Combine(folder root id, "chronicle.jsonl")
let private notebookPath root id = Path.Combine(folder root id, "notebook.jsonl")

/// A question asked at the table (#120), recorded in asides.jsonl against the page it was asked on (the latest then).
type AsideLine = { Number: int; Aside: Aside }

/// A chronicle entry (#29), recorded in chronicle.jsonl against the page it was written after.
type ChronicleLine = { Number: int; Chronicle: Chronicle }

/// The DM's notebook after page `Number` (#30), recorded in notebook.jsonl by the plot step. Never the players'.
type NotebookLine = { Number: int; Notebook: DmNotebook }

/// Write a file that must not exist yet (FileMode.CreateNew, so of two racing writers only one succeeds).
let private writeNew (path: string) (text: string) =
    tryRead
        (fun (newPath: string) ->
            use stream = new FileStream(newPath, FileMode.CreateNew, FileAccess.Write)
            use writer = new StreamWriter(stream)
            writer.Write text)
        path

/// A new story's folder, header and empty pages. An Error, touching nothing, if the id is taken: an existing
/// story is never overwritten.
let create root (header: StoryHeader) : Result<unit, string> =
    result {
        do! isStoryId header.Id |> Result.requireTrue $"'{header.Id}' is not a story id"

        do!
            not (Directory.Exists(folder root header.Id))
            |> Result.requireTrue $"story '{header.Id}' already exists"

        Directory.CreateDirectory(folder root header.Id) |> ignore

        // The header claims the id: a create racing this one fails here.
        do!
            writeNew (headerPath root header.Id) (Json.serialize header)
            |> Result.requireSome $"story '{header.Id}' already exists"

        do!
            writeNew (pagesPath root header.Id) ""
            |> Result.requireSome $"story '{header.Id}' cannot be written"
    }

/// Create the story under the first free id of `baseId`, `baseId-2`, `baseId-3` ... (two stories begun in the
/// same second share newStoryId's stamp). The header made for the id that was free.
let createUnique root (makeHeader: string -> StoryHeader) (baseId: string) =
    seq {
        yield baseId
        for suffix in 2..99 -> $"{baseId}-{suffix}"
    }
    |> Seq.map makeHeader
    |> Seq.tryFind (create root >> Result.isOk)
    |> Result.requireSome $"no free story id for '{baseId}'"

/// Remove a story that never got its opening page (the opening failed). Nothing else is ever deleted.
let discard root (id: string) =
    if Directory.Exists(folder root id) then
        Directory.Delete(folder root id, true)

/// Ok if `id` is a story id with a story.json (errors name the id, never a path).
let private requireStory root (id: string) =
    result {
        do! isStoryId id |> Result.requireTrue "no such story"
        do! File.Exists(headerPath root id) |> Result.requireTrue $"no story '{id}'"
    }

/// True if `id` is a story id with a story.json.
let exists root (id: string) = (requireStory root id).IsOk

/// A last line with no newline after it is kept if it is a whole page (or blank); otherwise it is torn.
let private wholeOrBlank (line: string) = line.Trim() = "" || (Json.deserialize<Page> line).IsOk

/// pages.jsonl's text as its page lines (blank lines skipped; "\r\n" from older builds is read too) and, apart, a
/// torn last line: one with no newline after it that is not a page, half a page from a write cut short. An unended
/// last line that is a whole page is a page. A bad line that ends in a newline is a page line (load fails on it).
let private pageLines (text: string) =
    let parts = text.Split '\n' |> Array.map _.TrimEnd('\r') |> Array.toList
    // Split ends with "" exactly when the text ends in "\n" (or is empty); every other part ended in a newline.
    let ended = parts |> List.take (parts.Length - 1) |> List.filter (fun line -> line.Trim() <> "")

    match List.last parts with
    | last when last.Trim() = "" -> ended, None
    | last when wholeOrBlank last -> ended @ [ last ], None
    | torn -> ended, Some torn

let private readPageLines root id =
    tryReadText (pagesPath root id)
    |> Option.map pageLines
    |> Result.requireSome "pages.jsonl cannot be read"

let private newline = byte '\n'

/// The log's last line when the log does not end in a newline: where it starts (in bytes) and its text.
let private unendedLine (stream: FileStream) =
    let endsInNewline () =
        stream.Seek(-1L, SeekOrigin.End) |> ignore
        stream.ReadByte() = int newline

    if stream.Length = 0L || endsInNewline () then
        None
    else
        let bytes = Array.zeroCreate<byte>(int stream.Length)
        stream.Seek(0L, SeekOrigin.Begin) |> ignore
        stream.ReadExactly bytes
        let start = Array.LastIndexOf(bytes, newline) + 1
        Some(int64 start, Text.Encoding.UTF8.GetString(bytes, start, bytes.Length - start))

/// Write `line` and its newline at the end of a JSON-lines file in one write, flushed to disk. A torn last line (an
/// unended one that `whole` refuses) is cut off first, and an unended last line that is whole gets its newline, so
/// the file holds exactly the lines its reader read, then this one. While another handle shuts the open out (a reader
/// that shares only reading, #141), it is tried again for about a second before the line is given up. Throws on
/// failure (callers wrap it in tryRead).
let private appendLine (whole: string -> bool) (line: string) (path: string) =
    retrying isSharing writeWaits (fun () ->
        use stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)

        let before =
            match unendedLine stream with
            | None -> ""
            | Some(_, last) when whole last -> "\n"
            | Some(start, _) ->
                stream.SetLength start
                ""

        let bytes = Text.UTF8Encoding(false).GetBytes(before + line + "\n")
        stream.Seek(0L, SeekOrigin.End) |> ignore
        stream.Write(bytes, 0, bytes.Length)
        stream.Flush true)

/// Write `page` at the end of the log (appendLine; a torn last line, see pageLines, is cut off first), so the log
/// holds exactly the pages `load` read, then this one.
let private appendPage (page: Page) (path: string) = appendLine wholeOrBlank (Json.serialize page) path

/// Add a page to a story. The error names no path (it reaches the browser in the turn's Failed event).
let append root (id: string) (page: Page) =
    result {
        do! requireStory root id

        return! tryRead (appendPage page) (pagesPath root id) |> Result.requireSome "the page could not be stored"
    }

/// A last pictures.jsonl line with no newline after it is kept if it is a whole picture (or blank); otherwise it is
/// torn (a write cut short) and the next append cuts it off.
let private wholePicture (line: string) = line.Trim() = "" || (Json.deserialize<Picture> line).IsOk

/// Record a stored page's picture: a line in pictures.jsonl, one write flushed to disk (appendLine). The error
/// names no path.
let appendPicture root (id: string) (picture: Picture) =
    result {
        do! requireStory root id

        return!
            tryRead (appendLine wholePicture (Json.serialize picture)) (picturesPath root id)
            |> Result.requireSome "the picture could not be recorded"
    }

/// The pictures.jsonl lines that read as pictures. A line that does not (a write cut short) is skipped: a picture
/// never costs the story. No file: none (every story from before pictures.jsonl).
let private recordedPictures root (id: string) = recorded<Picture>(picturesPath root id)

/// Each page with its latest recorded picture. A page with none keeps its own Image (pages stored with their
/// picture, before pictures.jsonl); a picture with no page is ignored.
let private withPictures (pictures: Picture list) (pages: Page list) =
    let latest =
        pictures |> List.fold (fun byNumber picture -> Map.add picture.Number picture byNumber) Map.empty

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some picture -> withPicture picture page
        | None -> page)

/// A last voice.jsonl line with no newline after it is kept if it is whole (or blank); otherwise it is torn.
let private wholeVoice (line: string) = line.Trim() = "" || (Json.deserialize<Voice> line).IsOk

/// Record a stored page's audio (its WAV already written whole): a line in voice.jsonl, one write flushed to disk
/// (appendLine). The error names no path.
let appendVoice root (id: string) (voice: Voice) =
    result {
        do! requireStory root id

        return!
            tryRead (appendLine wholeVoice (Json.serialize voice)) (voicesPath root id)
            |> Result.requireSome "the page's audio could not be recorded"
    }

/// The voice.jsonl lines that read as voices; a torn line is skipped. No file: none.
let private recordedVoices root (id: string) = recorded<Voice>(voicesPath root id)

/// Each page with its latest recorded audio; audio with no page is ignored.
let private withVoices (voices: Voice list) (pages: Page list) =
    let latest = voices |> List.fold (fun byNumber voice -> Map.add voice.Number voice byNumber) Map.empty

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some voice -> withVoice voice page
        | None -> page)

/// A last asides.jsonl line with no newline after it is kept if it is a whole aside (or blank); otherwise it is torn.
let private wholeAside (line: string) = line.Trim() = "" || (Json.deserialize<AsideLine> line).IsOk

/// Record an aside on page `number` (#120): a line in asides.jsonl, one write flushed to disk (appendLine). Its events
/// fold after that page's (Evolve.pageEvents). The caller holds the story's pen, so no page is written meanwhile. The
/// error names no path.
let appendAside root (id: string) (number: int) (aside: Aside) =
    result {
        do! requireStory root id

        return!
            tryRead (appendLine wholeAside (Json.serialize { Number = number; Aside = aside })) (asidesPath root id)
            |> Result.requireSome "the answer could not be recorded"
    }

/// The asides.jsonl lines that read as asides, in order. A torn line (a write cut short) is skipped: the aside's facts
/// were never shown as kept. No file: none.
let private recordedAsides root (id: string) = recorded<AsideLine>(asidesPath root id)

/// Each page with its asides, oldest first; an aside with no page is ignored.
let private withAsides (asides: AsideLine list) (pages: Page list) =
    let byPage = asides |> List.groupBy _.Number |> Map.ofList

    pages
    |> List.map (fun page ->
        match byPage.TryFind page.Number with
        | Some lines ->
            { page with
                Asides = Some(lines |> List.map _.Aside) }
        | None -> page)

/// A last chronicle.jsonl line with no newline after it is kept if it is a whole entry (or blank); otherwise it is torn.
let private wholeChronicle (line: string) = line.Trim() = "" || (Json.deserialize<ChronicleLine> line).IsOk

/// Record the chronicle entry written after page `number` (#29): a line in chronicle.jsonl, one write flushed to disk
/// (appendLine). The caller holds the story's pen, so no page is written or torn out meanwhile. The error names no path.
let appendChronicle root (id: string) (number: int) (chronicle: Chronicle) =
    result {
        do! requireStory root id

        return!
            tryRead
                (appendLine
                    wholeChronicle
                    (Json.serialize
                        { Number = number
                          Chronicle = chronicle }))
                (chroniclePath root id)
            |> Result.requireSome "the chronicle could not be recorded"
    }

/// The chronicle.jsonl lines that read as entries, in order. A torn line (a write cut short) is skipped: the entry is
/// written again after a later page. No file: none.
let private recordedChronicles root (id: string) = recorded<ChronicleLine>(chroniclePath root id)

/// Each page with its latest recorded chronicle entry; an entry with no page is ignored.
let private withChronicles (lines: ChronicleLine list) (pages: Page list) =
    let latest =
        lines |> List.fold (fun byNumber line -> Map.add line.Number line.Chronicle byNumber) Map.empty

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some chronicle -> { page with Chronicle = Some chronicle }
        | None -> page)

/// A last notebook.jsonl line with no newline after it is kept if it is a whole line (or blank); otherwise it is torn.
let private wholeNotebook (line: string) = line.Trim() = "" || (Json.deserialize<NotebookLine> line).IsOk

/// Record the DM's notebook as the plot step left it after page `number` (#30): a line in notebook.jsonl, one write
/// flushed to disk (appendLine). It folds after that page's events and asides (Evolve.pageEvents). The caller holds the
/// story's pen, so no page is written or torn out meanwhile. The error names no path.
let appendNotebook root (id: string) (number: int) (notebook: DmNotebook) =
    result {
        do! requireStory root id

        return!
            tryRead
                (appendLine wholeNotebook (Json.serialize { Number = number; Notebook = notebook }))
                (notebookPath root id)
            |> Result.requireSome "the notebook could not be recorded"
    }

/// The notebook.jsonl lines that read as notebooks, in order. A torn line (a write cut short) is skipped: the notebook
/// stays as the line before left it, and the next plot step moves it on from there. No file: none.
let private recordedNotebooks root (id: string) = recorded<NotebookLine>(notebookPath root id)

/// Each page with the latest notebook recorded after it; a line with no page is ignored.
let private withNotebooks (lines: NotebookLine list) (pages: Page list) =
    let latest =
        lines |> List.fold (fun byNumber line -> Map.add line.Number line.Notebook byNumber) Map.empty

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some notebook -> { page with Plotted = Some notebook }
        | None -> page)

/// The story. A torn last line of pages.jsonl (half a page from a write cut short; see pageLines) is left out and
/// told to `report`; the next append or tear-out cuts it off. Any other line that is not a page is an Error.
let loadWith (report: string -> unit) root (id: string) : Result<Story, string> =
    result {
        do! requireStory root id
        let! headerText = tryReadText (headerPath root id) |> Result.requireSome "story.json cannot be read"
        let! header = Json.deserialize<StoryHeader> headerText |> Result.mapError (sprintf "story.json: %s")

        do!
            header.LogVersion <= currentLogVersion
            |> Result.requireTrue $"log version {header.LogVersion} is newer than this build"

        let! lines, torn = readPageLines root id

        torn
        |> Option.iter (fun line ->
            report
                $"story '{id}': left out a torn last line of pages.jsonl ({line.Length} characters; a page write was cut short)")

        let! pages =
            lines
            |> List.mapi (fun index line ->
                Json.deserialize<Page> line |> Result.mapError (fun error -> $"page line {index + 1}: {error}"))
            |> List.sequenceResultM

        return
            { Header = header
              Pages =
                pages
                |> withPictures (recordedPictures root id)
                |> withVoices (recordedVoices root id)
                |> withAsides (recordedAsides root id)
                |> withChronicles (recordedChronicles root id)
                |> withNotebooks (recordedNotebooks root id) }
    }

/// The story (loadWith), a torn last line reported on stderr.
let load root (id: string) = loadWith (eprintfn "Store: %s") root id

/// Every readable story header of a story with at least one whole page, newest first. A story with no pages (its
/// opening was interrupted, e.g. the server stopped mid-opening) cannot be shown or played, so it is left out; its
/// folder stays on disk (only `discard`, for an opening that failed in this process, deletes a story).
let list (StoriesRoot root) =
    let hasPages (storyFolder: string) =
        tryReadText (Path.Combine(storyFolder, "pages.jsonl"))
        |> Option.exists (pageLines >> fst >> List.isEmpty >> not)

    if not (Directory.Exists root) then
        []
    else
        Directory.GetDirectories root
        |> Array.filter hasPages
        |> Array.choose (fun storyFolder ->
            tryReadText (Path.Combine(storyFolder, "story.json"))
            |> Option.bind (Json.deserialize<StoryHeader> >> Result.toOption))
        |> Array.sortByDescending _.Created
        |> Array.toList

/// Replace the file at `path` with `text`, without ever leaving it half-written: the text goes to `path.tmp` (a stale
/// one from a crash is overwritten) and is flushed to disk, then that file replaces `path` in one move. Windows refuses
/// the move while a reader has `path` open (even one that shares a delete), so it is tried again for about a second
/// (#141). If the write fails, `path` is untouched and the temp file is removed. Throws on failure (callers wrap it in
/// tryRead).
let private replaceText (text: string) (path: string) =
    let temporary = path + ".tmp"

    try
        let bytes = Text.UTF8Encoding(false).GetBytes text

        do
            use stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)
            stream.Write(bytes, 0, bytes.Length)
            stream.Flush true

        retrying isMoveRefused writeWaits (fun () -> File.Move(temporary, path, true))
    with _ ->
        // Best effort: a temp file someone else holds open stays, and the next tear-out overwrites it.
        (try
            File.Delete temporary
         with _ ->
             ())

        reraise ()

/// Replace the file at `path` with `lines`, each ending in "\n" (as `append` writes them), in one move (replaceText).
let private replaceLines (lines: string seq) (path: string) =
    replaceText (lines |> Seq.map (fun line -> line + "\n") |> String.concat "") path

/// One file a tear-out rewrites: its text before, its lines after, and the error if it cannot be rewritten.
type private Rewrite =
    { Path: string
      Before: string
      After: string list
      Failure: string }

/// Rewrite the files in order. If one cannot be rewritten, the ones already rewritten get their text back (best
/// effort, each tried as replaceText tries), so a tear-out that fails part-way leaves the story as it was (#141). A
/// file that cannot be put back is logged (#193).
[<TailCall>]
let rec private rewriteAll (log: string -> unit) (rewritten: Rewrite list) (pending: Rewrite list) =
    match pending with
    | [] -> Ok()
    | rewrite :: rest ->
        match tryRead (replaceLines rewrite.After) rewrite.Path with
        | Some() -> rewriteAll log (rewrite :: rewritten) rest
        | None ->
            rewritten
            |> List.iter (fun earlier ->
                if (tryRead (replaceText earlier.Before) earlier.Path).IsNone then
                    log $"{earlier.Path} could not be put back after a failed tear-out ({rewrite.Failure})")

            Error rewrite.Failure

/// Tear out the last page (never the opening page). Its assets stay on disk.
/// Only a story with a story.json: never a folder of something else. Errors name no path; `log` hears a file a failed
/// tear-out could not put back (with its path: a log, not a reply).
let tearOutWith (log: string -> unit) root (id: string) =
    result {
        do! requireStory root id
        let! pagesText = tryReadText (pagesPath root id) |> Result.requireSome "pages.jsonl cannot be read"
        // A torn last line is not a page: it is never what is torn out, and the rewrite drops it.
        let lines, _ = pageLines pagesText
        do! lines.Length > 1 |> Result.requireTrue "the opening page cannot be torn out"
        let torn = lines.Length - 1

        // A side file's rewrite: its lines that `keep` keeps. None without the file. Every file is read before any is
        // written, so a failed rewrite can put each back as it was.
        let side (path: string) (keep: string -> string list) (failure: string) =
            if File.Exists path then
                tryReadText path
                |> Option.map (fun before ->
                    Some
                        { Path = path
                          Before = before
                          After = keep before
                          Failure = failure })
                |> Result.requireSome failure
            else
                Ok None

        // The torn page's asides (#120), its chronicle entry (#29) and its notebook (#30) go first: if the page rewrite then fails and
        // they cannot be put back, the page stays without them (a lost answer), never a later page written under its
        // number with the torn page's asides.
        let! asides =
            side
                (asidesPath root id)
                (linesOf<AsideLine> >> List.filter (fun line -> line.Number < torn) >> List.map Json.serialize)
                "the torn-out page's answers could not be forgotten"

        let! chronicles =
            side
                (chroniclePath root id)
                (linesOf<ChronicleLine> >> List.filter (fun line -> line.Number < torn) >> List.map Json.serialize)
                "the torn-out page's chronicle could not be forgotten"

        // And the notebook written after it (#30): the DM's plan goes back to where it stood before the page.
        let! notebooks =
            side
                (notebookPath root id)
                (linesOf<NotebookLine> >> List.filter (fun line -> line.Number < torn) >> List.map Json.serialize)
                "the torn-out page's notebook could not be forgotten"

        let pages =
            { Path = pagesPath root id
              Before = pagesText
              After = List.take torn lines
              Failure = "the page could not be torn out" }

        return!
            rewriteAll log [] (Option.toList asides @ Option.toList chronicles @ Option.toList notebooks @ [ pages ])
    }

/// Tear out the last page (`tearOutWith`), logging to stderr.
let tearOut root (id: string) = tearOutWith (eprintfn "Store: %s") root id

/// After a tear-out: keep only the recorded pictures of pages up to `lastPage`, so a page written again under a
/// torn-out number never shows the torn page's picture. Unreadable lines go too. The file is replaced in one move
/// (replaceLines), never left half-written. Errors name no path.
let keepPicturesUpTo root (id: string) (lastPage: int) =
    result {
        do! requireStory root id

        if File.Exists(picturesPath root id) then
            let kept =
                recordedPictures root id
                |> List.filter (fun picture -> picture.Number <= lastPage)
                |> List.map Json.serialize

            return!
                tryRead (replaceLines kept) (picturesPath root id)
                |> Result.requireSome "the torn-out page's picture could not be forgotten"
    }

/// After a tear-out: keep only the recorded audio of pages up to `lastPage` (keepPicturesUpTo's twin), so a page
/// written again under a torn-out number is never read in the torn page's words. Errors name no path.
let keepVoicesUpTo root (id: string) (lastPage: int) =
    result {
        do! requireStory root id

        if File.Exists(voicesPath root id) then
            let kept =
                recordedVoices root id
                |> List.filter (fun voice -> voice.Number <= lastPage)
                |> List.map Json.serialize

            return!
                tryRead (replaceLines kept) (voicesPath root id)
                |> Result.requireSome "the torn-out page's audio could not be forgotten"
    }

let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""

/// The title a fork is given: the parent's, another telling.
let forkTitle (parentTitle: string) = $"{parentTitle}, another telling"

/// Copy `relative` (a path inside the story folder, forward slashes) from one story to another, if it exists. A path
/// that leaves the folder is never copied. Throws on a failed copy (callers wrap it in tryRead).
let private copyFile (fromFolder: string) (toFolder: string) (relative: string) =
    let inside (root: string) = Path.GetFullPath(Path.Combine(root, relative))
    let source = inside fromFolder
    let target = inside toFolder

    let within (root: string) (path: string) =
        path.StartsWith(Path.GetFullPath root + string Path.DirectorySeparatorChar, StringComparison.Ordinal)

    if within fromFolder source && within toFolder target && File.Exists source then
        Directory.CreateDirectory(Path.GetDirectoryName(target) |> Option.ofObj |> Option.defaultValue toFolder)
        |> ignore

        File.Copy(source, target, true)

/// Fork a story at `page`: a new story (new id, `seed`, the parent's title and ", another telling", a header that
/// links to the parent and the page) holding the parent's pages 0..page, the pictures.jsonl, voice.jsonl, asides.jsonl, chronicle.jsonl and notebook.jsonl
/// lines of those pages, and the pictures, portraits and audio they use. The parent is only read. The new story's pages.jsonl is written last, in one
/// move, so a fork that fails halfway has no pages (and is discarded). Errors name no path.
let fork root (parentId: string) (page: int) (seed: uint64) (now: DateTimeOffset) : Result<StoryHeader, string> =
    result {
        let! parent = load root parentId
        let! lines, _ = readPageLines root parentId

        do! (page >= 0 && page < parent.Pages.Length) |> Result.requireTrue $"the story has no page {page}"

        let kept = parent.Pages |> List.filter (fun storyPage -> storyPage.Number <= page)
        let pictures = recordedPictures root parentId |> List.filter (fun picture -> picture.Number <= page)
        let voices = recordedVoices root parentId |> List.filter (fun voice -> voice.Number <= page)
        // The answers given at the table up to the page (#120): their facts are part of the world forked.
        let asides = recordedAsides root parentId |> List.filter (fun line -> line.Number <= page)
        // The chronicle entries up to the page (#29): the story so far is the same story.
        let chronicles = recordedChronicles root parentId |> List.filter (fun line -> line.Number <= page)
        // The DM's notebook up to the page (#30): the same plan, which the new telling then moves its own way.
        let notebooks = recordedNotebooks root parentId |> List.filter (fun line -> line.Number <= page)

        // Every look's portrait up to the page (#44); the parent's page pictures are the latest recorded ones (load).
        let characters = Portraits.allPaths kept

        let files =
            // The cover (#38, Illustrate.coverPath) shows the opening, which a fork keeps; it carries no lettering.
            (kept |> List.choose _.Image)
            @ (pictures |> List.map _.Image)
            @ (voices |> List.map _.Audio)
            @ List.ofSeq characters
            @ [ "cover.png" ]
            |> List.distinct

        let title = forkTitle parent.Header.Title

        let makeHeader id =
            { LogVersion = currentLogVersion
              Id = id
              Title = title
              Seed = seed
              Created = now
              Parent = Some { Story = parentId; Page = page }
              Style = parent.Header.Style
              Difficulty = parent.Header.Difficulty }

        let! header = createUnique root makeHeader (newStoryId title now)

        let written =
            tryRead
                (fun _ ->
                    files |> List.iter (copyFile (folder root parentId) (folder root header.Id))
                    replaceLines (pictures |> List.map Json.serialize) (picturesPath root header.Id)
                    replaceLines (voices |> List.map Json.serialize) (voicesPath root header.Id)
                    replaceLines (asides |> List.map Json.serialize) (asidesPath root header.Id)
                    replaceLines (chronicles |> List.map Json.serialize) (chroniclePath root header.Id)
                    replaceLines (notebooks |> List.map Json.serialize) (notebookPath root header.Id)
                    replaceLines (List.take (page + 1) lines) (pagesPath root header.Id))
                ""

        match written with
        | Some() -> return header
        | None ->
            discard root header.Id
            return! Error "the story could not be forked"
    }

// ---------- The retrieval memo (#31, docs/design/retrieval.md) ----------

/// One remembered vector: the text's key (Recall.key) and the vector as Recall.encode wrote it.
type MemoLine = { Key: string; Vector: string }

let private memoPath root id = Path.Combine(folder root id, "memory.jsonl")

/// A last memory.jsonl line with no newline after it is kept if it is a whole line (or blank); otherwise it is torn.
let private wholeMemo (line: string) = line.Trim() = "" || (Json.deserialize<MemoLine> line).IsOk

/// A story's memo of text to vector: the memory.jsonl lines that read as vectors (a torn or unreadable line is
/// skipped, and its text is simply embedded again). No file: empty.
let memo root (id: string) : Map<string, Recall.Vector> =
    recorded<MemoLine>(memoPath root id)
    |> List.choose (fun line -> Recall.decode line.Vector |> Option.map (fun vector -> line.Key, vector))
    |> Map.ofList

/// Add vectors to a story's memo: their lines in one write, flushed to disk (appendLine). The error names no path.
let appendMemo root (id: string) (learned: (string * Recall.Vector) list) =
    result {
        do! requireStory root id

        if not learned.IsEmpty then
            let text =
                learned
                |> List.map (fun (key, vector) ->
                    Json.serialize
                        { Key = key
                          Vector = Recall.encode vector })
                |> String.concat "\n"

            return!
                tryRead (appendLine wholeMemo text) (memoPath root id)
                |> Result.requireSome "the memory could not be recorded"
    }

/// The stories' memos on disk, as retrieval reads and adds to them. The file is derived (the memories come from the
/// pages every time), so tear-out leaves it alone and a fork starts without one. A failed write is raised: the step
/// that learned the vectors reports it, and they are embedded again next time.
let shelf root : Recall.Shelf =
    { Known = memo root
      Learn =
        fun id learned ->
            match appendMemo root id learned with
            | Ok() -> ()
            | Error error -> failwith error }
