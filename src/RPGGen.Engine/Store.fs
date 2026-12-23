/// Stories on disk: stories/<id>/story.json (header) + pages.jsonl (one page per line, append-only) + pictures.jsonl
/// (one line per drawn page picture, since a page is stored before its picture is drawn) + voice.jsonl (one line per
/// page read aloud, #14, for the same reason) + asides.jsonl (#120) + chronicle.jsonl (#29, one line per chronicle
/// entry, written after its page) + counter.jsonl (#328, one line per thing that happened at a trader's counter) +
/// notebook.jsonl (#30, the DM's notebook as the plot step left it after a page).
/// The world is never stored; it is the fold of the pages' events.
module RPGGen.Engine.Store

open System
open System.IO
open System.Text.RegularExpressions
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
let private counterPath root id = Path.Combine(folder root id, "counter.jsonl")
let private voicesPath root id = Path.Combine(folder root id, "voice.jsonl")
let private chroniclePath root id = Path.Combine(folder root id, "chronicle.jsonl")
let private notebookPath root id = Path.Combine(folder root id, "notebook.jsonl")
let private callsPath root id = Path.Combine(folder root id, "calls.jsonl")

/// A question asked at the table (#120), recorded in asides.jsonl against the page it was asked on (the latest then).
type AsideLine = { Number: int; Aside: Aside }

/// What came of one offer at a trader's counter (#328), recorded in counter.jsonl against the latest page then.
type CounterLine = { Number: int; Entry: CounterEntry }

/// A chronicle entry (#29), recorded in chronicle.jsonl against the page it was written after.
type ChronicleLine = { Number: int; Chronicle: Chronicle }

/// The DM's notebook after page `Number` (#30), recorded in notebook.jsonl by the plot step. Never the players'.
/// The plot step's line: the notebook it left, and the story arc's events of the step (#211; missing = None).
type NotebookLine =
    { Number: int
      Notebook: DmNotebook
      Arc: Event list option }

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

/// Ok if `id` is a story id with a story.json (errors name the id, never a path).
let private requireStory root (id: string) =
    result {
        do! isStoryId id |> Result.requireTrue "no such story"
        do! File.Exists(headerPath root id) |> Result.requireTrue $"no story '{id}'"
    }

/// True if `id` is a story id with a story.json.
let exists root (id: string) = (requireStory root id).IsOk

/// A last line of a side file (or of pages.jsonl) with no newline after it is kept if it is a whole `'T` (or blank);
/// otherwise it is torn (a write cut short) and the next append cuts it off.
let private wholeLine<'T> (line: string) = line.Trim() = "" || (Json.deserialize<'T> line).IsOk

let private wholeOrBlank = wholeLine<Page>

/// A JSON-lines text as its lines (blank lines skipped; "\r\n" from older builds is read too) and, apart, a torn last
/// line: one with no newline after it that `whole` refuses, half a line from a write cut short. An unended last line
/// that `whole` accepts is a line. A bad line that ends in a newline is a line (its reader decides what it means).
let private splitLines (whole: string -> bool) (text: string) =
    let parts = text.Split '\n' |> Array.map _.TrimEnd('\r') |> Array.toList
    // Split ends with "" exactly when the text ends in "\n" (or is empty); every other part ended in a newline.
    let ended = parts |> List.take (parts.Length - 1) |> List.filter (fun line -> line.Trim() <> "")

    match List.last parts with
    | last when last.Trim() = "" -> ended, None
    | last when whole last -> ended @ [ last ], None
    | torn -> ended, Some torn

/// pages.jsonl's text as its page lines and, apart, a torn last line (splitLines). A bad line that ends in a newline is
/// a page line (load fails on it).
let private pageLines = splitLines wholeOrBlank

