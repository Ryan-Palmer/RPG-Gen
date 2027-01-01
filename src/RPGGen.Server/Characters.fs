/// The character library's routes (#330, docs/design/character-library.md). The rules for a new character are Core's: a
/// character made or changed here must pass them, and one from a story or a dropped file is shown with what they refuse.
module RPGGen.Server.Characters

open System
open System.IO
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
        /// How they sound (#654).
        Voice: string option
        /// Somebody to meet, never offered as a hero (#635).
        Meet: bool
        /// "" for somebody to meet without a class of their own.
        ClassName: string
        /// Their portrait under /character-files, if they still look so.
        Portrait: string option
        /// What the rules for a new character refuse.
        Problems: string list
    }

/// What the page sends for a character.
type CharacterRequest =
    { Hero: Creation.PcChoice
      Talk: string option
      Voice: string option
      Meet: bool option }

/// Whose portraits the page asks after, and the people to meet who have come on its screen since.
type FacesRequest =
    { Ids: string list
      Wanted: string list }

/// The library, and the files that are no character.
let library (root: CharacterStore.LibraryRoot) =
    let kept, unread = CharacterStore.listed root

    {| Characters =
        kept
        |> List.map (fun (one, faults) ->
            { Id = one.Id
              Hero = one.Character.Hero
              Talk = one.Character.Talk
              Voice = one.Character.Voice
              Meet = CharacterLibrary.isToMeet one.Character
              ClassName =
                Srd.tryClass one.Character.Hero.Class
                |> Option.map _.Name
                |> Option.defaultValue one.Character.Hero.Class
              Portrait = CharacterStore.portrait root one
              Problems = faults })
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
        let written = Option.map Text.oneLine >> Option.filter ((<>) "")

        let character: CharacterLibrary.LibraryCharacter =
            { Hero =
                { request.Hero with
                    Name = Text.oneLine request.Hero.Name
                    Concept = Text.oneLine request.Hero.Concept
                    Looks = Text.oneLine request.Hero.Looks }
              Talk = written request.Talk
              Voice = written request.Voice
              Meet = request.Meet |> Option.filter id
              Portrait = None
              // The form sends none: a save keeps the file's own.
              From = None }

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

/// POST /api/characters/sketch: a picture of the looks in the form, by its address. Nothing of the character is kept, and they
/// need not be one whom the rules take yet. A reader who changes the looks again calls it off.
let private sketch (desk: Sketches.Desk option) : HttpHandler =
    let none = problem 503 "No picture just now."

    fun next ctx ->
        task {
            let! body = textOf ctx

            match desk, Json.deserialize<CharacterRequest> body with
            | _, Error _ -> return! problem 400 "the request could not be read" next ctx
            | None, _ -> return! none next ctx
            | Some desk, Ok request ->
                let character: CharacterLibrary.LibraryCharacter =
                    { Hero =
                        { request.Hero with
                            Name = Text.oneLine request.Hero.Name
                            Concept = Text.oneLine request.Hero.Concept
                            Looks = Text.oneLine request.Hero.Looks }
                      Talk = None
                      Voice = None
                      Meet = None
                      Portrait = None
                      From = None }

                try
                    match! Sketches.paint desk character ctx.RequestAborted with
                    | Ok name -> return! json {| File = $"/api/characters/sketches/{name}" |} next ctx
                    | Error _ -> return! none next ctx
                with :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested ->
                    return Some ctx
        }

let private sketched (desk: Sketches.Desk option) (name: string) : HttpHandler =
    fun next ctx ->
        match desk |> Option.bind (fun desk -> Sketches.file desk name) with
        | Some path ->
            (setContentType "image/png"
             >=> setHttpHeader "Cache-Control" "no-cache"
             >=> setBody (File.ReadAllBytes path))
                next
                ctx
        | None -> problem 404 "no such picture" next ctx

/// Each reads the disk when it is asked, not when the routes are made.
let private now (work: unit -> HttpHandler) : HttpHandler = fun next ctx -> work () next ctx

/// `easel` paints whoever has no portrait (#634), and `desk` the sketches of the form; None: no pictures.
let endpoints
    (root: CharacterStore.LibraryRoot)
    (stories: Store.StoriesRoot)
    (easel: Faces.Easel option)
    (desk: Sketches.Desk option)
    =
    let seek () = easel |> Option.iter (_.Maker >> NewMusic.seekFaces)

    /// The portraits there are by now of those asked after, and whether another is on its way. Only somebody newly wanted makes it
    /// look for work: the page asks again and again.
    let faces (request: FacesRequest) =
        for one, id in List.allPairs (Option.toList easel) request.Wanted do
            one.Wanted.TryAdd(id, ()) |> ignore

        if not request.Wanted.IsEmpty then
            seek ()

        // Asked first: one that is done meanwhile is then in the list.
        let isPainting = easel |> Option.exists (_.Maker >> NewMusic.isPainting)

        json
            {| IsPainting = isPainting
               Portraits = CharacterStore.portraits root request.Ids |}

    let askedFaces: HttpHandler =
        fun next ctx ->
            task {
                let! body = textOf ctx

                return!
                    (match Json.deserialize<FacesRequest> body with
                     | Ok request -> faces request
                     | Error _ -> problem 400 "the request could not be read")
                        next
                        ctx
            }

    let keep (id: string, who: string) =
        now (fun () ->
            if not (Store.isStoryId id) then
                problem 404 "no such story"
            else
                Store.load stories id
                |> Result.bind (fun story -> CharacterStore.keep root stories story (CharacterId who))
                |> Result.tee (fun _ -> seek ())
                |> answer 400)

    /// The sketch that the reader saw of this very look becomes their portrait.
    let adopted (character: CharacterLibrary.LibraryCharacter) (id: string) =
        desk |> Option.iter (fun desk -> Sketches.adopt desk root id character)

    let create character = CharacterStore.create root character |> Result.tee (adopted character)

    let save id character =
        CharacterStore.save root id character
        |> Result.map (fun () ->
            adopted character id
            id)

    [ GET
          [ // The page reads it after every change too, and a file may have been dropped in.
            route
                "/api/characters"
                (now (fun () ->
                    seek ()
                    json (library root)))
            routef "/api/characters/sketches/%s" (sketched desk) ]
      POST
          [ route "/api/characters/faces" askedFaces
            route "/api/characters/sketch" (sketch desk)
            route "/api/characters" (write 500 create)
            routef "/api/characters/%s" (fun (id: string) -> write 400 (save id))
            routef "/api/characters/%s/copy" (fun (id: string) ->
                now (fun () -> CharacterStore.copy root id |> answer 400))
            routef "/api/characters/%s/delete" (fun (id: string) ->
                now (fun () -> CharacterStore.delete root id |> Result.map (fun () -> id) |> answer 400))
            routef "/api/stories/%s/characters/%s/keep" keep ] ]
