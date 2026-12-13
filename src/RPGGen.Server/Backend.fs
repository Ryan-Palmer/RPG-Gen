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

/// What a new story begins from: one of the backend's tales, or a world written in the new-story wizard, with the art
/// style preset chosen there (#10; an `Illustrate.styles` key, already checked; None: the bible's own ArtStyle).
type Beginning =
    | FromTale of key: string
    | Written of Setup.OpeningSpec * style: string option

/// The art style preset a new story's header keeps (#10): the wizard's pick; a tale draws in its bible's style.
let styleOf (beginning: Beginning) =
    match beginning with
    | Written(_, style) -> style
    | FromTale _ -> None

type Backend =
    {
        /// The tales a new story can begin from; the first is the default.
        Tales: Tale list
        /// Write the opening page (page 0) of a new story, given the story's header.
        Opening: Beginning -> StoryHeader -> Emit -> CancellationToken -> Task<Result<Page, string>>
        /// Write the next page from the player's input, given the story so far.
        Turn: StoryHeader -> Page list -> string -> Emit -> CancellationToken -> Task<Result<Page, string>>
        /// Three moves for a hesitating reader (#43), from the suggester's prompt (Suggest.prompt: the players' view
        /// only). Never stored.
        Suggest: string -> CancellationToken -> Task<Result<Schema.Suggestions, string>>
        /// The DM's answer to a player's question between pages (#120), given the asker's schema (Schema.tableReply) and
        /// prompt (Questions.prompt: the players' view only). The route settles and stores it (Ask.settle,
        /// Store.appendAside); no time passes.
        Ask: string -> string -> CancellationToken -> Task<Result<Schema.TableAnswer, string>>
        /// A new world and party for the wizard's form from the world roller's prompt (#42: Prompts.rollWorldUser over the
        /// reader's line). Never stored; Core checks it like any written world.
        RollWorld: string -> CancellationToken -> Task<Result<Creation.WorldChoice, string>>
        /// The chronicler's answer (#29) to its prompt (Prompts.chronicleUser: what the players have read). The server
        /// asks after a stored page when an entry is due (Chronicles.record) and stores it (Store.appendChronicle).
        Chronicle: string -> CancellationToken -> Task<Result<Schema.ChronicleReply, string>>
    }

let tale (key: string) (spec: Setup.OpeningSpec) =
    { Key = key
      Title = spec.Bible.Title
      Genre = spec.Bible.Genre
      Party = spec.Party |> List.map _.Name }

/// The sample openings, in the order the library shows them (until the new-story wizard exists).
let private samples =
    [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ]

/// The real pipeline against LM Studio, and its plot step's calls when `pacing` is on (#30: the DM's notebook; off,
/// there is no plot step). `failForward` adds the fail-forward note on a failed roll, with or without the notebook;
/// with both off every request is as before. `memo`: with retrieval on (#31), the shelf its vectors are kept on
/// (Store.shelf); None is off, and then no embedding call is made. Also returns the recaller, for the step that
/// embeds each stored page's memories (Memories.recorder).
let liveWith (pacing: bool) (failForward: bool) (memo: Recall.Shelf option) =
    let http = Cassette.httpClient Cassette.Live

    let recaller =
        memo
        |> Option.map (fun shelf ->
            ({ Embedder = Recall.embedder http Llm.defaults Recall.model
               Model = Recall.model
               Shelf = shelf
               Settings = Recall.defaults }
            : Recall.Recaller))

    let engine =
        { Pipeline.create http Llm.defaults with
            Notebook = pacing
            FailForward = failForward
            Recall = recaller }

    // Each page that begins a chapter is titled by the model (#113); any failure leaves the code-made name.
    let titler = Pipeline.titleChapter engine

    { Tales = samples |> List.map (fun (key, spec) -> tale key spec)
      Opening =
        ChapterTitles.opening titler (fun beginning _ emit ct ->
            match beginning with
            | Written(spec, _) -> Pipeline.opening engine spec emit ct
            | FromTale key ->
                match samples |> List.tryFind (fun (candidate, _) -> candidate = key) with
                | Some(_, spec) -> Pipeline.opening engine spec emit ct
                | None -> Task.FromResult(Error $"no tale '{key}'"))
      Turn = ChapterTitles.turn titler (Pipeline.turn engine)
      Suggest = Pipeline.suggest engine
      Ask = Pipeline.ask engine
      RollWorld = Pipeline.rollWorld engine
      Chronicle = Pipeline.chronicle engine },
    (if pacing then Some(Pipeline.plotter engine) else None),
    recaller

/// The real pipeline against LM Studio; pacing, fail forward and retrieval off.
let live () =
    let backend, _, _ = liveWith false false None
    backend