/// A side file's lines read as 'a (or why not), in order, for `load`. A torn last line (splitLines) is left out and told
/// to `report`. No file: none.
let private sideLinesOf<'a> (report: string -> unit) (path: string) =
    let name = Path.GetFileName path

    if not (File.Exists path) then
        Ok []
    else
        tryReadText path
        |> Result.requireSome $"{name} cannot be read"
        |> Result.map (fun text ->
            let lines, torn = splitLines wholeLine<'a> text

            torn
            |> Option.iter (fun line ->
                report $"left out a torn last line of {name} ({line.Length} characters; a write was cut short)")

            lines
            |> List.mapi (fun index line ->
                Json.deserialize<'a> line |> Result.mapError (fun error -> $"{name} line {index + 1}: {error}")))

/// A side file that only adds to its pages (pictures, audio, chronicle): the lines that read as 'a. Each other line
/// is left out and told to `report`; it stays on disk (a tear-out keeps it, forgetFrom). A file that cannot be read
/// counts as none, told to `report`: a picture or a chronicle entry never costs the story.
let private recordedReporting<'a> (report: string -> unit) (path: string) =
    match sideLinesOf<'a> report path with
    | Error error ->
        report error
        []
    | Ok lines ->
        lines
        |> List.choose (function
            | Ok line -> Some line
            | Error error ->
                report $"left out {error} (kept on disk)"
                None)

let private readPageLines root id =
    tryReadText (pagesPath root id)
    |> Option.map pageLines
    |> Result.requireSome "pages.jsonl cannot be read"

/// Remove a story that never got its opening page (its opening or fork failed in this process). A story with a whole
/// page is never removed (an Error): a page shown is never thrown away (#241). The delete is tried again for about a
/// second while another handle holds a file in the folder (#240). Nothing else is ever deleted.
let discard root (id: string) : Result<unit, string> =
    let storyFolder = folder root id

    if not (Directory.Exists storyFolder) then
        Ok()
    else
        let pagesFile = pagesPath root id

        let pages =
            if File.Exists pagesFile then tryReadText pagesFile |> Option.map (pageLines >> fst) else Some []

        match pages with
        | Some(_ :: _) -> Error $"story '{id}' has a page: it is kept"
        // Unreadable now (a lock, a scan): it may hold a page, so the story is kept.
        | None -> Error $"story '{id}': pages.jsonl cannot be read, so it is kept"
        | Some [] ->
            try
                retrying isMoveRefused writeWaits (fun () -> Directory.Delete(storyFolder, true))
                Ok()
            with error ->
                Error $"story '{id}' could not be removed ({error.Message})"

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

/// Write `bytes` to `temporary`, flushed to disk, then move it over `path` in one move. Windows refuses the move while a
/// reader has `path` open (even one that shares a delete), so it is tried again for about a second (#141). If the write
/// fails, `path` is untouched and the temp file is removed (best effort: one someone else holds open stays, and the next
/// write overwrites it). Throws on failure.
let private replaceBytes (temporary: string) (bytes: byte array) (path: string) =
    try
        do
            use stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)
            stream.Write(bytes, 0, bytes.Length)
            stream.Flush true

        retrying isMoveRefused writeWaits (fun () -> File.Move(temporary, path, true))
    with _ ->
        (try
            File.Delete temporary
         with _ ->
             ())

        reraise ()

/// Write a picture or a recording whole (#240): to `path.part` first, flushed, then moved into place (replaceBytes), so
/// a crash or a failed write never leaves a cut-short file at `path`. Its folder is made if missing. Throws on failure.
let writeWhole (path: string) (bytes: byte array) =
    Path.GetDirectoryName path
    |> Option.ofObj
    |> Option.iter (fun directory -> Directory.CreateDirectory directory |> ignore)

    replaceBytes (path + ".part") bytes path

/// The eight bytes every PNG begins with, and the IEND chunk (no data, its type, its CRC) every whole one ends with.
let private pngStart = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]

let private pngEnd =
    [| 0uy; 0uy; 0uy; 0uy; 0x49uy; 0x45uy; 0x4Euy; 0x44uy; 0xAEuy; 0x42uy; 0x60uy; 0x82uy |]

