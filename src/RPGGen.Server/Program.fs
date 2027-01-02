module RPGGen.Server.Program

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.Configuration
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.FileProviders
open Microsoft.Extensions.Hosting
open Microsoft.Extensions.Logging
open FsToolkit.ErrorHandling
open Giraffe
open Giraffe.EndpointRouting
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Backend
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// The last page that the reader's tab shows (#324): its number and its words, since another tab can tear a page out and
/// write its number again.
type ShownPage = { Number: int; Narration: string }

/// A turn's body; Input missing or null reads as None (a 400, like empty words). Answering and Invites: the player's
/// answer to the DM's question about these words (#224; `Shared.PlayerTurn`). LastPage missing (a script): not checked.
type TurnRequest =
    {
        Input: string option
        Answering: bool option
        Invites: CharacterId option
        /// The place that the map's button sets out for (#348).
        Toward: LocationId option
        LastPage: ShownPage option
    }

/// A tear-out's body: the page the reader means to tear out. Missing (a script): whatever page is the last.
type UndoRequest = { LastPage: ShownPage option }

/// A fork's body: the page the new telling branches from.
type ForkRequest = { Page: int option }

/// Make what a page missed (#594): its number, and "Picture" or "Reading".
type MissedRequest =
    { Page: int option
      What: Pictures.Missed option }

/// A new story: a world written in the wizard, a tale (Backend.Tales key), or a surprise; none of them: the first tale.
type NewStoryRequest =
    {
        Tale: string option
        /// Begin in one of our lands, which code draws (docs/design/somewhere-new.md). Missing: not.
        Surprise: bool option
        /// With a tale or a surprise: heroes of the player's own in place of the tale's (#577). Missing: the tale's.
        Party: Creation.PcChoice list option
        World: Creation.WorldChoice option
        /// With a written world: the art style preset (#10, an `Illustrate.styles` key). Its prompt replaces the world's
        /// ArtStyle text. Missing: the world's ArtStyle text as written.
        Style: string option
        /// The story's difficulty (#154): "Gentle", "Normal" or "Hard", stored in its header. Missing: Normal,
        /// as the forms offer. A header without one, from before #154, still reads as Hard.
        Difficulty: StoryDifficulty option
        /// With a written world: what the player asked for in the quest builder (#222). Missing: begun without it.
        Brief: QuestBrief option
        /// With a brief: what the player typed in its talk (#582), so that a name there is known from one that the model picked.
        Said: string list option
        /// With a written world: the library ids of the characters who may turn up in it (#331). Missing: none.
        People: string list option
    }

/// Where stories live, what writes their pages, what draws their pictures and what reads them aloud (the engraver
/// holds the same voice: it speaks around each picture).
type Services =
    { Stories: Store.StoriesRoot
      Characters: CharacterStore.LibraryRoot
      Backend: Backend
      Pictures: Pictures.Engraver
      Voice: Voice.Voice }

let repoRoot = RepoRoot.find (DirectoryInfo(AppContext.BaseDirectory))

let private loadOpened (services: Services) (id: string) = opened services.Stories id

/// A story's header for the library, with its cover when drawn (#38), and whether another book may follow it (#223).
let private shelved (services: Services) (header: StoryHeader) =
    { StoryView.headerDrawn (fun _ -> Pictures.hasCover services.Stories header.Id) header with
        MayFollow = Store.mayFollow services.Stories header.Id }

let listStories (services: Services) : HttpHandler =
    fun next ctx -> json (Store.list services.Stories |> List.map (shelved services)) next ctx

/// The stories that the library cannot show, and why (#594).
let unlistedStories (services: Services) : HttpHandler = fun next ctx -> json (Store.unlisted services.Stories) next ctx

/// The story as the book shows it, with the portraits drawn in its folder (every look's, #44).
let private storyView (services: Services) (id: string) (story: Store.Story, missing: string list) =
    let onDisk (path: string) =
        File.Exists(Path.Combine(Store.folder services.Stories id, path.Replace('/', Path.DirectorySeparatorChar)))

    let view = StoryView.ofStoryDrawn onDisk story
    let lost = story.Pages |> List.filter Store.isLost |> List.map _.Number |> set

    { view with
        // The view's own pages: they hold nothing of the DM's.
        Pages =
            view.Pages
            |> List.map (fun page ->
                if lost.Contains page.Number then
                    { page with
                        Input = "A lost page"
                        Beat = ""
                        Narration = "This page was damaged on the disk, and its words are lost." }
                else
                    page)
        Missing = missing
        PlateToCome = Pictures.plateToCome services.Pictures story.Pages
        Draws = Pictures.areOn services.Pictures }

