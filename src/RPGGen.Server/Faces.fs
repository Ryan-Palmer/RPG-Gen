/// The portraits of the character library (#634, docs/design/character-library.md section 6): whoever has none of their look gets
/// one in the book's usual style, in the quiet between requests (`NewMusic`).
module RPGGen.Server.Faces

open System
open System.Collections.Concurrent
open System.IO
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Engine

/// What the characters page asks the painter for.
type Easel =
    {
        Maker: NewMusic.Maker
        /// The people to meet whose card was on the screen, or who were picked for a tale (#635): only they are painted, as there
        /// may be many hundreds. A shared sink (the CLAUDE.md exception).
        Wanted: ConcurrentDictionary<string, unit>
    }

/// What a portrait painted for the library now would be drawn from.
let likenessOf (character: LibraryCharacter) =
    { Look = character.Hero.Looks.Trim()
      Pronouns = character.Hero.Pronouns
      ArtStyle = Illustrate.defaultStyle.Prompt }

/// What a log or a span is told names nobody: the library is the player's own.
let painter
    (root: CharacterStore.LibraryRoot)
    (voice: Voice.Voice)
    (artist: Pictures.FaceArtist)
    (wanted: string -> bool)
    (log: Log.Note -> unit)
    : NewMusic.Painter =
    /// The looks that could not be painted: each again when the server next starts. A shared sink (the CLAUDE.md exception).
    let failed = ConcurrentDictionary<string * Likeness, unit>()

    let likeness (one: CharacterStore.Kept) = likenessOf one.Character

    fun idle ct ->
        task {
            let next =
                CharacterStore.faceless root wanted
                |> List.filter (fun one -> not (failed.ContainsKey(one.Id, likeness one)))
                |> List.tryPick (fun one -> CharacterStore.sitter one |> Option.map (fun character -> one, character))

            match next with
            | None -> return None
            | Some(one, character) ->
                match! artist.Answers ct with
                | Error error -> return Some(NewMusic.NotNow error)
                | Ok() ->
                    use span = Telemetry.workSpan "face"
                    // Beside the library, not in it: a server stopped here leaves nothing among the player's files.
                    let folder = Directory.CreateTempSubdirectory "rpggen-face-"
                    let file = Path.Combine(folder.FullName, "face.png")

                    try
                        let! painted =
                            // A voice that cannot be parked does not stop it: `roomForFlux` minds the card, as for a page.
                            Voice.parkedWhile voice ct (fun _ ->
                                task {
                                    try
                                        return! artist.Paint file character idle ct
                                    with error ->
                                        return Error error.Message
                                })

                        match painted with
                        | Ok illustration ->
                            for doubt in Pictures.doubts illustration do
                                log (Log.because "a portrait for the character library, with a doubt" doubt)
                        | Error _ -> span.Fail "none was made"

                        match
                            painted |> Result.bind (fun _ -> CharacterStore.giveFace root one.Id (likeness one) file)
                        with
                        | Ok() -> return Some NewMusic.Made
                        | Error error when ct.IsCancellationRequested || error.StartsWith Illustrate.noRoom ->
                            return Some(NewMusic.NotNow error)
                        | Error error ->
                            failed.TryAdd((one.Id, likeness one), ()) |> ignore
                            return Some(NewMusic.Failed error)
                    finally
                        folder.Delete true
        }
