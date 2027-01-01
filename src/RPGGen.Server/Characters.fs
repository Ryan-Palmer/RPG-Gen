/// The character library's routes (#330, docs/design/character-library.md). The rules for a new character are Core's: a
/// character made or changed here must pass them, and one from a story or a dropped file is shown with what they refuse.
module RPGGen.Server.Characters

open FsToolkit.ErrorHandling
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// A character as the library page shows and edits them.
type CharacterView =
    {
        Id: string
        Hero: Creation.PcChoice
        Talk: string option
        ClassName: string
        /// Their portrait under /character-files, if they still look so.
        Portrait: string option
        /// What the rules for a new character refuse.
        Problems: string list
    }

/// What the page sends for a character.
type CharacterRequest =
    { Hero: Creation.PcChoice
      Talk: string option }

/// The library, and the files that are no character.
let library (root: CharacterStore.LibraryRoot) =
    let kept, unread = CharacterStore.list root

    {| Characters =
        kept
        |> List.map (fun one ->
            { Id = one.Id
              Hero = one.Character.Hero
              Talk = one.Character.Talk
              ClassName =
                Srd.tryClass one.Character.Hero.Class
                |> Option.map _.Name
                |> Option.defaultValue one.Character.Hero.Class
              Portrait = CharacterStore.portrait root one
              Problems = CharacterLibrary.faults one.Character })
       Unread =
        unread
        |> List.map (fun file ->
            { file with
                Reason = Failures.readerPart file.Reason }) |}

/// A character from a request's body that the rules take, or every reason they do not.
let requested (body: string) : Result<CharacterLibrary.LibraryCharacter, string list> =
    Json.deserialize<CharacterRequest> body
    |> Result.mapError (fun error ->
        [ Failures.ofError "a character was unreadable" $"the request could not be read (unreadable JSON)\n{error}" ])
    |> Result.bind (fun request ->
        let character: CharacterLibrary.LibraryCharacter =
            { Hero =
                { request.Hero with
                    Name = Text.oneLine request.Hero.Name
                    Concept = Text.oneLine request.Hero.Concept
                    Looks = Text.oneLine request.Hero.Looks }
              Talk = request.Talk |> Option.map Text.oneLine |> Option.filter (fun words -> words <> "")
              Portrait = None }

        match CharacterLibrary.problems character with
        | [] -> Ok character
        | reasons -> Error reasons)

/// The id of whoever was written, or the reason with `status`.
let private answer (status: int) (result: Result<string, string>) : HttpHandler =
    match result with
    | Ok id -> json {| Id = id |}
    | Error reason -> problem status reason

let private refuse (reasons: string list) : HttpHandler =
    setStatusCode 400
    >=> json
            {| error = String.concat "; " reasons
               reasons = reasons |}

let private write (status: int) (save: CharacterLibrary.LibraryCharacter -> Result<string, string>) : HttpHandler =
    fun next ctx ->
        task {
            let! body = textOf ctx

            return!
                (match requested body with
                 | Error reasons -> refuse reasons
                 | Ok character -> answer status (save character))
                    next
                    ctx
        }

/// Each reads the disk when it is asked, not when the routes are made.
let private now (work: unit -> HttpHandler) : HttpHandler = fun next ctx -> work () next ctx

/// `maker` paints whoever has no portrait (#634); None: no pictures.
let endpoints (root: CharacterStore.LibraryRoot) (stories: Store.StoriesRoot) (maker: NewMusic.Maker option) =
    let seek () = maker |> Option.iter NewMusic.seekFaces

    /// The portraits there are by now, and whether another is on its way. It does not look for work: the page asks it again and again.
    let faces () =
        // Asked first: one that is done meanwhile is then in the list.
        let isPainting = maker |> Option.exists NewMusic.isPainting

        json
            {| IsPainting = isPainting
               Portraits =
                fst (CharacterStore.list root)
                |> List.choose (fun one ->
                    CharacterStore.portrait root one |> Option.map (fun portrait -> one.Id, portrait))
                |> Map.ofList |}

    let keep (id: string, who: string) =
        now (fun () ->
            if not (Store.isStoryId id) then
                problem 404 "no such story"
            else
                Store.load stories id
                |> Result.bind (fun story -> CharacterStore.keep root stories story (CharacterId who))
                |> Result.tee (fun _ -> seek ())
                |> answer 400)

    [ GET
          [ // The page reads it after every change too, and a file may have been dropped in.
            route
                "/api/characters"
                (now (fun () ->
                    seek ()
                    json (library root)))
            route "/api/characters/faces" (now faces) ]
      POST
          [ route "/api/characters" (write 500 (CharacterStore.create root))
            routef "/api/characters/%s" (fun (id: string) ->
                write 400 (fun character -> CharacterStore.save root id character |> Result.map (fun () -> id)))
            routef "/api/characters/%s/copy" (fun (id: string) ->
                now (fun () -> CharacterStore.copy root id |> answer 400))
            routef "/api/characters/%s/delete" (fun (id: string) ->
                now (fun () -> CharacterStore.delete root id |> Result.map (fun () -> id) |> answer 400))
            routef "/api/stories/%s/characters/%s/keep" keep ] ]