/// True if a whole PNG is at `path`: its signature first and its end chunk last. A 0-byte or cut-short picture (a
/// crash mid-write, before pictures were written whole) is not one, so it counts as missing and is drawn again (#240).
let isWholePng (path: string) =
    try
        use stream =
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite ||| FileShare.Delete)

        if stream.Length < int64 (pngStart.Length + pngEnd.Length) then
            false
        else
            let head = Array.zeroCreate<byte> pngStart.Length
            stream.ReadExactly head
            stream.Seek(int64 -pngEnd.Length, SeekOrigin.End) |> ignore
            let tail = Array.zeroCreate<byte> pngEnd.Length
            stream.ReadExactly tail
            head = pngStart && tail = pngEnd
    with _ ->
        false

/// Replace the file at `path` with `text`, without ever leaving it half-written: through `path.tmp` (a stale one from a
/// crash is overwritten), replaceBytes. Throws on failure (callers wrap it in tryRead).
let private replaceText (text: string) (path: string) =
    replaceBytes (path + ".tmp") (Text.UTF8Encoding(false).GetBytes text) path

/// Replace the file at `path` with `lines`, each ending in "\n" (as `append` writes them), in one move (replaceText).
let private replaceLines (lines: string seq) (path: string) =
    replaceText (lines |> Seq.map (fun line -> line + "\n") |> String.concat "") path

/// The page a side file's line is recorded against, read alone: a line whose other fields no longer read (an older or
/// newer shape) still has its number.
type private Numbered = { Number: int }

let private numberOf (line: string) = Json.deserialize<Numbered> line |> Result.toOption |> Option.map _.Number

/// The side files whose lines are recorded against a page, each with its test of a whole line (wholeLine).
let private sideFiles root id : (string * (string -> bool)) list =
    [ picturesPath root id, wholeLine<Picture>
      voicesPath root id, wholeLine<Voice>
      asidesPath root id, wholeLine<AsideLine>
      counterPath root id, wholeLine<CounterLine>
      chroniclePath root id, wholeLine<ChronicleLine>
      notebookPath root id, wholeLine<NotebookLine> ]

/// Why a side file's stray lines were not forgotten: the file could not be read just now (a lock, a scan), so whether
/// it holds any is not known; or it holds some and could not be rewritten.
type private Unforgotten =
    | Unread of string
    | NotRewritten of string

    member unforgotten.Text =
        match unforgotten with
        | Unread text
        | NotRewritten text -> text

/// Forget every side file's lines recorded against page `first` or later (pages that are not, or no longer, stored):
/// each file that has one is rewritten in one move (replaceLines) with its other lines exactly as written. A line with
/// no number that reads is kept: nothing is deleted that cannot be read (#240). A torn last line is dropped, as the
/// next append would cut it off. Why each file was not done (no path), or none.
let private forgetFrom root id (first: int) : Unforgotten list =
    sideFiles root id
    |> List.choose (fun (path, whole) ->
        let name = Path.GetFileName path

        if not (File.Exists path) then
            None
        else
            match tryReadText path with
            | None -> Some(Unread $"{name} cannot be read")
            | Some text ->
                let lines, _ = splitLines whole text

                let kept =
                    lines |> List.filter (fun line -> numberOf line |> Option.forall (fun number -> number < first))

                if kept.Length = lines.Length then
                    None
                else
                    match tryRead (replaceLines kept) path with
                    | Some() -> None
                    | None -> Some(NotRewritten $"{name} could not be rewritten"))

/// A line of the world's side files (asides #120; deals #328; the plot step's notebook and story-arc events, #30, #211) that does
/// not read (an older or newer shape): where it is, the page it is recorded against when that much reads, and why.
type private UnreadLine =
    { Place: string
      Number: int option
      Why: string }

/// The lines of the side file at `path` that do not read as 'a. A file that cannot be read just now counts as none.
let private unreadLines<'a> (path: string) : UnreadLine list =
    let name = Path.GetFileName path

    if not (File.Exists path) then
        []
    else
        tryReadText path
        |> Option.map (fun text ->
            splitLines wholeLine<'a> text
            |> fst
            |> List.indexed
            |> List.choose (fun (index, line) ->
                match Json.deserialize<'a> line with
                | Ok _ -> None
                | Error why ->
                    Some
                        { Place = $"{name} line {index + 1}"
                          Number = numberOf line
                          Why = why }))
        |> Option.defaultValue []

