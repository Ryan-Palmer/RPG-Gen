/// The character library's routes (#330, docs/design/character-library.md). The rules for a new character are Core's: a
/// character made or changed here must pass them, and one from a story or a dropped file is shown with what they refuse.
module RPGGen.Server.Characters

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open Giraffe
open Giraffe.EndpointRouting
open Microsoft.AspNetCore.Http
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
        /// The voice they have now (#656), under /character-files.
        VoiceFile: string option
        VoiceRecorded: bool
        /// What the rules for a new character refuse.
        Problems: string list
    }

/// What the page sends for a character.
type CharacterRequest =
    {
        Hero: Creation.PcChoice
        Talk: string option
        Voice: string option
        Meet: bool option
        /// The take of the form to keep as their voice (#656), by its id.
        Take: string option
        /// Take back the voice that a reader chose.
        DropVoice: bool option
    }

/// Whose portraits the page asks after, and the people to meet who have come on its screen since.
type FacesRequest =
    { Ids: string list
      Wanted: string list }

/// The library, and the files that are no character.
let library (root: CharacterStore.LibraryRoot) =
    let kept, unread = CharacterStore.listed root
    let voices = CharacterStore.voiceFiles root

    {| VoiceScript = Clips.script
       Characters =
        kept
        |> List.map (fun (one, faults) ->
            let voice = CharacterStore.voiceNow voices one (fun () -> Sketches.sitterOf one.Character)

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
              VoiceFile = Option.map fst voice
              VoiceRecorded = voice |> Option.exists snd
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

/// Save the character `id`, whose voice stays theirs: words or pronouns that are changed would have another one made from them,
/// and the reader, who was shown the voice they have, did not ask for that (#656). A failure costs only the voice.
let saved (root: CharacterStore.LibraryRoot) (id: string) (character: CharacterLibrary.LibraryCharacter) =
    let voiceOf () =
        CharacterStore.load root id
        |> Result.toOption
        |> Option.bind (fun one ->
            CharacterStore.voiceNow (CharacterStore.voiceFiles root) one (fun () -> Sketches.sitterOf one.Character))

    let before = voiceOf ()

    CharacterStore.save root id character
    |> Result.tee (fun () ->
        match before with
        | Some(name, _) when voiceOf () <> before ->
            let (CharacterStore.LibraryRoot folder) = root
            CharacterStore.keepVoice root id false (Path.Combine(folder, name)) |> ignore
        | _ -> ())

/// What the reader chose of the voice, once the card is written. A failure costs only that, never the save.
let private voiced (takes: VoiceTakes.Desk) (root: CharacterStore.LibraryRoot) (body: string) (id: string) =
    match Json.deserialize<CharacterRequest> body with
    | Error _ -> ()
    | Ok request ->
        if request.DropVoice = Some true then
            CharacterStore.dropVoice root id
            |> Result.defaultWith (fun error -> takes.Log(Log.because "a voice was not taken back" error))

        request.Take |> Option.iter (VoiceTakes.adopt takes root id)

/// Write the character of the request with `save`, and their voice with them.
let write
    (takes: VoiceTakes.Desk)
    (root: CharacterStore.LibraryRoot)
    (status: int)
    (save: CharacterLibrary.LibraryCharacter -> Result<string, string>)
    : HttpHandler =
    fun next ctx ->
        task {
            let! body = textOf ctx

            return!
                (match requested body with
                 | Error reasons -> refuse reasons
                 | Ok character -> answer status (save character |> Result.tee (voiced takes root body)))
                    next
                    ctx
        }

/// A character as the form has them so far, for a picture or a voice: they need not be one whom the rules take yet.
let private asTyped (request: CharacterRequest) : CharacterLibrary.LibraryCharacter =
    { Hero =
        { request.Hero with
            Name = Text.oneLine request.Hero.Name
            Concept = Text.oneLine request.Hero.Concept
            Looks = Text.oneLine request.Hero.Looks }
      Talk = None
      Voice = request.Voice |> Option.map Text.oneLine
      Meet = None
      Portrait = None
      From = None }

let private noVoice = problem 503 "No voice just now."

/// The answer for a take, made while the reader may leave.
let private taken (ctx: HttpContext) (next: HttpFunc) (make: CancellationToken -> Task<Result<string, string>>) =
    task {
        try
            match! make ctx.RequestAborted with
            | _ when ctx.RequestAborted.IsCancellationRequested -> return Some ctx
            | Ok id ->
                return!
                    json
                        {| Id = id
                           File = $"/api/characters/voices/{id}" |}
                        next
                        ctx
            | Error _ -> return! noVoice next ctx
        with :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested ->
            return Some ctx
    }

/// POST /api/characters/voices: a new voice from the words and pronouns in the form, saying a line.
let newVoice (takes: VoiceTakes.Desk) : HttpHandler =
    fun next ctx ->
        task {
            let! body = textOf ctx

            match Json.deserialize<CharacterRequest> body with
            | Error _ -> return! problem 400 "the request could not be read" next ctx
            | Ok request ->
                let character = asTyped request

                match character.Voice |> Option.defaultValue "" with
                | "" -> return! problem 400 "say how they sound first" next ctx
                | words when words.Length > Creation.maxLine ->
                    return! problem 400 $"how they sound is longer than {Creation.maxLine} characters" next ctx
                | words -> return! taken ctx next (VoiceTakes.make takes character words)
        }

/// The body, up to one byte more than the most a recording may be (so a longer one is known to be longer).
let private recordingOf (ctx: HttpContext) =
    task {
        let buffer = Array.zeroCreate<byte>(VoiceTakes.maxBytes + 1)

        let! read =
            ctx.Request.Body.ReadAtLeastAsync(
                buffer.AsMemory(),
                buffer.Length,
                throwOnEndOfStream = false,
                cancellationToken = ctx.RequestAborted
            )

        return Array.truncate read buffer
    }

/// POST /api/characters/voices/recorded, a WAV as the body: the reader's own voice, saying the line.
let recordedVoice (takes: VoiceTakes.Desk) : HttpHandler =
    let tooLong = problem 400 VoiceTakes.tooLong

    fun next ctx ->
        task {
            let announced = Option.ofNullable ctx.Request.ContentLength

            if announced |> Option.exists (fun length -> length > int64 VoiceTakes.maxBytes) then
                return! tooLong next ctx
            else
                let! body = recordingOf ctx

                match VoiceTakes.cleaned body with
                | Error reason -> return! problem 400 reason next ctx
                | Ok wav -> return! taken ctx next (VoiceTakes.record takes wav)
        }

/// GET /api/characters/voices/<take>: the take saying the line.
let heardVoice (takes: VoiceTakes.Desk) (id: string) : HttpHandler =
    fun next ctx ->
        match VoiceTakes.find takes id with
        | Some(_, line) ->
            (setContentType "audio/wav"
             >=> setHttpHeader "Cache-Control" "no-cache"
             >=> setBody (File.ReadAllBytes line))
                next
                ctx
        | None -> problem 404 "no such voice" next ctx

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
                try
                    match! Sketches.paint desk { asTyped request with Voice = None } ctx.RequestAborted with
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

/// `easel` paints whoever has no portrait (#634), and `desk` the sketches of the form; None: no pictures. `takes` are the
/// voices of the form (#656).
let endpoints
    (root: CharacterStore.LibraryRoot)
    (stories: Store.StoriesRoot)
    (easel: Faces.Easel option)
    (desk: Sketches.Desk option)
    (takes: VoiceTakes.Desk)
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
        saved root id character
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
            routef "/api/characters/sketches/%s" (sketched desk)
            routef "/api/characters/voices/%s" (heardVoice takes) ]
      POST
          [ route "/api/characters/faces" askedFaces
            route "/api/characters/sketch" (sketch desk)
            route "/api/characters/voices" (newVoice takes)
            route "/api/characters/voices/recorded" (recordedVoice takes)
            route "/api/characters" (write takes root 500 create)
            routef "/api/characters/%s" (fun (id: string) -> write takes root 400 (save id))
            routef "/api/characters/%s/copy" (fun (id: string) ->
                now (fun () -> CharacterStore.copy root id |> answer 400))
            routef "/api/characters/%s/delete" (fun (id: string) ->
                now (fun () -> CharacterStore.delete root id |> Result.map (fun () -> id) |> answer 400))
            routef "/api/stories/%s/characters/%s/keep" keep ] ]
