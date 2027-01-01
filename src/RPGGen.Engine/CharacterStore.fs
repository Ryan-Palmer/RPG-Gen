/// The character library on disk (#330, docs/design/character-library.md): characters/<name>.json, one for each
/// character, and characters/<name>.png, their portrait. The player may write or drop in files by hand, so any file name
/// will do, and one that does not read is reported and left alone.
module RPGGen.Engine.CharacterStore

open System
open System.Collections.Concurrent
open System.IO
open System.Text
open System.Text.Encodings.Web
open System.Text.Json
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Core.CharacterLibrary

/// The folder of the library's files.
type LibraryRoot = LibraryRoot of string

/// A character in the library, by their file's name without its ending.
type Kept =
    { Id: string
      Character: LibraryCharacter }

/// A file that is no character, and why.
type Unread = { File: string; Reason: string }

/// The files are for hand editing too: indented, with apostrophes and accents as they are.
let private readable =
    JsonSerializerOptions(Json.options, WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

let private bytesOf (character: LibraryCharacter) = JsonSerializer.SerializeToUtf8Bytes(character, readable)

/// What `work` gives, or `failure` when the disk refuses. The exception, which names the path, goes no further.
let private onDisk (failure: string) (work: unit -> 'a) : Result<'a, string> =
    try
        Ok(work ())
    with _ ->
        Error failure

let private idOf (path: string) = Path.GetFileNameWithoutExtension path

let private read (path: string) : Result<LibraryCharacter, string> =
    onDisk "it cannot be read just now" (fun () -> File.ReadAllBytes path)
    |> Result.bind (CharacterFile.textOf >> CharacterFile.read)

let private files (LibraryRoot root) =
    if Directory.Exists root then
        Directory.GetFiles(root, "*.json") |> Array.sort |> Array.toList
    else
        []

/// What each file said, and what the rules refuse in it, until the file changes: with 1,500 of them the rules take seconds (#635).
/// A measured hot path, shared by every request (the CLAUDE.md exception).
let private known =
    ConcurrentDictionary<string, (DateTime * int64) * Result<LibraryCharacter * string list, string>>()

let private readOnce (path: string) : Result<LibraryCharacter * string list, string> =
    let file = FileInfo path
    let stamp = if file.Exists then file.LastWriteTimeUtc, file.Length else DateTime.MinValue, 0L

    match known.TryGetValue path with
    | true, (before, said) when before = stamp -> said
    | _ ->
        let said = read path |> Result.map (fun character -> character, faults character)

        // One that could not be read may only be open elsewhere: it is read again.
        if said.IsOk then
            known[path] <- (stamp, said)

        said

/// Everyone in the library by file name, each with what the rules refuse, and the files that are no character.
let listed (root: LibraryRoot) : (Kept * string list) list * Unread list =
    files root
    |> List.toArray
    |> Array.Parallel.map (fun path -> path, readOnce path)
    |> Array.toList
    |> List.partitionWith (fun (path, said) ->
        match said with
        | Ok(character, faults) ->
            Choice1Of2(
                { Id = idOf path
                  Character = character },
                faults
            )
        | Error reason ->
            Choice2Of2
                { File = idOf path + ".json"
                  Reason = reason })

/// `listed` without what the rules refuse.
let list (root: LibraryRoot) : Kept list * Unread list =
    let people, unread = listed root
    List.map fst people, unread

let private noSuch = "no such character in the library"

/// The file of `id`: one that is in the folder, so an id from a URL never becomes a path.
let private fileOf (root: LibraryRoot) (id: string) =
    files root |> List.tryFind (fun path -> idOf path = id) |> Result.requireSome noSuch

let private pictureOf (LibraryRoot root) (id: string) = Path.Combine(root, id + ".png")

/// The character `id`, or why not.
let load (root: LibraryRoot) (id: string) : Result<Kept, string> =
    fileOf root id
    |> Result.bind read
    |> Result.map (fun character -> { Id = id; Character = character })

/// The portrait of a character who still looks as it shows them, relative to the folder.
let portrait (root: LibraryRoot) (kept: Kept) : string option =
    kept.Character.Portrait
    |> Option.filter (fun drawn ->
        still (kept.Character.Hero.Looks.Trim()) kept.Character.Hero.Pronouns drawn
        && Store.isWholePng (pictureOf root kept.Id))
    |> Option.map (fun _ -> kept.Id + ".png")

/// The portraits of these, by id.
let portraits (root: LibraryRoot) (ids: string list) : Map<string, string> =
    let wanted = Set.ofList ids

    files root
    |> List.filter (idOf >> wanted.Contains)
    |> List.choose (fun path ->
        read path
        |> Option.ofResult
        |> Option.bind (fun character ->
            portrait
                root
                { Id = idOf path
                  Character = character })
        |> Option.map (fun picture -> idOf path, picture))
    |> Map.ofList

/// The voices a reader chose on the form (#656), beside the card: one of the two at most.
let private keptVoice (LibraryRoot folder) (id: string) = Path.Combine(folder, $"{id}.voice-kept.wav")

let private recordedVoice (LibraryRoot folder) (id: string) = Path.Combine(folder, $"{id}.voice-recorded.wav")

/// What a recording says (`Clips.script` as it was then).
let private recordedWords (root: LibraryRoot) (id: string) = Clips.wordsFile (recordedVoice root id)

/// What the clip at `path` says: the words beside it, or those of every designed clip (and of the first recordings).
let wordsIn (path: string) : string =
    let file = Clips.wordsFile path
    if File.Exists file then File.ReadAllText file else Clips.words

/// A reader's own recording before a made one.
let private chosenVoice (root: LibraryRoot) (id: string) =
    [ recordedVoice root id; keptVoice root id ] |> List.tryFind File.Exists

/// How the card says they sound.
let private wordsOf (character: LibraryCharacter) =
    character.Voice |> Option.map Text.oneLine |> Option.filter ((<>) "")

/// Keep a new character, with the picture at `picture` as their portrait: their id. Never over an existing file, a
/// picture with no character beside it included. A failed write leaves nothing behind.
let private add (root: LibraryRoot) (character: LibraryCharacter) (picture: string option) : Result<string, string> =
    let (LibraryRoot folder) = root
    let fileFor (id: string) = Path.Combine(folder, id + ".json")

    let slug =
        match Slug.ofName character.Hero.Name with
        | "" -> "character"
        | slug -> slug

    /// The new file for `id`, open and empty; None when the name is taken.
    let claim (id: string) =
        // "sketch", "faces" and "voices" are routes of the library, which a character of that id could not be saved past.
        if
            id = "sketch"
            || id = "faces"
            || id = "voices"
            || File.Exists(pictureOf root id)
            || (chosenVoice root id).IsSome
        then
            None
        else
            try
                Some(id, new FileStream(fileFor id, FileMode.CreateNew, FileAccess.Write))
            with :? IOException when File.Exists(fileFor id) ->
                None

    let write (id: string, file: FileStream) =
        try
            using file _.Write(System.ReadOnlySpan(bytesOf character))

            picture
            |> Option.filter Store.isWholePng
            |> Option.iter (File.ReadAllBytes >> Store.writeWhole (pictureOf root id))

            id
        with _ ->
            File.Delete(fileFor id)
            reraise ()

    onDisk "the character could not be written" (fun () ->
        Directory.CreateDirectory folder |> ignore

        slug :: [ for number in 2..999 -> $"{slug}-{number}" ] |> List.tryPick claim |> Option.map write)
    |> Result.bind (Result.requireSome "too many characters have this name")

/// Keep a character made on the library page.
let create (root: LibraryRoot) (character: LibraryCharacter) = add root { character with Portrait = None } None

/// A change that reads a file before it writes it: one at a time, or a portrait that is done just then would bring back what the
/// form has changed.
let private changing = obj ()

/// Write a character over their own file, whole: anything in it that is not a character's is not kept. The portrait's record is the file's own; it shows again if the look comes back.
let save (root: LibraryRoot) (id: string) (character: LibraryCharacter) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! path = fileOf root id
            let! before = load root id

            do!
                onDisk "the character could not be written" (fun () ->
                    Store.writeWhole
                        path
                        (bytesOf
                            { character with
                                Portrait = before.Character.Portrait
                                From = before.Character.From }))
        }

/// A second character like this one, named as a copy: their id.
let copy (root: LibraryRoot) (id: string) : Result<string, string> =
    result {
        let! { Character = character } = load root id
        let ending = " (copy)"
        let name = character.Hero.Name.Trim()
        let name = name.Substring(0, min name.Length (Creation.maxName - ending.Length)).TrimEnd() + ending

        let! made =
            add
                root
                { character with
                    Hero = { character.Hero with Name = name } }
                (Some(pictureOf root id))

        // A failure costs only the voice.
        for voiceOf in [ keptVoice; recordedWords; recordedVoice ] do
            if File.Exists(voiceOf root id) then
                onDisk "the voice could not be copied" (fun () -> File.Copy(voiceOf root id, voiceOf root made, true))
                |> ignore

        return made
    }

/// Every voice made for a character (`voice`), of their words as they are or as they were.
let private voicesOf (LibraryRoot root) (id: string) = Directory.GetFiles(root, $"{id}.voice-*.wav")

/// Take a character out of the library, with their portrait and their voice.
let delete (root: LibraryRoot) (id: string) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! path = fileOf root id

            do!
                onDisk "the character could not be deleted" (fun () ->
                    File.Delete path
                    File.Delete(pictureOf root id)

                    for clip in voicesOf root id do
                        File.Delete clip

                    File.Delete(recordedWords root id))
        }