/// The world's side-file lines that do not read. Leaving one out changes the world, so `load` reports each loudly and
/// `append` writes no page after one (#240); the story still opens, to read, tear out or fork from before it.
let private unreadWorldLines root id =
    unreadLines<AsideLine>(asidesPath root id)
    @ unreadLines<NotebookLine>(notebookPath root id)
    @ unreadLines<CounterLine>(counterPath root id)

/// How a reader goes on past an unreadable line of the world: a fork from before its page leaves it behind.
let private wayOut (line: UnreadLine) =
    match line.Number with
    | Some number when number > 0 -> $"fork the story at a page before page {number} to go on"
    | _ -> "mend or delete that line in the story's folder to go on" // every fork and tear-out keeps it (#341)

/// Record one line of a side file (pictures, voice, asides, chronicle, notebook) of a stored story: appendLine, one
/// write flushed to disk. `failure` is the error's text; it names no path.
let private appendRecord<'T>
    (pathOf: StoriesRoot -> string -> string)
    (root: StoriesRoot)
    (id: string)
    (record: 'T)
    (failure: string)
    =
    result {
        do! requireStory root id

        return!
            tryRead (appendLine wholeLine<'T> (Json.serialize record)) (pathOf root id)
            |> Result.requireSome failure
    }

/// The latest of each page's recorded lines (a later line replaces an earlier one), by page number.
let private latestByNumber (number: 'T -> int) (lines: 'T list) =
    lines |> List.map (fun line -> number line, line) |> Map.ofList

/// Write `page` at the end of the log (appendLine; a torn last line, see pageLines, is cut off first), so the log
/// holds exactly the pages `load` read, then this one.
let private appendPage (page: Page) (path: string) = appendLine wholeOrBlank (Json.serialize page) path

/// Add a page to a story. Side-file lines recorded against its number or later belong to a torn-out page (a tear-out
/// that crashed or failed after rewriting pages.jsonl): they are forgotten first, so the page never takes them, and it
/// is not stored while one is known and cannot be (#240). A side file that cannot be read just now (a lock, a scan) is
/// told to `log` and does not cost the turn. No page is written after a line of the world that does not read
/// (unreadWorldLines): the error names it. Errors name no path (they reach the browser in the turn's Failed event).
let appendWith (log: string -> unit) root (id: string) (page: Page) =
    result {
        do! requireStory root id

        let unforgotten = forgetFrom root id page.Number

        unforgotten
        |> List.iter (fun reason -> log $"story '{id}': before page {page.Number}, {reason.Text}")

        do!
            unforgotten
            |> List.exists _.IsNotRewritten
            |> not
            |> Result.requireTrue "the page could not be stored (a torn-out page's lines could not be forgotten)"

        match
            unreadWorldLines root id
            |> List.filter (fun line -> line.Number |> Option.forall (fun number -> number < page.Number))
        with
        | line :: _ ->
            return! Error $"no new page is written while {line.Place} (the story's world) cannot be read; {wayOut line}"
        | [] -> ()

        return! tryRead (appendPage page) (pagesPath root id) |> Result.requireSome "the page could not be stored"
    }

/// Add a page to a story (`appendWith`), logging to stderr.
let append root (id: string) (page: Page) = appendWith (eprintfn "Store: %s") root id page

/// Record a stored page's picture: a line in pictures.jsonl, one write flushed to disk (appendLine). The error
/// names no path.
let appendPicture root (id: string) (picture: Picture) =
    appendRecord picturesPath root id picture "the picture could not be recorded"

/// The pictures.jsonl lines that read as pictures. A line that does not (a write cut short) is skipped: a picture
/// never costs the story. No file: none (every story from before pictures.jsonl).
let private recordedPictures root (id: string) = recorded<Picture>(picturesPath root id)

/// Each page with its latest recorded picture. A page with none keeps its own Image (pages stored with their
/// picture, before pictures.jsonl); a picture with no page is ignored.
let private withPictures (pictures: Picture list) (pages: Page list) =
    let latest = pictures |> latestByNumber _.Number

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some picture -> withPicture picture page
        | None -> page)

/// Record a stored page's audio (its WAV already written whole): a line in voice.jsonl, one write flushed to disk
/// (appendLine). The error names no path.
let appendVoice root (id: string) (voice: Voice) =
    appendRecord voicesPath root id voice "the page's audio could not be recorded"

/// The voice.jsonl lines that read as voices; a torn line is skipped. No file: none.
let private recordedVoices root (id: string) = recorded<Voice>(voicesPath root id)

/// Each page with its latest recorded audio; audio with no page is ignored.
let private withVoices (voices: Voice list) (pages: Page list) =
    let latest = voices |> latestByNumber _.Number

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some voice -> withVoice voice page
        | None -> page)

