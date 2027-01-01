/// The committed canned story (tests/fixtures/silver-compass): nine pages of a real smoke run, used by the fake
/// engine and the Playwright tests.
module RPGGen.Server.Tests.Fixture

open System
open System.IO
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let folder = Path.Combine(Program.repoRoot, "tests", "fixtures", "silver-compass")

let story: Store.Story =
    match FakeEngine.load folder with
    | Ok story -> story
    | Error error -> failwith error

/// A page's words that name everybody it brings: whom no page names is a stranger (#582).
let naming (events: Event list) =
    events
    |> List.choose (fun event ->
        match event with
        | CharacterCreated person -> Some $"Here is {person.Name}."
        | _ -> None)
    |> String.concat " "

/// A character library with nobody in it (#330): a folder that is never made.
let noCharacters = CharacterStore.LibraryRoot(Path.Combine(Program.repoRoot, ".run", "no-characters"))

/// A stories folder of its own, deleted when it goes out of scope.
type Stories() =
    let folder = Path.Combine(Path.GetTempPath(), $"rpggen-server-tests-{Guid.NewGuid():N}")

    member _.Root = Store.StoriesRoot folder

    interface IDisposable with
        member _.Dispose() =
            if Directory.Exists folder then
                Directory.Delete(folder, true)

    /// `use` in a `testTask` asks for this one.
    interface IAsyncDisposable with
        member this.DisposeAsync() =
            (this :> IDisposable).Dispose()
            ValueTask.CompletedTask

/// Store a story with `pages`.
let store (stories: Store.StoriesRoot) (header: StoryHeader) (pages: Page list) =
    Expect.isOk (Store.create stories header) "created"

    for page in pages do
        Expect.isOk (Store.append stories header.Id page) $"page {page.Number}"

/// Store the canned story under an id of its own (scribes are per id and live as long as the process): the id.
let storeCanned (stories: Store.StoriesRoot) =
    let id = $"canned-{Guid.NewGuid():N}"
    store stories { story.Header with Id = id } story.Pages
    id

/// A backend nothing should ask: a test gives it the calls it expects.
let unused: Backend.Backend =
    { Tales = []
      Lands = []
      WithHeroes = fun _ _ -> Error [ "no tales" ]
      Opening = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Turn = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Suggest = fun _ _ -> Task.FromResult(Error "not used")
      Builder = FakeEngine.builder (fun _ -> Task.CompletedTask)
      RollWorld = fun _ _ -> Task.FromResult(Error "not used")
      WithLocals = fun _ _ beginning -> beginning
      Chronicle = fun _ _ -> Task.FromResult(Error "not used")
      Ask = fun _ _ _ -> Task.FromResult(Error "not used") }

/// The server's services with `backend`, and neither pictures nor voice.
let services (stories: Store.StoriesRoot) (backend: Backend.Backend) : Program.Services =
    { Stories = stories
      Characters = noCharacters
      Backend = backend
      Pictures = Pictures.none ()
      Voice = Voice.silent () }

/// The bound book's HTML from `id` to the next section.
let section (id: string) (html: string) =
    let start = html.IndexOf $"id=\"{id}\""
    Expect.isGreaterThanOrEqual start 0 $"section {id} is in the book"
    let next = html.IndexOf("<section", start)
    if next < 0 then html.Substring start else html.Substring(start, next - start)

/// A DM's notebook (#30) whose every line of text holds `mark`, with those lines: the leak tests look for them.
let hiddenNotebook (mark: string) : DmNotebook * string list =
    let line (name: string) = $"{mark}-{name}"
    let who = story.World.Party.Head

    { Secrets =
        [ { Truth = line "truth"
            Clues =
              [ { Text = line "clue"
                  Site = Anywhere(line "site")
                  FoundOn = None } ]
            EarnedOn = None
            ToldOn = None } ]
      Agendas = Map [ who, line "agenda" ]
      Clocks =
        [ { Name = line "clock"
            Owner = None
            Steps = [ line "step" ]
            Filled = 0
            Stopped = false } ]
      Scene =
        Some
            { Question = line "question"
              Endings = [ line "ending" ]
              Began = 0 }
      Pending = [ Meanwhile(line "meanwhile"); Complication(Some(line "complication")); SceneOver(line "over") ]
      Danger =
        Some
            { Foe = who
              Stage = DangerStage.Warned 1 } },
    [ "truth"
      "clue"
      "site"
      "agenda"
      "clock"
      "step"
      "question"
      "ending"
      "meanwhile"
      "complication"
      "over" ]
    |> List.map line
