/// The sketches of the character form (docs/design/character-library.md section 6): a picture of the looks as they are typed,
/// kept in a folder that is not the library's until the character is saved with that look.
module RPGGen.Server.Sketches

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Engine

type Desk =
    {
        Folder: string
        Artist: Pictures.FaceArtist
        /// The pictures' own: one at a time, and turns wait.
        Engraver: Pictures.Engraver
        Log: Log.Note -> unit
    }

/// How many sketches are kept: a few tabs and second thoughts.
let private most = 6

/// A sketch's file is named by what it was painted from, so a save finds it with nothing remembered.
let private nameOf (likeness: Likeness) =
    let words = $"{Text.oneLine likeness.Look}\n{likeness.Pronouns}\n{likeness.ArtStyle}"
    let hash = SHA256.HashData(Encoding.UTF8.GetBytes words)
    (Convert.ToHexStringLower hash).Substring(0, 16) + ".png"

let private named = Regex(@"\A[0-9a-f]{16}\.png\z")

/// The sketch `name`, if it is one and is there.
let file (desk: Desk) (name: string) : string option =
    Some name
    |> Option.filter named.IsMatch
    |> Option.map (fun name -> Path.Combine(desk.Folder, name))
    |> Option.filter Store.isWholePng

let private prune (desk: Desk) =
    DirectoryInfo(desk.Folder).GetFiles "*.png"
    |> Array.sortByDescending _.LastWriteTimeUtc
    |> Array.indexed
    |> Array.filter (fun (index, _) -> index >= most)
    |> Array.iter (snd >> _.Delete())

/// Who stands for a sketch, or for a voice: the looks, pronouns and concept of the form, with any sound sheet and, for want of one, a name.
let sitterOf (character: LibraryCharacter) : Character option =
    let hero = character.Hero

    let standing (name: string) =
        let stand =
            withSomeSheet
                { hero with
                    Name = name
                    Concept = if hero.Concept.Length > Creation.maxLine then "" else hero.Concept }

        CharacterStore.sitter
            { Id = "sketch"
              Character = { character with Hero = stand } }

    standing hero.Name |> Option.orElseWith (fun () -> standing "Ennis")

let private painted (desk: Desk) (sitter: Character) (final: string) (ct: CancellationToken) =
    task {
        use span = Telemetry.workSpan "sketch"
        // Beside the sketches until it is whole: one that is called off leaves nothing.
        let folder = Directory.CreateTempSubdirectory "rpggen-sketch-"

        try
            let file = Path.Combine(folder.FullName, "sketch.png")

            let! made =
                task {
                    try
                        return! desk.Artist.Paint file sitter ignore ct
                    with
                    | :? OperationCanceledException as error -> return raise error
                    | error -> return Error error.Message
                }

            ct.ThrowIfCancellationRequested()

            match made with
            | Ok illustration when Store.isWholePng file ->
                for doubt in Pictures.doubts illustration do
                    desk.Log(Log.because "a sketch for the character library, with a doubt" doubt)

                Directory.CreateDirectory desk.Folder |> ignore
                File.Move(file, final, true)
                prune desk
                return Ok()
            | Ok _ ->
                span.Fail "none was made"
                return Error "the picture is not whole"
            | Error error ->
                span.Fail "none was made"
                desk.Log(Log.because "no sketch for the character library" error)
                return Error error
        finally
            folder.Delete true
    }

/// A sketch of `character`'s looks, by its file's name: the one there is, or a new one. `ct` calls it off.
let paint (desk: Desk) (character: LibraryCharacter) (ct: CancellationToken) : Task<Result<string, string>> =
    task {
        let name = nameOf (Faces.likenessOf character)
        let final = Path.Combine(desk.Folder, name)
        let look = character.Hero.Looks

        match sitterOf character with
        | _ when String.IsNullOrWhiteSpace look || look.Length > Creation.maxLine -> return Error "no looks to paint"
        | None -> return Error "nobody to paint"
        | Some _ when Store.isWholePng final ->
            File.SetLastWriteTimeUtc(final, DateTime.UtcNow)
            return Ok name
        | Some sitter ->
            match! desk.Artist.Answers ct with
            | Error error -> return Error error
            | Ok() ->
                let! made = Pictures.sketching desk.Engraver (fun () -> painted desk sitter final ct) ct
                return made |> Result.map (fun () -> name)
    }

/// The character `id`, just saved, takes the sketch of their look and pronouns, if there is one. A failure costs only that
/// picture, never the save.
let adopt (desk: Desk) (root: CharacterStore.LibraryRoot) (id: string) (character: LibraryCharacter) =
    let likeness = Faces.likenessOf character

    file desk (nameOf likeness)
    |> Option.iter (fun sketch ->
        CharacterStore.takeFace root id likeness sketch
        |> Result.defaultWith (fun error -> desk.Log(Log.because "a sketch was not kept as a portrait" error)))
