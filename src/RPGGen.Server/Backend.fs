/// What writes pages: the real pipeline (model calls) or the fake engine (canned pages, no GPU).
/// Both stream the same `Pipeline.TurnEvent`s, so the server's SSE, scribe and store paths are identical.
module RPGGen.Server.Backend

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

type Emit = Pipeline.TurnEvent -> unit

type Backend =
    { /// A new story's title (written to its header before the opening page exists).
      Title: string
      /// Write the opening page (page 0) of a new story, given its header.
      Opening: StoryHeader -> Emit -> CancellationToken -> Task<Result<Page, string>>
      /// Write the next page from the player's input, given the story so far.
      Turn: StoryHeader -> Page list -> string -> Emit -> CancellationToken -> Task<Result<Page, string>> }

/// The real pipeline against LM Studio, opening with the sample spec until the new-story wizard exists.
let live () =
    let engine = Pipeline.create (Cassette.httpClient Cassette.Live) Llm.defaults

    { Title = Samples.compass.Bible.Title
      Opening = fun _ -> Pipeline.opening engine Samples.compass
      Turn = Pipeline.turn engine }