/// Record an aside on page `number` (#120): a line in asides.jsonl, one write flushed to disk (appendLine). Its events
/// fold last of that page's (Evolve.pageEvents). The caller holds the story's pen, so no page is written meanwhile. The
/// error names no path.
let appendAside root (id: string) (number: int) (aside: Aside) =
    appendRecord asidesPath root id { Number = number; Aside = aside } "the answer could not be recorded"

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

/// Record what came of an offer at a counter while page `number` was the latest (#328): a line in counter.jsonl, as
/// `appendAside`. Its events fold last (Evolve.pageEvents).
let appendCounter root (id: string) (number: int) (entry: CounterEntry) =
    appendRecord counterPath root id { Number = number; Entry = entry } "the deal could not be recorded"

/// Each page with what happened at the counter, oldest first; a line with no page is ignored.
let private withCounter (lines: CounterLine list) (pages: Page list) =
    let byPage = lines |> List.groupBy _.Number |> Map.ofList

    pages
    |> List.map (fun page ->
        { page with
            Counter = byPage.TryFind page.Number |> Option.map (List.map _.Entry) })

/// Record the chronicle entry written after page `number` (#29): a line in chronicle.jsonl, one write flushed to disk
/// (appendLine). The caller holds the story's pen, so no page is written or torn out meanwhile. The error names no path.
let appendChronicle root (id: string) (number: int) (chronicle: Chronicle) =
    appendRecord
        chroniclePath
        root
        id
        { Number = number
          Chronicle = chronicle }
        "the chronicle could not be recorded"

/// Each page with its latest recorded chronicle entry; an entry with no page is ignored.
let private withChronicles (lines: ChronicleLine list) (pages: Page list) =
    let latest = lines |> List.map (fun line -> line.Number, line.Chronicle) |> Map.ofList

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some chronicle -> { page with Chronicle = Some chronicle }
        | None -> page)

/// Record the DM's notebook as the plot step left it after page `number` (#30): a line in notebook.jsonl, one write
/// flushed to disk (appendLine). It folds after that page's events (Evolve.pageEvents). The caller holds the
/// story's pen, so no page is written or torn out meanwhile. The error names no path.
let appendNotebook root (id: string) (number: int) (notebook: DmNotebook) =
    appendRecord
        notebookPath
        root
        id
        { Number = number
          Notebook = notebook
          Arc = None }
        "the notebook could not be recorded"

/// Record the plot step after page `number` with the story arc's events of the step (#211, docs/design/story-arc.md
/// §9): one line in notebook.jsonl, as `appendNotebook`. They fold after the page's events, before the
/// notebook (Evolve.pageEvents), so a torn-out page takes them with it.
let appendPlot root (id: string) (number: int) (notebook: DmNotebook) (arc: Event list) =
    appendRecord
        notebookPath
        root
        id
        { Number = number
          Notebook = notebook
          Arc = (if arc.IsEmpty then None else Some arc) }
        "the notebook could not be recorded"