/// The file of a voice designed from `description`: other words are another file.
let private madeName (id: string) (description: string) = $"{id}.voice-{Portraits.hashOf description}.wav"

/// The voice of somebody in a story whose name is on a card with a voice (#654): the file of their clip, made or not, and
/// what it is designed from; nothing for one that a reader chose (#656). Kept beside the card, for every story.
let voice (root: LibraryRoot) (person: Character) : (string * string option) option =
    let (LibraryRoot folder) = root
    let name = Names.nameKey person.Name

    fst (list root)
    |> List.tryPick (fun one ->
        if Names.nameKey one.Character.Hero.Name <> name then
            None
        else
            match chosenVoice root one.Id with
            | Some path -> Some(path, None)
            | None ->
                wordsOf one.Character
                |> Option.map (fun words ->
                    let description = Clips.sounding person words
                    Path.Combine(folder, madeName one.Id description), Some description))

/// The names of the voice files there are: listed once for the whole library.
let voiceFiles (LibraryRoot folder) : Set<string> =
    if Directory.Exists folder then
        Directory.GetFiles(folder, "*.voice-*.wav") |> Array.map (Path.GetFileName >> string) |> Set.ofArray
    else
        Set.empty

/// The name, among `files`, of the voice the card has now, and whether it is the reader's own recording. `sitter` is who
/// stands for them in a story, asked only when a designed voice may be theirs.
let voiceNow (files: Set<string>) (one: Kept) (sitter: unit -> Character option) : (string * bool) option =
    let there (name: string) = Some name |> Option.filter files.Contains
    let recorded, kept = $"{one.Id}.voice-recorded.wav", $"{one.Id}.voice-kept.wav"

    match there recorded, there kept with
    | Some name, _ -> Some(name, true)
    | None, Some name -> Some(name, false)
    | None, None ->
        wordsOf one.Character
        |> Option.filter (fun _ -> files |> Seq.exists _.StartsWith($"{one.Id}.voice-"))
        |> Option.bind (fun words ->
            sitter () |> Option.bind (fun person -> there (madeName one.Id (Clips.sounding person words))))
        |> Option.map (fun name -> name, false)

