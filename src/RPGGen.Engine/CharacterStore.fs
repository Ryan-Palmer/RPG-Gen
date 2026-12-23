/// The character library on disk (#330, docs/design/character-library.md): characters/<name>.json, one for each
/// character, and characters/<name>.png, their portrait. The player may write or drop in files by hand, so any file name
/// will do, and one that does not read is reported and left alone.
module RPGGen.Engine.CharacterStore

open System.IO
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
    onDisk "it cannot be read just now" (fun () -> File.ReadAllText path)
    |> Result.bind (
        Json.deserialize<LibraryCharacter>
        >> Result.mapError (fun error -> $"it is not a character: {error}")
    )

let private files (LibraryRoot root) =
    if Directory.Exists root then
        Directory.GetFiles(root, "*.json") |> Array.sort |> Array.toList
    else
        []

/// Everyone in the library by file name, and the files that are no character.
let list (root: LibraryRoot) : Kept list * Unread list =
    files root
    |> List.partitionWith (fun path ->
        match read path with
        | Ok character ->
            Choice1Of2
                { Id = idOf path
                  Character = character }
        | Error reason ->
            Choice2Of2
                { File = idOf path + ".json"
                  Reason = reason })

let private noSuch = "no such character in the library"

/// The file of `id`: one that is in the folder, so an id from a URL never becomes a path.
let private fileOf (root: LibraryRoot) (id: string) =
    files root |> List.tryFind (fun path -> idOf path = id) |> Result.requireSome noSuch

let private pictureOf (path: string) = Path.ChangeExtension(path, ".png")

/// The character `id`, or why not.
let load (root: LibraryRoot) (id: string) : Result<Kept, string> =
    fileOf root id
    |> Result.bind read
    |> Result.map (fun character -> { Id = id; Character = character })

/// The portrait of a character who still looks as it shows them, relative to the folder.
let portrait (LibraryRoot root) (kept: Kept) : string option =
    kept.Character.Portrait
    |> Option.filter (fun drawn ->
        drawn.Look = kept.Character.Hero.Looks.Trim()
        && Store.isWholePng (Path.Combine(root, kept.Id + ".png")))
    |> Option.map (fun _ -> kept.Id + ".png")

/// Keep a new character, with the picture at `picture` as their portrait: their id. Never over an existing file.
let private add (LibraryRoot root) (character: LibraryCharacter) (picture: string option) : Result<string, string> =
    let slug =
        match Slug.ofName character.Hero.Name with
        | "" -> "character"
        | slug -> slug

    let claim (name: string) =
        try
            use file = new FileStream(Path.Combine(root, name + ".json"), FileMode.CreateNew, FileAccess.Write)
            file.Write(System.ReadOnlySpan(bytesOf character))
            true
        with :? IOException when File.Exists(Path.Combine(root, name + ".json")) ->
            false

    onDisk "the character could not be written" (fun () ->
        Directory.CreateDirectory root |> ignore

        let picture = picture |> Option.filter Store.isWholePng |> Option.map File.ReadAllBytes

        let id = Seq.append [ slug ] (Seq.initInfinite (fun index -> $"{slug}-{index + 2}")) |> Seq.find claim

        picture |> Option.iter (Store.writeWhole (Path.Combine(root, id + ".png")))
        id)

/// Keep a character made on the library page.
let create (root: LibraryRoot) (character: LibraryCharacter) = add root { character with Portrait = None } None

/// Write a character over their own file. The portrait's record is the file's own; it shows again if the look comes back.
let save (root: LibraryRoot) (id: string) (character: LibraryCharacter) : Result<unit, string> =
    result {
        let! path = fileOf root id
        let! before = read path

        do!
            onDisk "the character could not be written" (fun () ->
                Store.writeWhole
                    path
                    (bytesOf
                        { character with
                            Portrait = before.Portrait }))
    }

/// A second character like this one, named as a copy: their id.
let copy (root: LibraryRoot) (id: string) : Result<string, string> =
    result {
        let! path = fileOf root id
        let! character = read path
        let ending = " (copy)"
        let name = character.Hero.Name.Trim()
        let name = name.Substring(0, min name.Length (Creation.maxName - ending.Length)).TrimEnd() + ending

        return!
            add
                root
                { character with
                    Hero = { character.Hero with Name = name } }
                (Some(pictureOf path))
    }

/// Take a character out of the library, with their portrait.
let delete (root: LibraryRoot) (id: string) : Result<unit, string> =
    result {
        let! path = fileOf root id

        do!
            onDisk "the character could not be deleted" (fun () ->
                File.Delete path
                File.Delete(pictureOf path))
    }

/// Keep a hero of a story as they stand there (CharacterLibrary.fromStory), with the portrait of their look: their id.
let keep (root: LibraryRoot) (stories: Store.StoriesRoot) (story: Store.Story) (who: CharacterId) =
    result {
        let world = story.World
        do! world.Party |> List.contains who |> Result.requireTrue "they are not in the party"

        let! character =
            World.tryCharacter who world
            |> Option.bind fromStory
            |> Result.requireSome "only someone with a class can be kept"

        let looks = Portraits.looksOf story.Pages |> Map.tryFind who |> Option.defaultValue []

        let picture =
            Portraits.pathOf who looks (character.Hero.Looks.Trim())
            |> Option.map (fun path -> Path.Combine(Store.folder stories story.Header.Id, path))
            |> Option.filter Store.isWholePng

        return!
            add
                root
                { character with
                    Portrait =
                        picture
                        |> Option.map (fun _ ->
                            { Look = character.Hero.Looks.Trim()
                              ArtStyle = world.Bible.ArtStyle }) }
                picture
    }

/// Give the characters a new story makes the portraits the library has of them: drawn from the same look, in the same art
/// style. The others are drawn when they are needed. A copy that fails costs only that picture; it is told to `log`.
let carryPortraits (log: string -> unit) (root: LibraryRoot) stories (story: string) (setup: Event list) =
    let style =
        setup
        |> List.tryPick (fun event ->
            match event with
            | StoryBegan(bible, _) -> Some bible.ArtStyle
            | _ -> None)

    let kept = fst (list root)

    for event in setup do
        match event with
        | CharacterCreated character ->
            let drawn =
                kept
                |> List.tryFind (fun one ->
                    one.Character.Portrait
                    |> Option.exists (fun drawn ->
                        drawn.Look = Portraits.looks character && Some drawn.ArtStyle = style)
                    && (portrait root one).IsSome)

            match drawn with
            | Some one ->
                let (LibraryRoot folder) = root

                onDisk
                    $"story '{story}': the library's portrait of {Id.character character.Id} could not be copied"
                    (fun () ->
                        File.ReadAllBytes(Path.Combine(folder, one.Id + ".png"))
                        |> Store.writeWhole (Path.Combine(Store.folder stories story, Portraits.original character.Id)))
                |> Result.teeError log
                |> ignore
            | None -> ()
        | _ -> ()