/// Each page with the latest notebook recorded after it; a line with no page is ignored.
let private withNotebooks (lines: NotebookLine list) (pages: Page list) =
    let latest = lines |> List.map (fun line -> line.Number, line) |> Map.ofList

    pages
    |> List.map (fun page ->
        match latest.TryFind page.Number with
        | Some line ->
            { page with
                Plotted = Some line.Notebook
                Arced = line.Arc }
        | None -> page)

/// One span of a page's run (#212, docs/design/dm-screen.md): a stage or a model call, recorded in calls.jsonl by the
/// Server's DM screen as the span stops. Never merged into a page: only the DM screen reads it. `Run` is the trace id of
/// the run that wrote the page, so a page written again (after a tear-out) is told apart from the torn one.
type CallLine =
    {
        Number: int
        Run: string
        Stage: string
        Started: DateTimeOffset
        Seconds: float
        Trace: string
        Span: string
        /// The side question asked (`rpggen.question`), if the span is one.
        Question: string option
        /// The answer words' odds (`rpggen.odds`), if the span read any.
        Odds: string option
        /// Why the span failed, if it did.
        Failed: string option
        /// Some true: a span of the DM's plans or under one (Telemetry.spoilerTag, #238): its question, odds and
        /// failure are spoilers. Missing (lines recorded before #238): the DM screen reads it from the stage's name.
        Spoiler: bool option
    }

/// Record a span of a page's run (#212): a line in calls.jsonl, one write flushed to disk (appendLine). The file is
/// append-only: tear-out and fork leave it alone (the DM screen keeps each page's latest run). The error names no path.
let appendCall root (id: string) (line: CallLine) = appendRecord callsPath root id line "a call could not be recorded"