/// The clip at `clip` becomes the voice of the card `id`, made or recorded; the other goes.
let keepVoice (root: LibraryRoot) (id: string) (isRecorded: bool) (clip: string) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! _ = fileOf root id

            let target, other =
                if isRecorded then
                    recordedVoice root id, keptVoice root id
                else
                    keptVoice root id, recordedVoice root id

            do!
                onDisk "the voice could not be written" (fun () ->
                    if isRecorded then
                        Store.writeWhole (Clips.wordsFile target) (Encoding.UTF8.GetBytes Clips.script)

                    Store.writeWhole target (File.ReadAllBytes clip)
                    File.Delete other)
        }

/// Take back the voice that a reader chose for the card `id`, made or recorded.
let dropVoice (root: LibraryRoot) (id: string) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! _ = fileOf root id

            do!
                onDisk "the voice could not be deleted" (fun () ->
                    File.Delete(keptVoice root id)
                    File.Delete(recordedVoice root id)
                    File.Delete(recordedWords root id))
        }

/// Those without a portrait of their look (#634), for the painter: the heroes to play, then those of the people to meet who are
/// `wanted` (#635). Left out: a picture beside a file that says nothing of it, which is a hand's own.
let faceless (root: LibraryRoot) (wanted: string -> bool) : Kept list =
    fst (list root)
    |> List.filter (fun one ->
        let isOwn () = one.Character.Portrait.IsNone && File.Exists(pictureOf root one.Id)
        (not (isToMeet one.Character) || wanted one.Id) && (portrait root one).IsNone && not (isOwn ()))
    |> List.sortBy (_.Character >> isToMeet)

