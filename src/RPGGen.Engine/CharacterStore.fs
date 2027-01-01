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
    onDisk "it cannot be read just now" (fun () -> File.ReadAllBytes path)
    |> Result.bind (CharacterFile.textOf >> CharacterFile.read)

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
        if File.Exists(pictureOf root id) then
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
                                Portrait = before.Character.Portrait }))
        }

/// A second character like this one, named as a copy: their id.
let copy (root: LibraryRoot) (id: string) : Result<string, string> =
    result {
        let! { Character = character } = load root id
        let ending = " (copy)"
        let name = character.Hero.Name.Trim()
        let name = name.Substring(0, min name.Length (Creation.maxName - ending.Length)).TrimEnd() + ending

        return!
            add
                root
                { character with
                    Hero = { character.Hero with Name = name } }
                (Some(pictureOf root id))
    }

/// Take a character out of the library, with their portrait.
let delete (root: LibraryRoot) (id: string) : Result<unit, string> =
    lock changing
    <| fun () ->
        result {
            let! path = fileOf root id

            do!
                onDisk "the character could not be deleted" (fun () ->
                    File.Delete path
                    File.Delete(pictureOf root id))
        }

/// Those without a portrait of their look (#634), each as a new story would make them, for the painter. Left out: whoever the
/// rules for a new character refuse, and a picture beside a file that says nothing of it, which is a hand's own.
let faceless (root: LibraryRoot) : (Kept * Character) list =
    [ for one in fst (list root) do
          let hero = one.Character.Hero
          let isOwn = one.Character.Portrait.IsNone && File.Exists(pictureOf root one.Id)

          if not isOwn && (portrait root one).IsNone && (faults one.Character).IsEmpty then
              let made =
                  Creation.pc
                      { hero with
                          Pronouns = hero.Pronouns |> Option.orElse (Some Pronouns.They) }
                  |> Result.map (fun spec -> { spec with Pronouns = hero.Pronouns })
                  |> Result.bind (fun spec -> Setup.newPc Evolve.empty spec (LocationId "start"))
                  |> Result.defaultValue []

              for event in made do
                  match event with
                  | CharacterCreated character -> one, character
                  | _ -> () ]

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