/// The calls.jsonl lines that read as calls, in order; a torn line is skipped. No file: none.
let recordedCalls root (id: string) = recorded<CallLine>(callsPath root id)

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

        let side (message: string) = report $"story '{id}': {message}"

        // A line of the world that does not read is reported loudly: the story opens (to read, tear out or fork) with
        // the world read without it, and no new page is written (append).
        unreadWorldLines root id
        |> List.iter (fun line ->
            report
                $"story '{id}': {line.Place} does not read ({line.Why}); the world is read without it and no new page is written until it is fixed; {wayOut line}")

        // Their lines that read (a torn last line or an unreadable file is reported; an unreadable line just was).
        let world (lines: Result<Result<'a, string> list, string>) =
            match lines with
            | Error error ->
                side error
                []
            | Ok lines -> lines |> List.choose Result.toOption

        let asides = world (sideLinesOf<AsideLine> side (asidesPath root id))
        let deals = world (sideLinesOf<CounterLine> side (counterPath root id))
        let notebooks = world (sideLinesOf<NotebookLine> side (notebookPath root id))

        return
            { Header = header
              Pages =
                pages
                |> withPictures (recordedReporting<Picture> side (picturesPath root id))
                |> withVoices (recordedReporting<Voice> side (voicesPath root id))
                |> withAsides asides
                |> withCounter deals
                |> withChronicles (recordedReporting<ChronicleLine> side (chroniclePath root id))
                |> withNotebooks notebooks }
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

/// Tear out the last page (never the opening page). Its assets stay on disk. pages.jsonl is rewritten first, in one
/// move: if that fails nothing has changed (an Error). Then the torn page's lines go from every side file (forgetFrom):
/// its picture, audio, asides (#120), deals (#328), chronicle entry (#29), and the notebook and story-arc events the plot step wrote
/// after it (#30, #211). A crash or failure between the two leaves only lines with no page, which `load` leaves out and
/// `append` forgets before a page is stored under that number again, so no page ever takes another page's lines, and
/// no kept page loses its own (#240). Only a story with a story.json: never a folder of something else. Errors name no
/// path; `log` hears a side file that could not be rewritten.
let tearOutWith (log: string -> unit) root (id: string) =
    result {
        do! requireStory root id
        let! pagesText = tryReadText (pagesPath root id) |> Result.requireSome "pages.jsonl cannot be read"
        // A torn last line is not a page: it is never what is torn out, and the rewrite drops it.
        let lines, _ = pageLines pagesText
        do! lines.Length > 1 |> Result.requireTrue "the opening page cannot be torn out"
        let torn = lines.Length - 1

        do!
            tryRead (replaceLines (List.take torn lines)) (pagesPath root id)
            |> Result.requireSome "the page could not be torn out"

        forgetFrom root id torn
        |> List.iter (fun failure ->
            log
                $"story '{id}': after tearing out page {torn}, {failure.Text} (its lines are forgotten before the next page)")
    }

/// Tear out the last page (`tearOutWith`), logging to stderr.
let tearOut root (id: string) = tearOutWith (eprintfn "Store: %s") root id


let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""

/// The title a fork is given: the parent's, another telling.
let forkTitle (parentTitle: string) = $"{parentTitle}, another telling"

/// The opening pages of the books begun after the story `id` (#223); a fork of one is the same book.
let sequels root (id: string) : Page list =
    list root
    |> List.filter (fun header -> header.Parent.IsNone && header.Follows |> Option.exists (fun link -> link.Story = id))
    |> List.choose (fun header -> load root header.Id |> Result.toOption)
    |> List.choose (fun story -> List.tryHead story.Pages)

/// The title of a closed book's next one (#223): "Mill Ford, book 2", then "Mill Ford, book 3". `others`: how many were
/// begun after it already, so that the library tells them apart: "Mill Ford, book 2, tale 2".
let sequelTitle (others: int) (earlier: StoryHeader) =
    let book, title =
        match earlier.Follows with
        | Some link when earlier.Title.Contains $", book {link.Book}" ->
            // Which tale of its book the earlier one was is not the next book's.
            link.Book + 1, Regex.Replace(earlier.Title, $", book {link.Book}(, tale \\d+)?", $", book {link.Book + 1}")
        | link ->
            let book = 1 + (link |> Option.map _.Book |> Option.defaultValue 1)
            book, $"{earlier.Title}, book {book}"

    book, (if others = 0 then title else $"{title}, tale {others + 1}")

/// Copy `from` (a path inside its story folder, forward slashes) to `toward` in another, if it exists. A path that
/// leaves its folder is never copied. Throws on a failed copy (callers wrap it in tryRead).
let private copyAs (fromFolder: string) (toFolder: string) (from: string) (toward: string) =
    let source = Path.GetFullPath(Path.Combine(fromFolder, from))
    let target = Path.GetFullPath(Path.Combine(toFolder, toward))

    let within (root: string) (path: string) =
        path.StartsWith(Path.GetFullPath root + string Path.DirectorySeparatorChar, StringComparison.Ordinal)

    if within fromFolder source && within toFolder target && File.Exists source then
        Directory.CreateDirectory(Path.GetDirectoryName(target) |> Option.ofObj |> Option.defaultValue toFolder)
        |> ignore

        File.Copy(source, target, true)

/// Copy `relative` from one story to another, if it exists (copyAs).
let private copyFile (fromFolder: string) (toFolder: string) (relative: string) =
    copyAs fromFolder toFolder relative relative

/// Fork a story at `page`: a new story (new id, `seed`, the parent's title and ", another telling", a header that
/// links to the parent and the page) holding the parent's pages 0..page, the pictures.jsonl, voice.jsonl, asides.jsonl, counter.jsonl, chronicle.jsonl and notebook.jsonl
/// lines of those pages, and the pictures, portraits, audio and voices they use. The parent is only read. The new story's pages.jsonl is written last, in one
/// move, so a fork that fails halfway has no pages (and is discarded). Errors name no path.
let fork root (parentId: string) (page: int) (seed: uint64) (now: DateTimeOffset) : Result<StoryHeader, string> =
    result {
        let! parent = load root parentId
        let! lines, _ = readPageLines root parentId

        do! (page >= 0 && page < parent.Pages.Length) |> Result.requireTrue $"the story has no page {page}"

        let kept = parent.Pages |> List.filter (fun storyPage -> storyPage.Number <= page)
        let pictures = recordedPictures root parentId |> List.filter (fun picture -> picture.Number <= page)
        let voices = recordedVoices root parentId |> List.filter (fun voice -> voice.Number <= page)

        // Every look's portrait up to the page (#44); the parent's page pictures are the latest recorded ones (load).
        let characters = Portraits.allPaths kept

        let files =
            // The cover (#38, Illustrate.coverPath) shows the opening, which a fork keeps; it carries no lettering.
            (kept |> List.choose _.Image)
            @ (pictures |> List.map _.Image)
            @ (voices |> List.map _.Audio)
            @ List.ofSeq characters
            @ List.ofSeq (Clips.allPaths kept)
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
              Difficulty = parent.Header.Difficulty
              Follows = parent.Header.Follows }

        let! header = createUnique root makeHeader (newStoryId title now)

        let written =
            tryRead
                (fun _ ->
                    files |> List.iter (copyFile (folder root parentId) (folder root header.Id))

                    // Every side file's lines of pages 0..page as written (#240: a line that no longer reads is
                    // copied, never dropped): pictures, audio, the answers given at the table (#120), the chronicle
                    // (#29), and the DM's notebook and story-arc events (#30, #211), which the new telling then moves
                    // its own way. A parent file that cannot be read fails the fork.
                    List.zip (sideFiles root parentId) (sideFiles root header.Id)
                    |> List.iter (fun ((parentPath, whole), (childPath, _)) ->
                        let lines =
                            if File.Exists parentPath then
                                splitLines whole (readShared parentPath)
                                |> fst
                                |> List.filter (fun line ->
                                    numberOf line |> Option.forall (fun number -> number <= page))
                            else
                                []

                        replaceLines lines childPath)

                    replaceLines (List.take (page + 1) lines) (pagesPath root header.Id))
                ""

        match written with
        | Some() -> return header
        | None ->
            // A fork has no page until its pages.jsonl is moved in last, so discard never refuses it.
            discard root header.Id |> ignore
            return! Error "the story could not be forked"
    }

