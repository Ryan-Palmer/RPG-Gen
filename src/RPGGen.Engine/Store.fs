/// Stories on disk: stories/<id>/story.json (header) + pages.jsonl (one page per line, append-only) + pictures.jsonl
/// (one line per drawn page picture, since a page is stored before its picture is drawn) + voice.jsonl (one line per
/// page read aloud, #14, for the same reason) + asides.jsonl (#120) + chronicle.jsonl (#29, one line per chronicle
/// entry, written after its page) + counter.jsonl (#328, one line per thing that happened at a trader's counter) +
/// notebook.jsonl (#30, the DM's notebook as the plot step left it after a page).
/// The world is never stored; it is the fold of the pages' events.
module RPGGen.Engine.Store

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open FsToolkit.ErrorHandling
open RPGGen.Core

let currentLogVersion = 2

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

/// Where page `number`'s audio is kept as a WAV, relative to the story folder: a story saved before FLAC, or a page
/// whose sound could not be packed.
let voicePath (number: int) = $"voice/{number}.wav"

/// Where it is kept as FLAC.
let voiceFlacPath (number: int) = $"voice/{number}.flac"

/// Every file that may hold page `number`'s audio.
let voicePaths (number: int) = [ voicePath number; voiceFlacPath number ]

/// The page's picture, relative to the story folder.
let picturePath (number: int) = $"pages/{number}.png"

/// The page with its audio, and the voice's timings beside the page's own.
let private withVoice (voice: Voice) (page: Page) =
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

/// The longest story id accepted: a stamp, a title slug (cut by newStoryId) and a suffix, with room to spare.
let private maxIdLength = 120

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

/// The plot step's line for page `Number` (#30): the DM's notebook as the step left it, and the story arc's events of
/// the step (#211; missing = None). Never the players'.
type NotebookLine =
    { Number: int
      Notebook: DmNotebook
      Arc: Event list option }

/// Write a file that must not exist yet (FileMode.CreateNew, so of two racing writers only one succeeds).
let private writeNew (path: string) (text: string) =
    tryRead
        (fun (newPath: string) ->
            use stream = new FileStream(newPath, FileMode.CreateNew, FileAccess.Write)
            stream.Write(Text.UTF8Encoding(false).GetBytes text)
            // A crash of the machine soon after must not leave NULs in story.json, which is never written again (#599).
            stream.Flush true)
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

/// A line without the "\r" of older builds and the NULs that a crash of the machine may leave round it. A line of nothing but
/// NULs stays as it is: something was there.
let private bare (line: string) =
    match line.Trim('\r', '\000') with
    | "" when line.Contains '\000' -> line
    | bare -> bare

/// Whether a line is JSON at all. One that is not was damaged (#599); one that is, and still does not read (readLines), is of an
/// older or a newer build, which may read it.
let private isJson (line: string) =
    try
        use _json = JsonDocument.Parse line
        true
    with :? JsonException ->
        false

/// A last line of a side file (or of pages.jsonl) with no newline after it is kept if it is whole JSON (or blank), whichever build
/// wrote it: half a line never is. Otherwise it is torn (a write cut short) and the next append cuts it off.
let private isWhole (line: string) = line.Trim() = "" || (line.TrimStart().StartsWith '{' && isJson (bare line))

/// A JSON-lines text as its lines (blank lines skipped; "\r\n" from older builds is read too) and, apart, a torn last
/// line: one with no newline after it that is not whole (isWhole), half a line from a write cut short. An unended last line
/// that is whole is a line. A bad line that ends in a newline is a line (its reader decides what it means).
let private splitLines (text: string) =
    let parts = text.Split '\n' |> Array.map bare |> Array.toList
    // Split ends with "" exactly when the text ends in "\n" (or is empty); every other part ended in a newline.
    let ended = parts |> List.take (parts.Length - 1) |> List.filter (fun line -> line.Trim() <> "")

    match List.last parts with
    | last when last.Trim() = "" -> ended, None
    | last when isWhole last -> ended @ [ last ], None
    | torn -> ended, Some torn

/// A line of a side file that does not read, not even in part (OtherBuilds): where it is, and why.
type private UnreadLine =
    {
        Place: string
        /// Not JSON at all (isJson): no build will read it.
        Damaged: bool
        Why: string
    }

/// A side file as read: its lines that read as 'a, in order, what was stepped over in them, those that do not read, and what to
/// say of a torn last line (splitLines), if it has one.
type private SideFile<'a> =
    { Read: 'a list
      SteppedOver: string list
      Unread: UnreadLine list
      Torn: string option }

/// The page a side file's line is recorded against, read alone: a line whose other fields no longer read (an older or
/// newer shape) still has its number.
type private Numbered = { Number: int }