/// Who stands for the painter: a character as a new story would make them. None for whoever the rules refuse.
let sitter (one: Kept) : Character option =
    let hero = one.Character.Hero
    let whole = if hasNoSheet one.Character then withSomeSheet hero else hero

    if not (faults one.Character).IsEmpty then
        None
    else
        Creation.pc
            { whole with
                Pronouns = hero.Pronouns |> Option.orElse (Some Pronouns.They) }
        |> Result.map (fun spec -> { spec with Pronouns = hero.Pronouns })
        |> Result.bind (fun spec -> Setup.newPc Evolve.empty spec (LocationId "start"))
        |> Result.defaultValue []
        |> List.tryPick (function
            | CharacterCreated character -> Some character
            | _ -> None)

/// Give a character the portrait at `picture`, painted from `drawn` while they may have been changed or deleted: then it is
/// nobody's, and nothing is written.
let giveFace (root: LibraryRoot) (id: string) (drawn: Likeness) (picture: string) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! path = fileOf root id
            let! one = load root id
            let hero = one.Character.Hero

            let isSame = Text.oneLine drawn.Look = Text.oneLine hero.Looks && drawn.Pronouns = hero.Pronouns

            do! isSame |> Result.requireTrue "they have changed since"

            do!
                onDisk "the portrait could not be written" (fun () ->
                    let bytes = File.ReadAllBytes picture

                    let text =
                        CharacterFile.withPortrait (CharacterFile.textOf (File.ReadAllBytes path)) drawn
                        |> Option.map System.Text.Encoding.UTF8.GetBytes
                        |> Option.defaultWith (fun () ->
                            bytesOf
                                { one.Character with
                                    Portrait = Some drawn })

                    // The old picture goes first: a server stopped between these leaves them without a face, to be painted again.
                    File.Delete(pictureOf root id)
                    Store.writeWhole path text
                    Store.writeWhole (pictureOf root id) bytes)
        }

/// `giveFace` with a picture that the reader has seen on the form (a sketch): not over one of this very look and pronouns,
/// nor over a picture that a hand put beside the file.
let takeFace (root: LibraryRoot) (id: string) (drawn: Likeness) (picture: string) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! one = load root id

            let isHeld =
                (portrait root one).IsSome
                && one.Character.Portrait
                   |> Option.exists (fun held ->
                       Text.oneLine held.Look = Text.oneLine drawn.Look && held.Pronouns = drawn.Pronouns)

            let isOwn = one.Character.Portrait.IsNone && File.Exists(pictureOf root id)

            if not (isHeld || isOwn) then
                do! giveFace root id drawn picture
        }