/// Whether another book may follow the story (#223). The library asks this of every story, so only one whose log holds
/// the book's closing (the plot step's line, or a page's own event) is loaded.
let mayFollow root (id: string) =
    [ notebookPath root id; pagesPath root id ]
    |> List.exists (fun path ->
        File.Exists path && tryReadText path |> Option.exists _.Contains($"\"{nameof BookClosed}\""))
    && (load root id |> Result.exists (fun story -> Sequel.mayFollow story.World))

/// Copy the people of a closed book into its sequel (#223): the portrait of the look the carried world describes them by
/// (not always their first: a look can be written after they were drawn, #243), as their first there, and their voice if it was made from the look they still have (#46, Clips.carried). One not made yet is
/// left out: it is made when it is needed. A copy that fails costs only that file; it is told to `log`.
let carryPeople (log: string -> unit) root (earlier: Story) (sequel: StoryHeader) (setup: Event list) =
    let made =
        setup
        |> List.choose (fun event ->
            match event with
            | CharacterCreated character -> Some(character.Id, Portraits.looks character)
            | _ -> None)

    let looks = Portraits.looksOf earlier.Pages

    for id, carried in made do
        let theirs = looks.TryFind id |> Option.defaultValue []

        match Portraits.pathOf id theirs carried with
        | None -> ()
        | Some path ->
            let copied =
                tryRead (copyAs (folder root earlier.Header.Id) (folder root sequel.Id) path) (Portraits.original id)

            if copied.IsNone then
                log $"story '{sequel.Id}': the portrait of {Id.character id} could not be copied"

    for clip in Clips.carried earlier.Pages setup do
        let copied = tryRead (copyAs (folder root earlier.Header.Id) (folder root sequel.Id) clip) clip

        if copied.IsNone then
            log $"story '{sequel.Id}': the voice {clip} could not be copied"
