/// What writes pages: the real pipeline (model calls) or the fake engine (canned pages, no GPU).
/// Both stream the same `Pipeline.TurnEvent`s, so the server's SSE, scribe and store paths are identical.
module RPGGen.Server.Backend

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

type Emit = Pipeline.TurnEvent -> unit

/// A tale a new story can begin from (the library's "begin a new tale" cards).
type Tale =
    { Key: string
      Title: string
      Genre: string
      Party: string list }

type Backend =
    { /// The tales a new story can begin from; the first is the default.
      Tales: Tale list
      /// Write the opening page (page 0) of a new story from the tale with this key, given the story's header.
      Opening: string -> StoryHeader -> Emit -> CancellationToken -> Task<Result<Page, string>>
      /// Write the next page from the player's input, given the story so far.
      Turn: StoryHeader -> Page list -> string -> Emit -> CancellationToken -> Task<Result<Page, string>> }

let tale (key: string) (spec: Setup.OpeningSpec) =
    { Key = key
      Title = spec.Bible.Title
      Genre = spec.Bible.Genre
      Party = spec.Party |> List.map _.Name }

/// The sample openings, in the order the library shows them (until the new-story wizard exists).
let private samples =
    [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ]

/// The real pipeline against LM Studio.
let live () =
    let engine = Pipeline.create (Cassette.httpClient Cassette.Live) Llm.defaults

    { Tales = samples |> List.map (fun (key, spec) -> tale key spec)
      Opening =
        fun key _ emit ct ->
            match samples |> List.tryFind (fun (candidate, _) -> candidate = key) with
            | Some(_, spec) -> Pipeline.opening engine spec emit ct
            | None -> Task.FromResult(Error $"no tale '{key}'")
      Turn = Pipeline.turn engine }