/// Keep a hero of a story as they stand there (CharacterLibrary.fromStory), with the portrait of their look: their id. One
/// who is in the library already, and the same, is kept once.
let keep (root: LibraryRoot) (stories: Store.StoriesRoot) (story: Store.Story) (who: CharacterId) =
    result {
        let world = story.World
        do! world.Party |> List.contains who |> Result.requireTrue "they are not in the party"

        let! character =
            World.tryCharacter who world
            |> Option.map (PlayersView.asKnown world story.Pages)
            |> Option.bind fromStory
            |> Result.requireSome "only someone with a class can be kept"

        let looks = Portraits.looksOf story.Pages |> Map.tryFind who |> Option.defaultValue []

        let picture =
            Portraits.pathOf who looks (character.Hero.Looks.Trim())
            |> Option.map (fun path -> Path.Combine(Store.folder stories story.Header.Id, path))
            |> Option.filter Store.isWholePng

        let character =
            { character with
                Portrait =
                    picture
                    |> Option.map (fun _ ->
                        { Look = character.Hero.Looks.Trim()
                          Pronouns = character.Hero.Pronouns
                          ArtStyle = world.Bible.ArtStyle }) }

        // By the sheet they make: one sheet can be written in the form in several ways.
        let sheet (hero: Creation.PcChoice) =
            Creation.pc
                { hero with
                    Skills = List.sort hero.Skills
                    Expertise = List.sort hero.Expertise
                    Pronouns = hero.Pronouns |> Option.orElse (Some Pronouns.They) }
            |> Result.map (fun spec -> { spec with Pronouns = hero.Pronouns })
            |> Result.mapError (fun _ -> hero)

        let same = list root |> fst |> List.filter (fun one -> sheet one.Character.Hero = sheet character.Hero)

        let hasFace (one: Kept) = one.Character.Portrait = character.Portrait && (portrait root one).IsSome

        let faceless = same |> List.tryFind (fun one -> not (File.Exists(pictureOf root one.Id)))

        return!
            match same |> List.tryFind (fun one -> picture.IsNone || hasFace one), picture, faceless with
            | Some one, _, _ -> Ok one.Id
            | None, Some drawn, Some one ->
                result {
                    let! path = fileOf root one.Id

                    do!
                        onDisk "the character could not be written" (fun () ->
                            Store.writeWhole (pictureOf root one.Id) (File.ReadAllBytes drawn)

                            Store.writeWhole
                                path
                                (bytesOf
                                    { one.Character with
                                        Portrait = character.Portrait }))

                    return one.Id
                }
            | _ -> add root character picture
    }

/// Give the characters a new story makes, and those given to its arc (#331), the portraits the library has of them: drawn
/// from the same look and pronouns, in the same art style. The others are drawn when they are needed. A copy that fails
/// costs only that picture; it is told to `log`.
let carryPortraits (log: Log.Note -> unit) (root: LibraryRoot) stories (story: string) (setup: Event list) =
    let style =
        setup
        |> List.tryPick (fun event ->
            match event with
            | StoryBegan(bible, _) -> Some bible.ArtStyle
            | _ -> None)

    let kept = fst (list root)

    let looks =
        (setup
         |> List.choose (fun event ->
             match event with
             | CharacterCreated character -> Some(character.Id, Portraits.looks character, character.Pronouns)
             | _ -> None))
        @ Portraits.given setup

    for id, look, pronouns in looks do
        let drawn =
            kept
            |> List.tryFind (fun one ->
                one.Character.Portrait
                |> Option.exists (fun drawn -> still look pronouns drawn && Some drawn.ArtStyle = style)
                && (portrait root one).IsSome)

        match drawn with
        | Some one ->
            onDisk $"story '{story}': the library's portrait of {Id.character id} could not be copied" (fun () ->
                File.ReadAllBytes(pictureOf root one.Id)
                |> Store.writeWhole (Path.Combine(Store.folder stories story, Portraits.original id)))
            |> Result.teeError (Log.fault >> log)
            |> ignore
        | None -> ()

/// The portraits of those whom the last of `pages` made from the cards of a land's people (#640): there are too many to copy as
/// the story begins.
let carryToMade (log: Log.Note -> unit) (root: LibraryRoot) stories (story: string) (pages: Page list) =
    let made =
        pages
        |> List.tryLast
        |> Option.map _.Events
        |> Option.defaultValue []
        |> List.choose (fun event ->
            match event with
            | CharacterCreated character -> Some character
            | _ -> None)

    if not made.IsEmpty then
        let world = Evolve.ofPages pages

        let kept =
            made
            |> List.filter (fun character ->
                world.KeptPeople |> List.exists (fun person -> StoryArc.sameName person.Name character.Name))

        if not kept.IsEmpty then
            StoryBegan(world.Bible, world.PartyLocation) :: List.map CharacterCreated kept
            |> carryPortraits log root stories story