/// Each line as a 'a, with the names of what was stepped over in it. When only one is JSON and does not read, it is read with its one
/// turned bit turned back, if that is what ails it (TurnedBit): nothing is lost then. Any other is of another build, and what this
/// one knows of it is read (OtherBuilds). The file stays as it is.
let private readLines<'a> (lines: string list) : Result<'a * string list, string> list =
    let read = lines |> List.map Json.deserialize<'a>
    let isForeign (line, read: Result<'a, string>) = read.IsError && isJson line

    let known line why = OtherBuilds.read<'a> line |> Result.requireSome why
    let whole = List.map (Result.map (fun value -> value, []))

    match List.zip lines read |> List.indexed |> List.filter (snd >> isForeign) with
    | [] -> whole read
    | [ at, (line, Error why) ] ->
        let mended =
            TurnedBit.mend
                (OtherBuilds.names<'a>()).Contains
                (fun text -> (Json.deserialize<'a> text).IsOk)
                why
                (List.removeAt at lines)
                line
            |> Option.bind (Json.deserialize<'a> >> Result.toOption)
            |> Option.map (fun value -> value, [])

        whole read
        |> List.updateAt at (mended |> Option.map Ok |> Option.defaultWith (fun () -> known line why))
    | _ ->
        List.zip lines (whole read)
        |> List.map (fun (line, read) ->
            match read with
            | Error why when isJson line -> known line why
            | read -> read)

/// A story.json, as far as this build knows it.
let private readHeader (text: string) = readLines<StoryHeader> [ text ] |> List.head |> Result.map fst

/// What the log says of a line that another build wrote, and what was stepped over in it: names, never the story's words.
let private steppedOver (place: string) (names: string list) =
    let names =
        names
        |> List.countBy id
        |> List.map (fun (name, times) -> if times > 1 then $"{name} x{times}" else name)

    let names = String.concat ", " names
    $"{place} is of another build: stepped over what this one does not know ({names}); the file keeps it"

let private numberOf (line: string) =
    readLines<Numbered> [ line ] |> List.head |> Result.toOption |> Option.map (fst >> _.Number)

/// The side file at `path`, or why it cannot be read just now. No file: no lines.
let private readSide<'a> (path: string) : Result<SideFile<'a>, string> =
    let name = Path.GetFileName path

    if not (File.Exists path) then
        Ok
            { Read = []
              SteppedOver = []
              Unread = []
              Torn = None }
    else
        tryReadText path
        |> Result.requireSome $"{name} cannot be read"
        |> Result.map (fun text ->
            let lines, torn = splitLines text

            let read, unread =
                List.zip lines (readLines<'a> lines)
                |> List.indexed
                |> List.partitionWith (fun (index, (line, read)) ->
                    match read with
                    | Ok(read, over) -> Choice1Of2(read, index, over)
                    | Error why ->
                        Choice2Of2
                            { Place = $"{name} line {index + 1}"
                              Damaged = not (isJson line)
                              Why = why })

            { Read = read |> List.map (fun (read, _, _) -> read)
              SteppedOver =
                [ for _, index, over in read do
                      if not over.IsEmpty then
                          steppedOver $"{name} line {index + 1}" over ]
              Unread = unread
              Torn =
                torn
                |> Option.map (fun line ->
                    $"left out a torn last line of {name} ({line.Length} characters; a write was cut short)") })

/// The file's lines that read. A torn last line, or a file that cannot be read (it counts as none), is told to `report`.
let private readable (report: Log.Note -> unit) (file: Result<SideFile<'a>, string>) : 'a list =
    match file with
    | Error error ->
        report (Log.fault error)
        []
    | Ok file ->
        file.Torn |> Option.iter (Log.fault >> report)
        file.SteppedOver |> List.iter (Log.fault >> report)
        file.Read

/// The file's lines that do not read. A file that cannot be read just now counts as none.
let private unread (file: Result<SideFile<'a>, string>) = file |> Result.map _.Unread |> Result.defaultValue []

/// A side file that only adds to its pages (pictures, audio, chronicle): the lines that read as 'a. Everything left out is
/// told to `report`; a line that does not read stays on disk (a tear-out keeps it, forgetFrom). A picture or a chronicle
/// entry never costs the story.
let private recordedReporting (report: Log.Note -> unit) (file: Result<SideFile<'a>, string>) =
    let lines = readable report file

    unread file
    |> List.iter (fun line -> report (Log.because $"left out {line.Place}, kept on disk" line.Why))

    lines

let private readPageLines root id =
    tryReadText (pagesPath root id)
    |> Option.map splitLines
    |> Result.requireSome "pages.jsonl cannot be read"

/// Remove a story that never got its opening page (its opening or fork failed in this process). A story with a whole
/// page is never removed here (an Error): a page shown is never thrown away (#241), but by the reader's own `delete`.
/// The delete is tried again for about a second while another handle holds a file in the folder (#240).
let discard root (id: string) : Result<unit, string> =
    let storyFolder = folder root id

    if not (Directory.Exists storyFolder) then
        Ok()
    else
        let pagesFile = pagesPath root id

        let pages =
            if File.Exists pagesFile then tryReadText pagesFile |> Option.map (splitLines >> fst) else Some []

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

/// The folder of a story that `delete` has taken off the shelf and not yet removed: its id, ".deleted", a number if that is
/// taken. A dot is in no story id.
let private isDeleted (name: string) =
    match name.Split '.' with
    | [| id; "deleted" |] -> isStoryId id
    | [| id; "deleted"; number |] -> isStoryId id && number <> "" && Seq.forall Char.IsAsciiDigit number
    | _ -> false

let private isLink (path: string) =
    File.GetAttributes path &&& FileAttributes.ReparsePoint = FileAttributes.ReparsePoint

/// Remove a folder and all in it, or say why not. A link inside goes as a link: what it points to stays.
let private remove (path: string) =
    try
        retrying isMoveRefused writeWaits (fun () -> Directory.Delete(path, true))
        Ok()
    with error ->
        Error error.Message

/// Delete a story with everything in its folder, because the reader asked. The caller sees to it that nothing is writing
/// it. The folder is first renamed to a name that the shelf leaves out, so no half of a story is ever on the shelf: an
/// Error and nothing has changed, or Ok. Ok Some: why files are still there; `finishDeletes` takes them. Only a folder
/// directly in the stories root, with a story.json, that is not a link.
let delete (StoriesRoot root as stories) (id: string) : Result<string option, string> =
    result {
        do! requireStory stories id
        let storyFolder = Path.GetFullPath(folder stories id)

        do!
            (Path.GetDirectoryName storyFolder |> Option.ofObj) =
                Some(Path.TrimEndingDirectorySeparator(Path.GetFullPath root))
            |> Result.requireTrue "no such story"

        do!
            isLink storyFolder
            |> Result.requireFalse "this story's folder is a link to another place, so it is kept"

        let gone =
            Seq.initInfinite (fun more ->
                if more = 0 then $"{storyFolder}.deleted" else $"{storyFolder}.deleted.{more + 1}")
            |> Seq.find (Path.Exists >> not)

        do!
            try
                retrying (fun error -> error :? IOException || isMoveRefused error) writeWaits (fun () ->
                    Directory.Move(storyFolder, gone))

                Ok()
            with _ ->
                Error "a file of this story is open in another program, so nothing was deleted"

        return
            match remove gone with
            | Ok() -> None
            | Error error -> Some error
    }

/// Remove what an earlier `delete` could not (at start-up): why each folder is still there, or none.
let finishDeletes (StoriesRoot root) : string list =
    if not (Directory.Exists root) then
        []
    else
        [ for path in Directory.GetDirectories root do
              if isDeleted (Path.GetFileName path |> string) && not (isLink path) then
                  match remove path with
                  | Ok() -> ()
                  | Error error -> error ]

let private newline = byte '\n'

/// The name that what a damaged story had at `path` is kept under (#599): the time, and a number if another copy of that millisecond has it (#627).
let damagedName (now: DateTime) (path: string) =
    let stamp = now.ToString "yyyyMMdd-HHmmss-fff"
    let name = $"{path}.damaged-{stamp}"

    Seq.initInfinite (fun more -> if more = 0 then name else $"{name}-{more + 1}")
    |> Seq.find (File.Exists >> not)

/// Keep a copy of the damaged file at `path` beside it, flushed to disk, before what does not read is cut off it (#599).
/// `source`: the file, open. Throws on failure, so that nothing is cut off without one.
let private keepDamaged (path: string) (source: FileStream) =
    source.Seek(0L, SeekOrigin.Begin) |> ignore

    use copy = new FileStream(damagedName DateTime.UtcNow path, FileMode.CreateNew, FileAccess.Write)

    source.CopyTo copy
    copy.Flush true

/// Whether a file of the story was damaged once and mended since: a copy of it is kept (keepDamaged).
let hasCopies root (id: string) = Directory.EnumerateFiles(folder root id, "*.damaged-*") |> Seq.isEmpty |> not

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
/// unended one that is not whole) is cut off first (a copy of the file is kept, keepDamaged), and an unended last line that is whole gets its newline, so
/// the file holds exactly the lines its reader read, then this one. While another handle shuts the open out (a reader
/// that shares only reading, #141), it is tried again for about a second before the line is given up. Throws on
/// failure (callers wrap it in tryRead).
let private appendLine (line: string) (path: string) =
    retrying isSharing writeWaits (fun () ->
        use stream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read)

        let before =
            match unendedLine stream with
            | None -> ""
            | Some(_, last) when isWhole last -> "\n"
            | Some(start, _) ->
                keepDamaged path stream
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

/// replaceLines, with a copy of the file kept first if something in it that does not read goes with the rewrite.
let private replaceDamaged (isLosing: bool) (lines: string seq) (path: string) =
    if isLosing then
        use source =
            new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite ||| FileShare.Delete)

        keepDamaged path source

    replaceLines lines path

/// The side files whose lines are recorded against a page.
let private sideFiles root id : string list =
    [ picturesPath root id
      voicesPath root id
      asidesPath root id
      counterPath root id
      chroniclePath root id
      notebookPath root id ]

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
/// next append would cut it off. `torn`: the page the reader tore out. A copy of the file is kept before the lines of any other
/// go: that page was damaged (#599). Why each file was not done (no path), or none.
let private forgetFrom root id (first: int) (torn: int option) : Unforgotten list =
    sideFiles root id
    |> List.choose (fun path ->
        let name = Path.GetFileName path

        if not (File.Exists path) then
            None
        else
            match tryReadText path with
            | None -> Some(Unread $"{name} cannot be read")
            | Some text ->
                let lines, cut = splitLines text

                let kept =
                    lines |> List.filter (fun line -> numberOf line |> Option.forall (fun number -> number < first))

                let isOfAnother (line: string) =
                    numberOf line |> Option.exists (fun number -> number >= first && Some number <> torn)

                let isLosing = cut.IsSome || lines |> List.exists isOfAnother

                if kept.Length = lines.Length then
                    None
                else
                    match tryRead (replaceDamaged isLosing kept) path with
                    | Some() -> None
                    | None -> Some(NotRewritten $"{name} could not be rewritten"))

/// The lines that do not read in the side files that hold events of the world: asides (#120), the plot step's (#30, #211)
/// and deals (#328). Leaving one out changes the world, so `load` reports each loudly. The story goes on without it (a story must
/// always open; until 31 December none was played on after a line of another build's, #240), and the reader is told of a damaged
/// one (#599).
let private unreadWorldLines
    (asides: Result<SideFile<AsideLine>, string>)
    (notebooks: Result<SideFile<NotebookLine>, string>)
    (deals: Result<SideFile<CounterLine>, string>)
    =
    unread asides @ unread notebooks @ unread deals

/// Record one line of a side file of a stored story: appendLine, one write flushed to disk. The caller holds the story's
/// pen, so no page is written or torn out meanwhile. `failure` is the error's text; it names no path.
let private appendRecord<'T>
    (pathOf: StoriesRoot -> string -> string)
    (root: StoriesRoot)
    (id: string)
    (record: 'T)
    (failure: string)
    =
    result {
        do! requireStory root id

        return! tryRead (appendLine (Json.serialize record)) (pathOf root id) |> Result.requireSome failure
    }

/// Each page with the lines recorded against it put on it, oldest first; a line with no page is ignored.
let private putOn (lines: 'line list) (number: 'line -> int) (put: 'line list -> Page -> Page) (pages: Page list) =
    let byPage = lines |> List.groupBy number |> Map.ofList

    pages
    |> List.map (fun page ->
        match byPage.TryFind page.Number with
        | Some lines -> put lines page
        | None -> page)

/// Write `page` at the end of the log (appendLine; a torn last line, see splitLines, is cut off first), so the log
/// holds exactly the pages `load` read, then this one.
let private appendPage (page: Page) (path: string) = appendLine (Json.serialize page) path

/// Add a page to a story. Side-file lines recorded against its number or later belong to a torn-out page (a tear-out
/// that crashed or failed after rewriting pages.jsonl): they are forgotten first, so the page never takes them, and it
/// is not stored while one is known and cannot be (#240). A side file that cannot be read just now (a lock, a scan) is
/// told to `log` and does not cost the turn. Errors name no path (they reach the browser in the turn's Failed event).
let appendWith (log: Log.Note -> unit) root (id: string) (page: Page) =
    result {
        do! requireStory root id

        let unforgotten = forgetFrom root id page.Number None

        unforgotten
        |> List.iter (fun reason -> log (Log.fault $"story '{id}': before page {page.Number}, {reason.Text}"))

        do!
            unforgotten
            |> List.exists _.IsNotRewritten
            |> not
            |> Result.requireTrue "the page could not be stored (a torn-out page's lines could not be forgotten)"

        do! tryRead (appendPage page) (pagesPath root id) |> Result.requireSome "the page could not be stored"

        // A picture or a reading that has the number already is a lost page's (#599): its own would be written over it.
        for relative in picturePath page.Number :: voicePaths page.Number do
            let path = Path.Combine(folder root id, relative)

            if
                File.Exists path
                && (tryRead (fun path -> File.Move(path, damagedName DateTime.UtcNow path)) path).IsNone
            then
                log (Log.fault $"story '{id}': the lost page's {relative} could not be kept")
    }

/// Add a page to a story (`appendWith`), logging to stderr.
let append root (id: string) (page: Page) = appendWith (Log.write "Store") root id page

/// Record a stored page's picture. A later line for the page replaces it. A page with none keeps its own Image (pages
/// stored with their picture, before pictures.jsonl).
let appendPicture root (id: string) (picture: Picture) =
    appendRecord picturesPath root id picture "the picture could not be recorded"

/// Record a stored page's audio (its file already written whole).
let appendVoice root (id: string) (voice: Voice) =
    appendRecord voicesPath root id voice "the page's audio could not be recorded"

/// Record an aside on page `number` (#120). Its events fold last of that page's (Evolve.pageEvents).
let appendAside root (id: string) (number: int) (aside: Aside) =
    appendRecord asidesPath root id { Number = number; Aside = aside } "the answer could not be recorded"

/// Record what came of an offer at a counter while page `number` was the latest (#328). Its events fold last
/// (Evolve.pageEvents).
let appendCounter root (id: string) (number: int) (entry: CounterEntry) =
    appendRecord counterPath root id { Number = number; Entry = entry } "the deal could not be recorded"

/// Record the chronicle entry written after page `number` (#29).
let appendChronicle root (id: string) (number: int) (chronicle: Chronicle) =
    appendRecord
        chroniclePath
        root
        id
        { Number = number
          Chronicle = chronicle }
        "the chronicle could not be recorded"

/// Record the plot step after page `number`: the DM's notebook as it left it (#30) and the story arc's events of the step
/// (#211, docs/design/story-arc.md §9). They fold after the page's events, the notebook last (Evolve.pageEvents), so a
/// torn-out page takes them with it.
let appendPlot root (id: string) (number: int) (notebook: DmNotebook) (arc: Event list) =
    appendRecord
        notebookPath
        root
        id
        { Number = number
          Notebook = notebook
          Arc = (if arc.IsEmpty then None else Some arc) }
        "the notebook could not be recorded"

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

/// Record a span of a page's run (#212). The file is append-only: tear-out and fork leave it alone (the DM screen keeps
/// each page's latest run).
let appendCall root (id: string) (line: CallLine) = appendRecord callsPath root id line "a call could not be recorded"

/// The calls.jsonl lines that read as calls, in order. No file: none.
let recordedCalls root (id: string) = readSide<CallLine>(callsPath root id) |> readable ignore

// What a reader is told of a file that does not read: the first line. The parser's words after it are for the log.

let private unreadHeader (error: string) =
    $"the story cannot be opened: its title page is damaged. Its pages are still in its folder.\nstory.json: {error}"

/// What the DM reads of a page that is lost, as what happened on it.
let private lostBeat = "(This page is damaged. What happened on it is not known.)"

/// Stands where a page was that no longer reads (#599), so that the pages after it stay the pages they are.
let private lostPage (number: int) : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = lostBeat
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Cast = None
      Setting = None
      Interpreted = None
      Counter = None }

let isLost (page: Page) = page.Beat = lostBeat

/// The pages by their own numbers, with a lost page wherever one is missing.
let private placed (pages: Page list) =
    pages
    |> List.mapFold
        (fun next page ->
            [ for number in next .. page.Number - 1 do
                  lostPage number
              page ],
            max next (page.Number + 1))
        0
    |> fst
    |> List.concat

/// What the reader is told of damage to the pages. `isCut`: something that does not read comes after the last whole page.
let private lostWords (pages: Page list) (isCut: bool) =
    [ for page in pages |> List.filter isLost do
          if page.Number = 0 then
              "The opening page was damaged on the disk, and the heroes and their world went with it. The book can be read, but not played on."
          else
              $"Page {page.Number} was damaged on the disk and is lost. The pages after it are here and the story goes on, but what the heroes gained, lost or met on it may be missing."
      if isCut then
          let last = (List.last pages).Number
          $"What came after page {last} was cut short or damaged, and is lost. The story goes on from page {last}." ]

/// A side file with a damaged line, the last one cut short or not.
let private hasDamage (file: Result<SideFile<'a>, string>) =
    file |> Result.exists (fun file -> file.Torn.IsSome || file.Unread |> List.exists _.Damaged)

/// What the reader is told of the side files with a damaged line. The story goes on without it.
let private lostRecords pictures voices asides deals chronicles notebooks =
    [ pictures,
      "The record of a picture was damaged: its page has an empty plate, and Draw this picture, on the plate, draws one again."
      voices, "The record of a page read aloud was damaged: Read aloud makes it again."
      asides, "An answer that the DM gave at the table was damaged and is lost."
      deals, "A deal at a trader's counter was damaged and is lost: gold and goods are as they were before it."
      chronicles, "An entry of the Journal's account was damaged and is lost."
      notebooks, "The storyteller's notes after a page were damaged and are lost. The story goes on without them." ]
    |> List.filter fst
    |> List.map snd

/// The story, and what the reader is told of what is missing from it (#599). A torn last line of pages.jsonl (half a page from a
/// write cut short; see splitLines) is left out and told to `report`; the next append or tear-out cuts it off. A damaged line
/// (isJson) among the pages costs its own page only. Of a line of another build's, all that this one knows is read (readLines).
let loadTold (report: Log.Note -> unit) root (id: string) : Result<Story * string list, string> =
    result {
        do! requireStory root id
        let! headerText = tryReadText (headerPath root id) |> Result.requireSome "story.json cannot be read"
        let! header = readHeader headerText |> Result.mapError unreadHeader

        do!
            header.LogVersion <= currentLogVersion
            |> Result.requireTrue $"log version {header.LogVersion} is newer than this build"

        let! lines, torn = readPageLines root id

        torn
        |> Option.iter (fun line ->
            report (
                Log.fault
                    $"story '{id}': left out a torn last line of pages.jsonl ({line.Length} characters; a page write was cut short)"
            ))

        let read =
            List.zip lines (readLines<Page> lines)
            |> List.mapi (fun index (line, read) ->
                let place = $"story '{id}': pages.jsonl line {index + 1}"

                match read with
                | Ok(page, []) -> Some page
                | Ok(page, over) ->
                    report (Log.fault (steppedOver place over))
                    Some page
                | Error why when isJson line ->
                    report (Log.because $"{place} does not read, not even its words: the page is lost" why)
                    numberOf line |> Option.map lostPage
                | Error _ -> None)

        let pages = read |> List.choose (fun page -> page) |> placed

        do!
            (read.IsEmpty || not pages.IsEmpty)
            |> Result.requireTrue
                "the story cannot be opened: none of its pages can be read any more. Nothing was deleted."

        let isCut = torn.IsSome || (List.tryLast read = Some None)
        let lost = if pages.IsEmpty then [] else lostWords pages isCut

        let side (note: Log.Note) =
            report
                { note with
                    What = $"story '{id}': {note.What}" }

        let asides = readSide<AsideLine>(asidesPath root id)
        let notebooks = readSide<NotebookLine>(notebookPath root id)
        let deals = readSide<CounterLine>(counterPath root id)

        // A line of the world that does not read is reported loudly: the story opens (to read, tear out or fork) with
        // the world read without it.
        unreadWorldLines asides notebooks deals
        |> List.iter (fun line ->
            let why = if line.Damaged then "it is damaged" else "it is of another build"
            side (Log.because $"{line.Place} does not read ({why}); the story goes on without it" line.Why))

        let pictures = readSide<Picture>(picturesPath root id)
        let voices = readSide<Voice>(voicesPath root id)
        let chronicles = readSide<ChronicleLine>(chroniclePath root id)

        // A page drawn or read again has a new line: the damaged one is told of only while a page is without.
        let lostSides (told: Page list) =
            let isWithout (part: Page -> string option) =
                told |> List.exists (fun page -> not (isLost page) && (part page).IsNone)

            lostRecords
                (hasDamage pictures && isWithout _.Image)
                (hasDamage voices && isWithout _.Audio)
                (hasDamage asides)
                (hasDamage deals)
                (hasDamage chronicles)
                (hasDamage notebooks)

        let asides = readable side asides
        let deals = readable side deals
        let notebooks = readable side notebooks
        let pictures = recordedReporting side pictures
        let voices = recordedReporting side voices
        let chronicles = recordedReporting side chronicles

        let chronicled (lines: ChronicleLine list) (page: Page) =
            { page with
                Chronicle = Some (List.last lines).Chronicle }

        let plotted (lines: NotebookLine list) (page: Page) =
            let latest = List.last lines

            { page with
                Plotted = Some latest.Notebook
                Arced = latest.Arc }

        let told =
            pages
            |> putOn pictures _.Number (List.last >> withPicture)
            |> putOn voices _.Number (List.last >> withVoice)
            |> putOn asides _.Number (fun lines page ->
                { page with
                    Asides = Some(lines |> List.map _.Aside) })
            |> putOn deals _.Number (fun lines page ->
                { page with
                    Counter = Some(lines |> List.map _.Entry) })
            |> putOn chronicles _.Number chronicled
            |> putOn notebooks _.Number plotted
            |> LostPages.fill isLost

        return { Header = header; Pages = told }, lost @ lostSides told
    }

/// The story (loadTold).
let loadWith (report: Log.Note -> unit) root (id: string) : Result<Story, string> =
    loadTold report root id |> Result.map fst

/// Whether a line of the story holds something that this build does not know: whose the pictures and portraits are is then not known.
let hasUnknown root (id: string) =
    let isUnknown (read: Result<'a * string list, string> list) =
        read
        |> List.exists (function
            | Ok(_, over) -> not over.IsEmpty
            | Error _ -> true)

    let isIn (read: string list -> Result<'a * string list, string> list) (path: string) =
        File.Exists path && tryReadText path |> Option.forall (splitLines >> fst >> read >> isUnknown)

    isIn readLines<Page> (pagesPath root id)
    || isIn readLines<AsideLine> (asidesPath root id)
    || isIn readLines<NotebookLine> (notebookPath root id)
    || isIn readLines<CounterLine> (counterPath root id)
    || isIn readLines<Picture> (picturesPath root id)
    || isIn readLines<Voice> (voicesPath root id)

/// The story (loadWith), a torn last line reported on stderr.
let load root (id: string) = loadWith (Log.write "Store") root id

/// A story on the shelves that cannot be: its folder, and why.
type UnreadStory = { Folder: string; Reason: string }

let private storyFolders (root: string) =
    if Directory.Exists root then
        Directory.GetDirectories root |> Array.filter (Path.GetFileName >> string >> isDeleted >> not)
    else
        [||]

/// Whether the story in this folder has a page: Error says why one that had cannot show any. Ok false: no story, or one
/// whose opening was interrupted, of which nobody needs to hear.
let private hasPages (folder: string) : Result<bool, string> =
    let inFolder (name: string) = Path.Combine(folder, name)

    match tryReadText (inFolder "pages.jsonl") with
    | Some text when fst (splitLines text) |> List.exists isJson -> Ok true
    | None when File.Exists(inFolder "pages.jsonl") -> Error "its pages cannot be read"
    // NULs are what a crash of the machine leaves; a picture or a reading is of a page that was there.
    | text when
        text |> Option.exists _.Contains('\000')
        || [ "pictures.jsonl"; "voice.jsonl" ] |> List.exists (inFolder >> File.Exists)
        ->
        Error "none of its pages can be read any more"
    | _ -> Ok false

let private headerIn (folder: string) =
    tryReadText (Path.Combine(folder, "story.json"))
    |> Result.requireSome "its title page is missing or cannot be read (its pages are still in its folder)"
    |> Result.bind (
        readHeader
        >> Result.mapError (fun _ -> "its title page is damaged (its pages are still in its folder)")
    )

/// The stories that `list` must leave out because their header or their pages do not read (#594): said on the library page,
/// so that a story never disappears without a word.
let unlisted (StoriesRoot root) : UnreadStory list =
    [ for folder in storyFolders root do
          match
              hasPages folder
              |> Result.bind (fun has -> if has then headerIn folder |> Result.map ignore else Ok())
          with
          | Ok() -> ()
          | Error reason ->
              { Folder = Path.GetFileName folder |> string
                Reason = reason } ]

/// Every readable story header of a story with at least one whole page, newest first. A story with no pages (its
/// opening was interrupted, e.g. the server stopped mid-opening) cannot be shown or played, so it is left out; its
/// folder stays on disk (only `discard`, for an opening that failed in this process, and `delete` remove a story).
let list (StoriesRoot root) =
    storyFolders root
    |> Array.filter (fun folder -> hasPages folder = Ok true)
    |> Array.choose (headerIn >> Result.toOption)
    |> Array.sortByDescending _.Created
    |> Array.toList

/// Tear out the last page (never the opening page). Its assets stay on disk. pages.jsonl is rewritten first, in one
/// move: if that fails nothing has changed (an Error). Then the torn page's lines go from every side file (forgetFrom):
/// its picture, audio, asides (#120), deals (#328), chronicle entry (#29), and the notebook and story-arc events the plot step wrote
/// after it (#30, #211). A crash or failure between the two leaves only lines with no page, which `load` leaves out and
/// `append` forgets before a page is stored under that number again, so no page ever takes another page's lines, and
/// no kept page loses its own (#240). Only a story with a story.json: never a folder of something else. Errors name no
/// path; `log` hears a side file that could not be rewritten.
let tearOutWith (log: Log.Note -> unit) root (id: string) =
    result {
        do! requireStory root id
        // A torn last line is not a page: it is never what is torn out, and the rewrite drops it.
        let! lines, cut = readPageLines root id
        // A damaged line has no number (#599). It stays where it is, unless it comes after the page.
        let whole =
            lines
            |> List.indexed
            |> List.choose (fun (index, line) -> numberOf line |> Option.map (fun _ -> index))

        do! whole.Length > 1 |> Result.requireTrue "the opening page cannot be torn out"
        let last = List.last whole
        let kept = List.take last lines
        let torn = 1 + (kept |> List.choose numberOf |> List.last)
        let isLosing = cut.IsSome || last < lines.Length - 1

        do!
            tryRead (replaceDamaged isLosing kept) (pagesPath root id)
            |> Result.requireSome "the page could not be torn out"

        forgetFrom root id torn (numberOf lines[last])
        |> List.iter (fun failure ->
            log (
                Log.fault
                    $"story '{id}': after tearing out page {torn}, {failure.Text} (its lines are forgotten before the next page)"
            ))
    }

/// Tear out the last page (`tearOutWith`), logging to stderr.
let tearOut root (id: string) = tearOutWith (Log.write "Store") root id


let newStoryId (title: string) (now: DateTimeOffset) =
    // Cut so the id stays well inside maxIdLength (isStoryId).
    let slug = (Slug.ofName title |> fun full -> full.Substring(0, min 60 full.Length)).TrimEnd '-'
    let stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss")
    $"""{stamp}-{(if slug = "" then "story" else slug)}"""

/// The title a fork is given: the parent's, another telling.
let private forkTitle (parentTitle: string) = $"{parentTitle}, another telling"

/// The opening pages of the books begun after the story `id` (#223); a fork of one is the same book.
let sequels root (id: string) : Page list =
    list root
    |> List.filter (fun header -> header.Parent.IsNone && header.Follows |> Option.exists (fun link -> link.Story = id))
    |> List.choose (fun header -> load root header.Id |> Result.toOption)
    |> List.choose (fun story -> List.tryHead story.Pages)

/// The first page of a story as it was written; None when it does not read.
let private openingPage root (id: string) =
    readPageLines root id
    |> Result.toOption
    |> Option.bind (fst >> List.tryHead)
    |> Option.bind (fun line -> readLines<Page> [ line ] |> List.head |> Result.toOption |> Option.map fst)

let private worldTitle (page: Page) =
    page.Events
    |> List.tryPick (fun event ->
        match event with
        | StoryBegan(bible, _) -> Some bible.Title
        | _ -> None)

/// The titles of the worlds that the saved stories are told in, the newest story first.
let worldTitles root = list root |> List.choose (fun header -> openingPage root header.Id |> Option.bind worldTitle)

/// The stories told in the world of this title (#482), for a new one there. The world's own title counts, not the story's,
/// which a later book has its own of; a fork is the same story.
let told root (title: string) : Sequel.Told =
    let sameWorld (page: Page) = worldTitle page |> Option.exists (fun other -> Slug.ofName other = Slug.ofName title)

    list root
    |> List.filter _.Parent.IsNone
    |> List.choose (fun header ->
        openingPage root header.Id
        |> Option.filter sameWorld
        |> Option.map (fun page -> page, (fun () -> load root header.Id |> Result.toOption |> Option.bind _.World.Arc)))
    |> Sequel.told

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

        // The lines up to the page's own: a page that is lost has none, and the telling goes on from the one before it (#599).
        let! last =
            lines
            |> List.tryFindIndexBack (fun line -> numberOf line |> Option.exists (fun number -> number <= page))
            |> Option.filter (fun _ -> page >= 0 && page < parent.Pages.Length)
            |> Result.requireSome $"the story has no page {page}"

        let kept = parent.Pages |> List.filter (fun storyPage -> storyPage.Number <= page)
        // Every look's portrait up to the page (#44).
        let characters = Portraits.allPaths kept

        let files =
            // The cover (#38, Illustrate.coverPath) shows the opening, which a fork keeps; it carries no lettering.
            // The pages' pictures and audio are the recorded ones (load).
            (kept |> List.choose _.Image)
            @ (kept |> List.choose _.Audio)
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
                    |> List.iter (fun (parentPath, childPath) ->
                        let lines =
                            if File.Exists parentPath then
                                splitLines (readShared parentPath)
                                |> fst
                                |> List.filter (fun line ->
                                    numberOf line |> Option.forall (fun number -> number <= page))
                            else
                                []

                        replaceLines lines childPath)

                    replaceLines (List.take (last + 1) lines) (pagesPath root header.Id))
                ""

        match written with
        | Some() -> return header
        | None ->
            // A fork has no page until its pages.jsonl is moved in last, so discard never refuses it.
            discard root header.Id |> ignore
            return! Error "the other telling could not be written"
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
let carryPeople (log: Log.Note -> unit) root (earlier: Story) (sequel: StoryHeader) (setup: Event list) =
    let made =
        setup
        |> List.choose (fun event ->
            match event with
            | CharacterCreated character -> Some(character.Id, Portraits.looks character)
            | _ -> None)

    let looks = Portraits.looksOf earlier.Pages

    let copy (from: string) (toward: string) (what: string) =
        if (tryRead (copyAs (folder root earlier.Header.Id) (folder root sequel.Id) from) toward).IsNone then
            log (Log.fault $"story '{sequel.Id}': {what} could not be copied")

    for id, carried in made do
        let theirs = looks.TryFind id |> Option.defaultValue []

        match Portraits.pathOf id theirs carried with
        | None -> ()
        | Some path -> copy path (Portraits.original id) $"the portrait of {Id.character id}"

    for clip in Clips.carried earlier.Pages setup do
        copy clip clip $"the voice {clip}"