let getStory (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        // Asked before the story is read and after: a step may end, or a page be stored, between the two.
        let isUnfinished () = Pictures.isUnfinished services.Pictures id
        let before = isUnfinished ()

        match openedTold services.Stories id with
        | Ok opened ->
            json
                { storyView services id opened with
                    Unfinished = before || isUnfinished () }
                next
                ctx
        | Error error -> problem 404 error next ctx

/// "Bind this book" (Bound.fs): the whole story as one printable page, its pictures from /story-files.
let bindBook (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match openedTold services.Stories id with
        | Ok opened ->
            ctx.Response.Headers.ContentSecurityPolicy <- Bound.policy
            htmlString (Bound.served (Store.folder services.Stories id) (storyView services id opened)) next ctx
        | Error error -> problem 404 error next ctx

/// The bound book as a folder in a zip: book.html beside the pictures it shows (never the log).
let bookFolder (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match openedTold services.Stories id with
        | Ok opened ->
            let bytes = Bound.zip (Store.folder services.Stories id) (storyView services id opened)
            ctx.Response.Headers.ContentDisposition <- $"attachment; filename=\"{id}.zip\""
            (setContentType "application/zip" >=> setBody bytes) next ctx
        | Error error -> problem 404 error next ctx

/// Events as players see them (StoryView.eventForPlayers: no committed events, raw ops or beat).
let private forPlayers (before: Page list) (emit: Shared.TurnEvent -> unit) = StoryView.eventForPlayers before >> emit

/// The request asks for the DM screen's events on its stream (#212: `?screen=1`, sent while the tab is open).
let private screenWanted (ctx: HttpContext) = ctx.Request.Query["screen"].ToString() = "1"

/// Events as players see them; and, when the DM screen watches, the stored page as the screen shows it, after its
/// PageReady (built from the page before `forPlayers` strips it).
let private forPlayersAndScreen
    (watched: bool)
    (before: Page list)
    (emit: Shared.TurnEvent -> unit)
    (show: DmScreen.Screen -> unit)
    (event: Shared.TurnEvent)
    =
    forPlayers before emit event

    match event with
    | Shared.PageReady page when watched ->
        show (DmScreen.PageShown(DmScreen.ofPage false (Evolve.ofPages before) page []))
    | _ -> ()

/// Run a turn or an opening under the DM screen's root span (DmScreen.underPage), its calls sent to `show` if watched.
let private underScreen (watched: bool) (id: string) (number: int) (show: DmScreen.Screen -> unit) work =
    DmScreen.underPage id number (if watched then Some(DmScreen.Called >> show) else None) work

/// The DM screen (#212): every page's events, dice, ops, rejections, repairs and calls, from the log. Read-only. The
/// plot step's questions are left out unless `?notebook=1`.
let screen (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match loadOpened services id with
        | Ok story ->
            let spoilers = ctx.Request.Query["notebook"].ToString() = "1"
            json (DmScreen.ofStory spoilers story (Store.recordedCalls services.Stories id)) next ctx
        | Error error -> problem 404 error next ctx

/// The DM's notebook after each page (#30), for the DM screen's spoiler toggle only.
let screenNotebook (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match loadOpened services id with
        | Ok story -> json (DmScreen.notebooks story) next ctx
        | Error error -> problem 404 error next ctx

/// The story arc as it stands (#225), for the same spoiler toggle. `{}` for a story with none.
let screenArc (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        match loadOpened services id with
        | Ok story -> json {| Arc = DmScreen.arc story.World |} next ctx
        | Error error -> problem 404 error next ctx

let listTales (services: Services) : HttpHandler = fun next ctx -> json services.Backend.Tales next ctx

let creation: HttpHandler = fun next ctx -> json StoryView.creation next ctx

/// What a new-story request body asks to begin from, and its title. An empty body: the first tale. A written world is
/// built and checked by Creation.opening here, before any story folder exists; unreadable JSON is an error, never
/// quietly the first tale. Every reason it is refused, one per line. With it, the difficulty asked for (#154).
/// `fromLibrary`: the character of the library with this id. `draw`: the land that a surprise begins in.
/// `withHeroes`: a tale with the player's own heroes (Backend.WithHeroes).
let newStoryOf
    (fromLibrary: string -> Result<CharacterLibrary.LibraryCharacter, string>)
    (draw: unit -> Tale option)
    (withHeroes: string -> Setup.PcSpec list -> Result<Beginning, string list>)
    (tales: Tale list)
    (body: string)
    : Result<string * Beginning * StoryDifficulty option, string list> =
    let request =
        if String.IsNullOrWhiteSpace body then
            Ok
                { Tale = None
                  Surprise = None
                  Party = None
                  World = None
                  Style = None
                  Difficulty = None
                  Brief = None
                  Said = None
                  People = None }
        else
            // The parser's own message goes to the log, not the reader (#78).
            Json.deserialize<NewStoryRequest> body
            |> Result.mapError (fun error ->
                [ Failures.ofError
                      "a new-story request was unreadable"
                      $"the request could not be read (unreadable JSON)
{error}" ]  )

    let fromTale (heroes: Creation.PcChoice list option) (tale: Tale) =
        match heroes with
        | None -> Ok(tale.Title, FromTale tale.Key)
        | Some heroes ->
            Creation.party heroes
            |> Result.bind (withHeroes tale.Key)
            |> Result.map (fun beginning -> tale.Title, beginning)

    request
    |> Result.bind (fun request ->
        let begun =
            match request.World, request.Tale with
            | Some world, _ ->
                let preset =
                    match request.Style with
                    | None -> Ok None
                    | Some key ->
                        let known = Illustrate.styles |> List.map _.Key |> String.concat ", "

                        Illustrate.tryStyle key
                        |> Option.map Some
                        |> Result.requireSome [ $"the art style '{key}' is not one of {known}" ]

                // The preset's prompt stands in for the written ArtStyle, so the bible keeps the style it is drawn in.
                let written =
                    match preset with
                    | Ok(Some preset) -> { world with ArtStyle = preset.Prompt }
                    | _ -> world

                let heroes = world.Party |> List.map _.Name

                let picked =
                    request.People
                    |> Option.defaultValue []
                    |> List.traverseResultM fromLibrary
                    |> Result.mapError List.singleton

                let brief, briefProblems =
                    match request.Brief |> Option.map Brief.clean with
                    | None -> None, []
                    | Some brief ->
                        let others = picked |> Result.defaultValue [] |> List.map _.Hero.Name
                        let said = request.Said |> Option.defaultValue []

                        match NewNames.brief said heroes others [ world.Place ] brief with
                        | Ok named -> Some named, Brief.problems brief // as it was: a longer name of ours stops nobody
                        | Error reasons -> None, Brief.problems brief @ reasons

                let taken =
                    [ world.Place; yield! brief |> Option.map _.Places |> Option.defaultValue [] |> List.map _.Name ]

                let others = heroes @ (brief |> Option.map _.People |> Option.defaultValue [] |> List.map _.Name)

                let given = picked |> Result.bind (CharacterLibrary.people others taken)

                let opening =
                    match Creation.opening written, briefProblems, given with
                    | Ok spec, [], Ok given ->
                        Ok
                            { spec with
                                Brief = brief
                                Given = given }
                    | spec, problems, given ->
                        let reasons result =
                            match result with
                            | Ok _ -> []
                            | Error reasons -> reasons

                        Error(reasons spec @ problems @ reasons given)

                match opening, preset with
                | Ok spec, Ok preset -> Ok(spec.Bible.Title, Written(spec, preset |> Option.map _.Key))
                | Error reasons, Ok _
                | Ok _, Error reasons -> Error reasons
                | Error first, Error second -> Error(first @ second)
            | None, Some key ->
                tales
                |> List.tryFind (fun tale -> tale.Key = key)
                |> Result.requireSome [ $"no tale '{key}'" ]
                |> Result.bind (fromTale request.Party)
            | None, None when request.Surprise = Some true ->
                draw ()
                |> Result.requireSome [ "there is no land to begin in" ]
                |> Result.bind (fromTale request.Party)
            | None, None ->
                tales
                |> List.tryHead
                |> Result.requireSome [ "there are no tales to begin" ]
                |> Result.bind (fromTale request.Party)

        begun
        |> Result.map (fun (title, beginning) ->
            // Normal, as the form offers (#594). Only an older story has none (read as Hard).
            title, beginning, Some(request.Difficulty |> Option.defaultValue StoryDifficulty.Normal)))

/// What a new-story request body asks to begin from, and its title (`newStoryOf` without the difficulty).
let beginningOf (tales: Tale list) (body: string) =
    newStoryOf
        (fun _ -> Error "no such character in the library")
        (fun () -> None)
        (Backend.withHeroes [] [])
        tales
        body
    |> Result.map (fun (title, beginning, _) -> title, beginning)

let private requestedBeginning (services: Services) (ctx: HttpContext) =
    task {
        use reader = new StreamReader(ctx.Request.Body)
        let! body = reader.ReadToEndAsync()

        let fromLibrary id = CharacterStore.load services.Characters id |> Result.map _.Character

        let draw () =
            let rng = Rng.seeded (uint64 (Random.Shared.NextInt64()))
            Backend.surprise rng services.Stories services.Backend.Lands

        return newStoryOf fromLibrary draw services.Backend.WithHeroes services.Backend.Tales body
    }

/// Check a new-story request without beginning it: the wizard shows the reasons beside its form, and only a request
/// that passes begins a story. 200 with the title, or 400 with every reason (`reasons`, and joined as `error`).
let checkBeginning (services: Services) : HttpHandler =
    fun next ctx ->
        task {
            match! requestedBeginning services ctx with
            | Ok(title, _, _) -> return! json {| title = title |} next ctx
            | Error reasons ->
                return!
                    (setStatusCode 400
                     >=> json
                             {| error = String.concat "; " reasons
                                reasons = reasons |})
                        next
                        ctx
        }

/// Everyone in the character library, for the people of a land (#640). A file that does not read is left out.
let private libraryOf (characters: CharacterStore.LibraryRoot) (foes: string list) () =
    CharacterStore.list characters |> fst |> List.map _.Character |> Locals.without foes

/// What the header of a story about to begin holds, besides its id and seed.
type private NewStory =
    {
        Title: string
        Beginning: Beginning
        /// The stories already told in its world (#482).
        Told: Sequel.Told
        Difficulty: StoryDifficulty option
        Follows: FollowsLink option
    }

/// Begin a story: its folder and header, then `prepare` (before anything is drawn), then its opening page, streamed.
let private beginStory
    (services: Services)
    (story: NewStory)
    (prepare: StoryHeader -> Beginning -> unit)
    : HttpHandler =
    fun next ctx ->
        task {
            let now = DateTimeOffset.UtcNow
            let seed = uint64 (Random.Shared.NextInt64())

            let header id =
                { LogVersion = Store.currentLogVersion
                  Id = id
                  Title = story.Title
                  Seed = seed
                  Created = now
                  Parent = None
                  Style = Backend.styleOf story.Beginning
                  Difficulty = story.Difficulty
                  Follows = story.Follows }

            // Two stories begun in the same second get distinct ids; an existing story is never overwritten.
            match Store.createUnique services.Stories header (Store.newStoryId story.Title now) with
            | Error error -> return! problem 500 (Failures.ofError "a story could not be begun" error) next ctx
            | Ok header ->
                // With the library's people of its land, if it begins in one (#640).
                let beginning = services.Backend.WithLocals header.Seed story.Beginning

                // The opening holds no pen, and its page's last steps run on after it is shown.
                use _held = Holds.hold header.Id |> Option.toObj
                prepare header beginning
                ctx.Response.Headers["X-Story-Id"] <- header.Id
                let watched = screenWanted ctx

                do!
                    Sse.streamWith ctx (fun emit show ->
                        underScreen watched header.Id 0 show (fun () ->
                            task {
                                // A failed opening leaves no story behind (a header with no pages cannot be played).
                                // Only this request's own story: createUnique made it. Once stored, nothing after
                                // fails it (pageThenPicture), and discard never removes a story with a page (#241).
                                let discard () =
                                    match Store.discard services.Stories header.Id with
                                    | Ok() -> ()
                                    | Error error ->
                                        Log.write
                                            "Opening"
                                            (Log.because "a story begun and failed was not discarded" error)

                                try
                                    let! stored =
                                        Pictures.pageThenPicture
                                            services.Pictures
                                            services.Stories
                                            header
                                            []
                                            (services.Backend.Opening beginning story.Told header)
                                            ignore
                                            (forPlayersAndScreen watched [] emit show)
                                            ctx.RequestAborted

                                    if stored.IsError then
                                        discard ()

                                    return stored
                                with error ->
                                    discard ()
                                    return Error(Failures.ofException "an opening failed" error)
                            }))

                return Some ctx
        }

let createStory (services: Services) : HttpHandler =
    fun next ctx ->
        task {
            match! requestedBeginning services ctx with
            | Error reasons -> return! problem 400 (String.concat "; " reasons) next ctx
            | Ok(title, beginning, difficulty) ->
                // Wait for any picture still being drawn before the model calls (DECISIONS, 9 Dec), and before the
                // header exists, so no page-less story sits in the library meanwhile.
                do! Pictures.settled services.Pictures

                return!
                    beginStory
                        services
                        { Title = title
                          Beginning = beginning
                          Told = Store.told services.Stories title
                          Difficulty = difficulty
                          Follows = None }
                        (fun header beginning ->
                            let setup =
                                match beginning with
                                | Written(spec, _) -> Setup.opening spec |> Result.defaultValue []
                                // The heroes: nobody of the file is from the library.
                                | Planned events ->
                                    let party = (Evolve.fold Evolve.empty events).Party

                                    events
                                    |> List.filter (fun event ->
                                        match event with
                                        | StoryBegan _ -> true
                                        | CharacterCreated character -> List.contains character.Id party
                                        | _ -> false)
                                | FromTale _
                                | NextBook _ -> []

                            setup
                            |> CharacterStore.carryPortraits
                                (Log.write "Characters")
                                services.Characters
                                services.Stories
                                header.Id)
                        next
                        ctx
        }

/// The body of a request for the next book; none of it is needed.
type SequelRequest = { Lines: Sequel.HeroLine list option }

/// What a next book's body says of the heroes; an Error with the reason for unreadable JSON or a line that is too long.
let heroLines (body: string) : Result<Sequel.HeroLine list, string> =
    result {
        let! request =
            if String.IsNullOrWhiteSpace body then
                Ok { Lines = None }
            else
                Json.deserialize<SequelRequest> body
                |> Result.mapError (Failures.ofError "the request could not be read (unreadable JSON)")

        let lines = request.Lines |> Option.defaultValue []

        do!
            lines
            |> List.forall (fun line ->
                line.Concept |> Option.forall (fun concept -> concept.Length <= Creation.maxLine))
            |> Result.requireTrue $"a hero's line is longer than {Creation.maxLine} characters"

        return lines
    }

/// Begin the book after a closed one (#223): a new story with its world and party, its opening streamed as a new
/// story's is, each hero's line as the body rewords it. 409 when the book has not closed, or nobody in the party is
/// alive. The first book is read once and never written, so its pen is not needed.
let beginSequel (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            // The book closes in the step after its last page: wait for it, and for any picture.
            do! Pictures.settled services.Pictures
            use reader = new StreamReader(ctx.Request.Body)
            let! body = reader.ReadToEndAsync()
            // The first book is not deleted while its people are copied.
            use held = Holds.hold id |> Option.toObj

            match loadOpened services id, heroLines body with
            | _ when isNull held -> return! problem 404 $"no story '{id}'" next ctx
            | Error error, _ -> return! problem 404 error next ctx
            | _, Error reason -> return! problem 400 reason next ctx
            | Ok earlier, Ok lines ->
                match Sequel.ofBook earlier.Header.Title earlier.Pages with
                | Error reason -> return! problem 409 reason next ctx
                | Ok carried ->
                    let others = Store.sequels services.Stories id
                    let sequel = carried |> Sequel.withLines lines |> Sequel.besides others
                    let book, title = Store.sequelTitle others.Length earlier.Header

                    return!
                        beginStory
                            services
                            { Title = title
                              Beginning = NextBook(sequel, earlier.Header.Style)
                              Told = Sequel.noneTold
                              Difficulty = earlier.Header.Difficulty
                              Follows = Some { Story = id; Book = book } }
                            (fun header _ ->
                                Store.carryPeople (Log.write "Store") services.Stories earlier header sequel.Setup)
                            next
                            ctx
        }

/// A tab showing `shown` as the last page is behind the story (#324): another tab wrote or tore out pages meanwhile.
let private isBehind (pages: Page list) (shown: ShownPage option) =
    match shown, List.tryLast pages with
    | Some shown, Some last -> shown.Number <> last.Number || shown.Narration <> last.Narration
    | _ -> false

/// What the player sent in a turn's body, with the last page their tab shows: the words trimmed; an Error with the reason for a body that is not JSON with
/// some words in Input, or words longer than `maxInput`.
let private turnInput (ctx: HttpContext) =
    task {
        let! request = bodyOf<TurnRequest> ctx

        let words =
            request
            |> Option.bind (fun request ->
                request.Input
                |> Option.map _.Trim()
                |> Option.filter (fun input -> input <> "")
                |> Option.map (fun input ->
                    ({ Input = input
                       Answering = request.Answering |> Option.defaultValue false
                       Invites = request.Invites
                       Toward = request.Toward }
                    : Shared.PlayerTurn),
                    request.LastPage))

        return
            match words with
            | None -> Error "say what the party does"
            | Some(sent, _) when sent.Input.Length > maxInput ->
                Error $"the words are longer than {maxInput} characters"
            | Some words -> Ok words
    }

/// The story when it can take a turn, or why not. The tale is over when every player character is dead (#126): no new
/// page, no model call; tear-out and fork are not refused, so the reader can go back. The book closed after the story's
/// ending (#211 §6): no more turns.
let private playable (story: Store.Story) =
    if lostOpening story then Error tellNoOpening
    elif World.partyDead story.World then Error tellEnded
    elif StoryArc.closed story.World then Error tellClosed
    else Ok story

/// Take the pen once no picture is being drawn. Not for a reader who left meanwhile (a reload): the words they send again
/// wait beside this request, and would find the pen taken by a turn that nobody reads.
let private claimDrawn (services: Services) (ctx: HttpContext) scribe =
    task {
        do! Pictures.settled services.Pictures

        if ctx.RequestAborted.IsCancellationRequested then
            return Error Scribe.Busy
        else
            let! claim = Scribe.claim scribe

            if claim.IsOk then
                do! Pictures.painted services.Pictures

            return claim
    }

let takeTurn (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! sent = turnInput ctx

            match sent with
            | Error reason -> return! problem 400 reason next ctx
            // A scribe only for a story on disk.
            | Ok _ when not (Store.exists services.Stories id) -> return! problem 404 $"no story '{id}'" next ctx
            | Ok(sent, lastPage) ->
                let scribe = Scribe.forStory id
                // The last page's picture is drawn while its turn still holds the pen: wait for it (and any other
                // picture) rather than be refused, and begin model calls only once it is done (DECISIONS, 9 Dec).
                // Claim before loading, so the pages this turn builds on cannot change under it.
                match! claimDrawn services ctx scribe with
                | Error refusal -> return! refused refusal next ctx
                | Ok claim ->
                    try
                        match loadOpened services id with
                        | Error error -> return! problem 404 error next ctx
                        | Ok story when isBehind story.Pages lastPage -> return! problem 409 tellMovedOn next ctx
                        | Ok story ->
                            match playable story with
                            | Error ended -> return! problem 409 ended next ctx
                            | Ok story ->
                                let watched = screenWanted ctx

                                let turn emit show (story: Store.Story) =
                                    underScreen watched id story.Pages.Length show (fun () ->
                                        Pictures.turnThenPicture
                                            services.Pictures
                                            services.Stories
                                            story.Header
                                            story.Pages
                                            (services.Backend.Turn story.Header story.Pages sent)
                                            (fun () -> Scribe.release scribe claim)
                                            (forPlayersAndScreen watched story.Pages emit show)
                                            ctx.RequestAborted)

                                do!
                                    Sse.streamWith ctx (fun emit show ->
                                        taskResult {
                                            let! finished =
                                                Pictures.finishLastPage
                                                    services.Pictures
                                                    services.Stories
                                                    story.Header
                                                    story.Pages
                                                    (forPlayers story.Pages emit)

                                            // Its plot step may have moved the world, or closed the book.
                                            let! story =
                                                if finished then
                                                    loadOpened services id |> Result.bind playable
                                                else
                                                    Ok story

                                            return! turn emit show story
                                        })

                                return Some ctx
                    finally
                        Scribe.release scribe claim
        }

/// After a tear-out, the torn page's picture and audio and the portraits and voices of characters and looks it made go too (its
/// lines in pictures.jsonl and voice.jsonl went with the page, Store.tearOut), so a page or character made again under
/// the same number or id gets its own picture. A file that cannot be deleted never fails the tear-out; it is logged.
let private pruneAfterTearOut (services: Services) (id: string) =
    match Store.load services.Stories id with
    | Error error -> Log.write "Pictures" (Log.because $"story {id}, after tearing out a page" error)
    | Ok story ->
        let lastPage = story.Pages |> List.fold (fun last page -> max last page.Number) 0

        // The torn page's audio (#14): its line, and its file.
        let tornAudio () =
            try
                let path =
                    Path.Combine(
                        Store.folder services.Stories id,
                        (Store.voicePath (lastPage + 1)).Replace('/', Path.DirectorySeparatorChar)
                    )

                if File.Exists path then
                    File.Delete path

                Ok()
            with error ->
                Error $"the torn-out page's audio could not be deleted ({error.Message})"

        // Its lines in pictures.jsonl and voice.jsonl went with the page (Store.tearOut, #240).
        [ Illustrate.prune services.Stories story |> Result.map ignore |> Result.mapError (String.concat "; ")
          tornAudio ()
          Voice.pruneClips services.Stories story ]
        |> List.iter (function
            | Ok() -> ()
            | Error error -> Log.write "Pictures" (Log.because $"story {id}, after tearing out a page" error))

let undo (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! request = bodyOf<UndoRequest> ctx
            let lastPage = request |> Option.bind _.LastPage

            let tearOut () =
                result {
                    let! story, missing = Store.loadTold ignore services.Stories id
                    do! (lastPage.IsSome && isBehind story.Pages lastPage) |> not |> Result.requireTrue tellMovedOn
                    // No page could be written in its place.
                    do! lostOpening story |> not |> Result.requireTrue tellNoOpening
                    do! Store.tearOut services.Stories id

                    // Whose the pictures, portraits and voices are is not known with a line lost (#599), now or before, or one of
                    // another build: all are kept.
                    if
                        missing.IsEmpty
                        && not (Store.hasCopies services.Stories id)
                        && not (Store.hasUnknown services.Stories id)
                    then
                        pruneAfterTearOut services id
                }

            // A scribe only for a story on disk.
            if not (Store.exists services.Stories id) then
                return! problem 404 $"no story '{id}'" next ctx
            else
                // A page whose picture is still being drawn holds the pen until it is drawn: wait for it.
                do! Pictures.settled services.Pictures

                match! Scribe.tearOut (Scribe.forStory id) tearOut with
                | Ok() -> return! getStory services id next ctx
                | Error(Scribe.Failed reason) when reason = tellMovedOn || reason = tellNoOpening ->
                    return! problem 409 reason next ctx
                | Error refusal -> return! refused refusal next ctx
        }

/// Fork a story at a page: a new story with the parent's pages up to it (Store.fork), 201 with its header. The pen is
/// held meanwhile, and any picture still being drawn is waited for, so the copy is of what is on the page.
let fork (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! request = bodyOf<ForkRequest> ctx

            match request |> Option.bind _.Page with
            | None -> return! problem 400 "say which page to fork from" next ctx
            | Some _ when not (Store.exists services.Stories id) -> return! problem 404 $"no story '{id}'" next ctx
            | Some page ->
                let scribe = Scribe.forStory id

                match! claimDrawn services ctx scribe with
                | Error refusal -> return! refused refusal next ctx
                | Ok claim ->
                    try
                        let seed = uint64 (Random.Shared.NextInt64())

                        match Store.fork services.Stories id page seed DateTimeOffset.UtcNow with
                        | Ok header -> return! (setStatusCode 201 >=> json (shelved services header)) next ctx
                        | Error error ->
                            return!
                                problem 400 (Failures.ofError "the other telling could not be written" error) next ctx
                    finally
                        Scribe.release scribe claim
        }

/// Why a story is not deleted just now.
let private tellInUse =
    "This story is still being written, painted or read aloud, so it was not deleted. Try again when that is done."

/// Delete a story with everything in its folder (`Store.delete`). Refused, not waited for, while anything is at work on
/// it: the pen (turn, tear-out, fork, counter, answer, a page's last steps) or a hold (`Holds`). `forget` drops what is
/// remembered of it.
let deleteStory (services: Services) (forget: string -> unit) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            if not (Store.exists services.Stories id) then
                return! problem 404 $"no story '{id}'" next ctx
            else
                let scribe = Scribe.forStory id

                match! Scribe.claim scribe with
                | Error Scribe.Busy -> return! problem 409 tellInUse next ctx
                | Error refusal -> return! refused refusal next ctx
                | Ok claim ->
                    try
                        match Holds.alone id (fun () -> Store.delete services.Stories id) with
                        | None -> return! problem 409 tellInUse next ctx
                        | Some(Error reason) -> return! problem 409 reason next ctx
                        | Some(Ok leftover) ->
                            leftover
                            |> Option.iter (fun reason ->
                                Log.write
                                    "Store"
                                    (Log.because
                                        $"story {id} was deleted, but files are left for the next start"
                                        reason))

                            forget id
                            return! json {| Deleted = id |} next ctx
                    finally
                        Scribe.release scribe claim
        }

/// Make the picture or the reading that a page missed because its program was down (#594), streamed as a turn's is. The pen
/// is held meanwhile: a turn waits for it as for any picture.
let makeMissed (services: Services) (id: string) : HttpHandler =
    fun next ctx ->
        task {
            let! request = bodyOf<MissedRequest> ctx

            match request with
            | Some { Page = Some number
                     What = Some missed } when Store.exists services.Stories id ->
                let scribe = Scribe.forStory id

                match! claimDrawn services ctx scribe with
                | Error refusal -> return! refused refusal next ctx
                | Ok claim ->
                    try
                        match loadOpened services id with
                        | Error error -> return! problem 404 error next ctx
                        | Ok story ->
                            do!
                                Sse.stream ctx (fun emit ->
                                    Pictures.makeMissed
                                        services.Pictures
                                        services.Stories
                                        story
                                        number
                                        missed
                                        (fun () -> Scribe.release scribe claim)
                                        (forPlayers story.Pages emit))

                            return Some ctx
                    finally
                        Scribe.release scribe claim
            | Some { Page = Some _; What = Some _ } -> return! problem 404 $"no story '{id}'" next ctx
            | _ -> return! problem 400 "say which page, and what it missed" next ctx
        }

let endpoints (services: Services) =
    // Ids from URLs pass Replies.storyId first: 404 before any scribe or path.
    [ GET
          [ route "/api/tales" (listTales services)
            route "/api/creation" creation
            route "/api/stories" (listStories services)
            route "/api/unlisted-stories" (unlistedStories services)
            routef "/api/stories/%s/commands" (Replies.storyId (Quill.commands services.Stories))
            routef
                "/api/stories/%s/suggestions"
                (Replies.storyId (Suggest.suggestions services.Stories services.Backend services.Pictures))
            routef "/api/stories/%s/screen" (Replies.storyId (screen services))
            routef "/api/stories/%s/screen/notebook" (Replies.storyId (screenNotebook services))
            routef "/api/stories/%s/screen/arc" (Replies.storyId (screenArc services))
            routef "/api/stories/%s" (Replies.storyId (getStory services))
            routef "/api/stories/%s/book" (Replies.storyId (bindBook services))
            routef "/api/stories/%s/book.zip" (Replies.storyId (bookFolder services))
            route "/api/voice" (Voice.socket services.Voice) ]
      POST
          [ route "/api/stories" (createStory services)
            route "/api/stories/check" (checkBeginning services)
            route "/api/creation/roll" (Roll.roll services.Backend services.Pictures)
            route "/api/creation/brief" (Briefs.write services.Backend services.Pictures)
            route "/api/creation/brief/answer" (Briefs.answer services.Backend services.Pictures)
            routef "/api/stories/%s/commands/check" (Replies.storyId (Quill.check services.Stories))
            routef
                "/api/stories/%s/ask"
                (Replies.storyId (Questions.ask services.Stories services.Backend services.Pictures))
            routef "/api/stories/%s/counter" (Replies.storyId (Counter.look services.Stories))
            routef
                "/api/stories/%s/counter/portrait"
                (Replies.storyId (Counter.portrait services.Pictures services.Stories))
            routef "/api/stories/%s/counter/terms" (Replies.storyId (Counter.terms services.Stories))
            routef "/api/stories/%s/counter/offer" (Replies.storyId (Counter.offer services.Pictures services.Stories))
            routef "/api/stories/%s/counter/undo" (Replies.storyId (Counter.undo services.Pictures services.Stories))
            routef "/api/stories/%s/turns" (Replies.storyId (takeTurn services))
            routef "/api/stories/%s/undo" (Replies.storyId (undo services))
            routef "/api/stories/%s/missed" (Replies.storyId (makeMissed services))
            routef "/api/stories/%s/fork" (Replies.storyId (fork services))
            routef "/api/stories/%s/sequel" (Replies.storyId (beginSequel services)) ] ]

/// The only files /story-files serves: pictures and sound, by extension in any case. story.json, pages.jsonl and
/// anything else in a story folder are not served (no content type, and unknown types are refused).
let storyFileTypes =
    let types =
        dict
            [ ".png", "image/png"
              ".jpg", "image/jpeg"
              ".jpeg", "image/jpeg"
              ".webp", "image/webp"
              ".wav", "audio/wav"
              ".ogg", "audio/ogg"
              ".mp3", "audio/mpeg" ]

    Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider(
        Collections.Generic.Dictionary<string, string>(types, StringComparer.OrdinalIgnoreCase)
    )

/// Where new pages' pictures come from.
type PictureSource =
    /// None: pages are stored without pictures (`--comfy off`).
    | NoPictures
    /// ComfyUI at this address.
    | ComfyAt of Uri
    /// The fake engine's plate, after a pause scaled by the fake pace: page first, picture after, no GPU.
    | FakePlates

/// Who reads new pages aloud (#14).
type VoiceSource =
    /// None: pages are stored silent (`--voice off`).
    | NoVoice
    /// The voice sidecar at this address.
    | SidecarAt of Uri
    /// The fake engine's tone per sentence, at real time scaled by the fake pace: no GPU.
    | FakeVoice

/// Settings from the command line (`--urls http://127.0.0.1:5081`, `--fake`, `--comfy off`, `--voice off`) or the
/// environment (RPGGEN_URLS, RPGGEN_STORIES, RPGGEN_CHARACTERS, RPGGEN_FAKE_ENGINE=1, RPGGEN_FAKE_STORY, RPGGEN_FAKE_PACE, RPGGEN_COMFY,
/// RPGGEN_VOICE).
type Settings =
    {
        Urls: string
        StoriesFolder: string
        /// The character library's files (#330).
        CharactersFolder: string
        /// The folders of the campaign files (#515): ours, and the player's own, which the fake engine never reads.
        CampaignFolders: string list
        /// The folder of the region files (#516), the player's own; the fake engine has a made-up one.
        RegionsFolder: string
        /// The canned story folder, when the fake engine writes the pages.
        Fake: string option
        FakePace: float
        /// Where the real engine's model answers: LM Studio (127.0.0.1:1234), unless an address is given (a test's stub).
        Model: Llm.Settings
        /// Where new pages' pictures come from: ComfyUI for the real engine (127.0.0.1:8188), the fake plate for the
        /// fake one, unless an address is given; `off` turns them off.
        Pictures: PictureSource
        /// Who reads new pages aloud: the sidecar for the real engine (127.0.0.1:8766), the fake tone for the fake
        /// one, unless an address is given; `off` turns it off.
        Voice: VoiceSource
    }

let private environment (name: string) =
    Environment.GetEnvironmentVariable name
    |> Option.ofObj
    |> Option.filter (String.IsNullOrWhiteSpace >> not)

/// The http address in a setting's words; `example` helps whoever wrote it wrong.
let private addressIn (name: string) (example: string) (text: string) =
    match Uri.TryCreate(text.Trim(), UriKind.Absolute) with
    | true, NonNull address when address.Scheme = Uri.UriSchemeHttp || address.Scheme = Uri.UriSchemeHttps -> address
    | _ -> failwith $"{name}: '{text}' is not an http address (give one like {example})"

let settings (args: string array) (configuration: IConfiguration) =
    let setting (key: string) (variable: string) =
        configuration[key] |> Option.ofObj |> Option.orElse (environment variable)

    let fake =
        args |> Array.contains "--fake"
        || environment "RPGGEN_FAKE_ENGINE"
           |> Option.exists (fun value -> value = "1" || value.ToLowerInvariant() = "true")

    { Urls = setting "urls" "RPGGEN_URLS" |> Option.defaultValue "http://127.0.0.1:5080"
      // Fake pages never land in the real library unless asked for: the fake engine's default is .run/fake-stories.
      StoriesFolder =
        setting "stories" "RPGGEN_STORIES"
        |> Option.defaultValue (
            if fake then Path.Combine(repoRoot, ".run", "fake-stories") else Path.Combine(repoRoot, "stories")
        )
        |> Path.GetFullPath
      CharactersFolder =
        setting "characters" "RPGGEN_CHARACTERS"
        |> Option.defaultValue (
            if fake then
                Path.Combine(repoRoot, ".run", "fake-characters")
            else
                Path.Combine(repoRoot, "characters")
        )
        |> Path.GetFullPath
      CampaignFolders =
        [ Path.Combine(repoRoot, "campaigns")
          if not fake then
              Path.Combine(repoRoot, "worlds", "campaigns") ]
      RegionsFolder = if fake then Path.Combine(repoRoot, "tests", "worlds") else Path.Combine(repoRoot, "worlds")
      Fake =
        if fake then
            Some(
                setting "fake-story" "RPGGEN_FAKE_STORY"
                |> Option.defaultValue (Path.Combine(repoRoot, "tests", "fixtures", "silver-compass"))
            )
        else
            None
      FakePace =
        setting "fake-pace" "RPGGEN_FAKE_PACE"
        |> Option.bind (fun text ->
            match Double.TryParse(text, Globalization.CultureInfo.InvariantCulture) with
            | true, pace -> Some pace
            | _ -> None)
        |> Option.defaultValue 1.0
      Model =
        match setting "model" "RPGGEN_MODEL" with
        | Some text ->
            { Llm.defaults with
                Endpoint = string (addressIn "model" "http://127.0.0.1:1234/v1" text) }
        | None -> Llm.defaults
      Pictures =
        match setting "comfy" "RPGGEN_COMFY" with
        | Some text when text.Trim().ToLowerInvariant() = "off" -> NoPictures
        | Some text -> ComfyAt(addressIn "comfy" "http://127.0.0.1:8188, or off" text)
        | None -> if fake then FakePlates else ComfyAt Comfy.defaults.Address
      Voice =
        match setting "voice" "RPGGEN_VOICE" with
        | Some text when text.Trim().ToLowerInvariant() = "off" -> NoVoice
        | Some text -> SidecarAt(addressIn "voice" "http://127.0.0.1:8766, or off" text)
        | None -> if fake then FakeVoice else SidecarAt Speech.defaultAddress }

[<EntryPoint>]
let main args =
    RPGGen.Core.Cues.keepPatterns ()

    // Traces, model-call metrics and logs to the Aspire Dashboard (scripts/dev.ps1; OTLP on 127.0.0.1:4317 unless
    // OTEL_EXPORTER_OTLP_ENDPOINT says otherwise). With no dashboard running they are dropped.
    let viewer = Telemetry.endpointFromEnvironment () |> Option.defaultValue (Uri "http://127.0.0.1:4317")

    use _tracing = Telemetry.export "rpggen-server" viewer
    // After the export, so it stops first and the last metrics never wait for a reading.
    use _gpu = Gpu.gauge Gpu.used

    // `--fake` is a bare switch; the configuration's command-line reader wants `--key value` pairs.
    let builder = WebApplication.CreateBuilder(args |> Array.filter (fun arg -> arg <> "--fake"))
    // ASP.NET Core's own warnings and errors go there too (its console lines stay as they are).
    builder.Logging.AddFilter<OpenTelemetry.Logs.OpenTelemetryLoggerProvider>((null: string | null), LogLevel.Warning)
    |> Telemetry.exportLogs "rpggen-server" viewer

    let settings = settings args builder.Configuration

    Directory.CreateDirectory settings.StoriesFolder |> ignore
    let stories = Store.StoriesRoot settings.StoriesFolder

    // What a delete could not remove before the server stopped.
    for error in Store.finishDeletes stories do
        Log.write "Store" (Log.because "files of a deleted story are still there" error)

    Directory.CreateDirectory settings.CharactersFolder |> ignore
    let characters = CharacterStore.LibraryRoot settings.CharactersFolder

    // The DM screen (#212): each page's run's spans, recorded in its story's calls.jsonl.
    use _screen = DmScreen.listen stories (Log.write "DM screen")

    // Whose card in the character library says how they sound (#654).
    let ownVoice = CharacterStore.voice characters
    let hasVoice = ownVoice >> Option.isSome

    // The backend, the plot step (#30) and who speaks a page's quotes (#46).
    let plots calls = Plots.recorder calls stories (Log.write "Notebook")

    let campaigns, unread = CampaignStore.all settings.CampaignFolders

    for file in unread do
        let reasons = String.concat "; " file.Reasons
        Log.started $"Campaigns: {file.File} is left out: {reasons}"

    let known, unread = RegionStore.openings settings.RegionsFolder

    for file in unread do
        Log.started $"Known lands: {file.File} is left out: {file.Reason}"

    let written, plotter, plotCalls, who =
        match settings.Fake with
        | None ->
            let backend, calls, who =
                Backend.live
                    settings.Model
                    campaigns
                    known
                    (CampaignStore.published settings.RegionsFolder)
                    (libraryOf characters (RegionStore.foes settings.RegionsFolder))
                    hasVoice

            backend, plots calls, calls, who
        | Some folder ->
            match FakeEngine.load folder with
            | Ok canned ->
                Log.started $"Fake engine: canned pages from {folder} (pace {settings.FakePace}); no model calls."

                FakeEngine.createWith campaigns known canned.Header.Title canned.Pages settings.FakePace,
                // The real notes take some seconds: a moment here too, so that a turn sent meanwhile is seen to wait.
                (fun header pages writing ->
                    task {
                        do! Task.Delay(TimeSpan.FromSeconds settings.FakePace)
                        let notes header pages = plots FakeEngine.plotter header pages writing

                        let planning () =
                            writing ()
                            Task.Delay(TimeSpan.FromSeconds(12.0 * settings.FakePace))

                        return! FakeEngine.closing stories planning notes header pages
                    }),
                FakeEngine.plotter,
                Voice.fakeWho hasVoice
            | Error error -> failwith $"fake engine: {error}"

    let things = Keepsakes.bench (not settings.Pictures.IsNoPictures)

    let pictures, faceArtist =
        match settings.Pictures with
        | NoPictures -> Pictures.none (), None
        | ComfyAt address ->
            Log.started
                $"Pictures: ComfyUI at {address} (each page is shown first; its picture follows, or is logged as missing)."

            // The model says what each picture shows (#662); a canned page's shot is its own.
            let describe =
                match settings.Fake with
                | None -> SceneStep.describer (new Net.Http.HttpClient()) settings.Model
                | Some _ -> Illustrate.asWritten

            let pages, covers, portraits, faces = Pictures.comfy describe stories address

            Pictures.engraver pages (Log.write "Pictures")
            |> Pictures.withCovers covers
            |> Pictures.withPortraits portraits,
            Some faces
        | FakePlates ->
            Log.started
                "Pictures: the fake plate, a few seconds after each page, and a fake cover after a story's first (no GPU)."

            let pause = TimeSpan.FromSeconds(8.0 * settings.FakePace)

            Pictures.engraver (Pictures.fake stories pause) (Log.write "Pictures")
            |> Pictures.withCovers (Pictures.fakeCover stories pause)
            |> Pictures.withPortraits (Pictures.fakePortrait stories pause),
            Some(Pictures.fakeFace pause)

    // The rolling chronicle (#29): after each stored page (behind its picture), an entry when one is due.
    let pictures =
        pictures
        |> Pictures.withChronicler (Chronicles.recorder written.Chronicle stories (Log.write "Chronicle"))

    // The DM's notebook (#30): after each stored page, last of all.
    let pictures =
        pictures
        |> Pictures.withPlotter plotter
        |> Pictures.withLastResort (Plots.lastResort plotCalls stories (Log.write "Notebook"))

    let voice =
        match settings.Voice with
        | NoVoice -> Voice.silent ()
        | SidecarAt address ->
            Log.started
                $"Voice: the sidecar at {address}, after each page's picture (a page it cannot read stays silent; the reason is logged)."

            // No timeout of its own: Voice.sentenceDeadline bounds each sentence.
            let http = new Net.Http.HttpClient(Timeout = Threading.Timeout.InfiniteTimeSpan)
            Voice.start (Speech.sidecar http address) who stories (Log.write "Voice")
        | FakeVoice ->
            Log.started "Voice: a fake tone for each sentence (no GPU)."
            Voice.start (Voice.fake settings.FakePace) who stories (Log.write "Voice")

    let voice = Voice.withOwn ownVoice voice

    // Push-to-talk (#45): the same sidecar as the voice hears the reader; `--voice off` turns both off.
    let ears =
        match settings.Voice with
        | NoVoice -> None
        | SidecarAt address -> Some(Dictation.sidecar (new Net.Http.HttpClient()) address)
        | FakeVoice -> Some Dictation.fake

    let services =
        { Stories = stories
          Characters = characters
          Backend = written
          Pictures =
            pictures
            |> Pictures.withMade (fun id pages ->
                CharacterStore.carryToMade (Log.write "Characters") characters stories id pages
                Keepsakes.turnTo things id)
            |> Pictures.withVoice voice
          Voice = voice }

    builder.Services.AddGiraffe() |> ignore

    builder.Services.AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options))
    |> ignore

    // The shared music library (#47): `RPGGen.Eval music draw` and the maker fill it; the fake engine has placeholder
    // tones. The maker (#320) makes a clip the reader asked for while no request needs the GPU.
    let music, composer =
        let folder = RPGGen.Engine.Music.libraryFolder repoRoot

        match settings.Fake, settings.Pictures with
        | Some _, _ -> Music.FakeTones, None
        | None, ComfyAt address -> Music.Library folder, Some(NewMusic.comfy voice address folder (Log.write "Music"))
        | None, _ -> Music.Library folder, None

    // The same maker paints the character library's missing portraits (#634): one thing at a time in the quiet.
    let easel: Faces.Easel option =
        faceArtist
        |> Option.map (fun artist ->
            let log = Log.write "Between turns"
            let noClip: NewMusic.Composer = fun _ _ _ -> Task.FromResult(NewMusic.Failed "there is no composer")

            let wanted = Collections.Concurrent.ConcurrentDictionary<string, unit>()

            { Maker =
                NewMusic.maker (composer |> Option.defaultValue noClip) log
                // The things of the tale being played come before the library's faces.
                |> NewMusic.withPainter (fun idle ct ->
                    task {
                        match! Keepsakes.painter stories voice artist things log idle ct with
                        | None -> return! Faces.painter characters voice artist wanted.ContainsKey log idle ct
                        | made -> return made
                    })
              Wanted = wanted })

    let maker = easel |> Option.map _.Maker
    maker |> Option.iter (fun maker -> things.Asked.Publish.Add(fun () -> NewMusic.seekFaces maker))

    // The sketches of the character form, kept beside the library, never in it. The fake plates have a folder of their own: a
    // sketch is found by its look, and a real server must not take a fake one.
    let desk: Sketches.Desk option =
        faceArtist
        |> Option.map (fun artist ->
            let folder =
                match settings.Pictures with
                | FakePlates -> "fake-sketches"
                | NoPictures
                | ComfyAt _ -> "sketches"

            { Folder = Path.Combine(repoRoot, ".run", folder)
              Artist = artist
              Engraver = services.Pictures
              Log = Log.write "Characters" })

    // The voices of the character form, kept beside the library until a save. The fake engine has a folder of its own.
    let takes: VoiceTakes.Desk =
        let folder =
            match settings.Voice with
            | FakeVoice -> "fake-voice-takes"
            | NoVoice
            | SidecarAt _ -> "voice-takes"

        { Folder = Path.Combine(repoRoot, ".run", folder)
          Voice = voice
          Log = Log.write "Characters" }

    // Is the storyteller's model there? The page asks before a word is typed.
    let look: Storyteller.Look =
        match settings.Fake with
        | Some _ -> fun _ -> Task.FromResult Llm.Ready
        | None ->
            let http = new Net.Http.HttpClient()
            fun ct -> Llm.readiness http settings.Model ct

    let app = builder.Build()
    app.UseWebSockets() |> ignore
    // Ahead of everything another site could start, change or read (#305, #460).
    CrossSite.guard app |> ignore
    Storyteller.guard look app |> ignore
    maker |> Option.iter (fun maker -> NewMusic.giveWay maker app |> ignore)
    let web = Path.Combine(repoRoot, "web")
    let files = new PhysicalFileProvider(web)
    app.UseDefaultFiles(DefaultFilesOptions(FileProvider = files)) |> ignore
    // The page's files change with every tsc build: always revalidate (cheap on 127.0.0.1), never serve stale scripts.
    app.UseStaticFiles(
        StaticFileOptions(
            FileProvider = files,
            OnPrepareResponse = fun context -> context.Context.Response.Headers.CacheControl <- "no-cache"
        )
    )
    |> ignore
    // Story assets (Phase 3 images, Phase 4 audio) by their page-relative path: /story-files/<id>/<path>. Revalidated
    // too: a torn-out page's replacement reuses its picture's path (pages/<n>.png). Pictures and sound only: the
    // story's own files (story.json with the dice seed, pages.jsonl with the DM's notebook) are never served.
    app.UseStaticFiles(
        StaticFileOptions(
            FileProvider = new PhysicalFileProvider(settings.StoriesFolder),
            RequestPath = PathString "/story-files",
            ContentTypeProvider = storyFileTypes,
            OnPrepareResponse = fun context -> context.Context.Response.Headers.CacheControl <- "no-cache"
        )
    )
    |> ignore

    // The library's portraits (#330): pictures only, never a character's file.
    app.UseStaticFiles(
        StaticFileOptions(
            FileProvider = new PhysicalFileProvider(settings.CharactersFolder),
            RequestPath = PathString "/character-files",
            ContentTypeProvider = storyFileTypes,
            OnPrepareResponse = fun context -> context.Context.Response.Headers.CacheControl <- "no-cache"
        )
    )
    |> ignore

    app
        .UseRouting()
        .UseGiraffe(
            endpoints services
            @ Storyteller.endpoints look
            @ [ GET [ routef "/api/stories/%s/things" (storyId (Keepsakes.list stories things)) ]
                POST
                    [ routef
                          "/api/stories/%s/delete"
                          (storyId (
                              deleteStory services (fun id ->
                                  Pictures.forget services.Pictures id
                                  Keepsakes.forget things id)
                          ))
                      routef "/api/stories/%s/things/%s/paint" (Keepsakes.again stories things)
                      routef "/api/stories/%s/things/%s/handle" (PackMenu.handle services.Pictures stories) ] ]
            @ Characters.endpoints characters stories easel desk takes
            @ Dictation.endpoints ears (Log.write "Dictation")
            @ Music.endpoints music (composer |> Option.bind (fun _ -> maker))
        )
    |> ignore

    maker |> Option.iter NewMusic.seekFaces

    app.Run(settings.Urls)
    0
