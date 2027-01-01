/// What writes pages: the real pipeline (model calls) or the fake engine (canned pages, no GPU).
/// Both stream the same `Shared.TurnEvent`s, so the server's SSE, scribe and store paths are identical.
module RPGGen.Server.Backend

open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

type Emit = Shared.TurnEvent -> unit

/// A tale a new story can begin from (the library's "begin a new tale" cards).
type Tale =
    {
        Key: string
        Title: string
        Genre: string
        Party: string list
        /// The known world that it is a land of, from the player's own files (#516). None: a tale of ours.
        World: string option
    }

/// What a new story begins from: one of the backend's tales, or a world written in the new-story wizard, with the art
/// style preset chosen there (#10; an `Illustrate.styles` key, already checked; None: the bible's own ArtStyle), or a
/// closed book's world and party (#223), drawn in that book's style; or a campaign's page 0 with heroes of the player's own
/// (#577).
type Beginning =
    | FromTale of key: string
    | Written of Setup.OpeningSpec * style: string option
    | NextBook of Sequel.Sequel * style: string option
    | Planned of Event list

/// The art style preset a new story's header keeps (#10): the wizard's pick, or the earlier book's; a tale draws in its
/// bible's style.
let styleOf (beginning: Beginning) =
    match beginning with
    | Written(_, style)
    | NextBook(_, style) -> style
    | FromTale _
    | Planned _ -> None

type Backend =
    {
        /// The tales a new story can begin from; the first is the default.
        Tales: Tale list
        /// Our lands (docs/design/somewhere-new.md) and the known ones, one of which a surprise begins in. Ours are never
        /// sent to the page: their names are first read as the book opens.
        Lands: Tale list
        /// The tale or land with this key, with these heroes in place of its own (#577); or every reason why not.
        WithHeroes: string -> Setup.PcSpec list -> Result<Beginning, string list>
        /// A new story's beginning with the library's people of its land (`withLocals`), by the story's seed (#640).
        WithLocals: (unit -> CharacterLibrary.LibraryCharacter list) -> uint64 -> Beginning -> Beginning
        /// Write the opening page (page 0) of a new story, given the stories already told in its world (#482; a next book
        /// has its own way) and the story's header.
        Opening: Beginning -> Sequel.Told -> StoryHeader -> Emit -> CancellationToken -> Task<Result<Page, string>>
        /// Write the next page from what the player sent, given the story so far, or ask them first (#224).
        Turn:
            StoryHeader
                -> Page list
                -> Shared.PlayerTurn
                -> Emit
                -> CancellationToken
                -> Task<Result<Shared.Turned, string>>
        /// Three moves for a hesitating reader (#43), from the suggester's prompt (Suggest.prompt: the players' view
        /// only). Never stored.
        Suggest: string -> CancellationToken -> Task<Result<Schema.Suggestions, string>>
        /// The DM's answer to a player's question between pages (#120), given the asker's schema (Schema.tableReply) and
        /// prompt (Questions.prompt: the players' view only). The route settles and stores it (Ask.settle,
        /// Store.appendAside); no time passes.
        Ask: string -> string -> CancellationToken -> Task<Result<Schema.TableAnswer, string>>
        /// A new world and party for the wizard's form from the world roller's prompt (#42: TablePrompts.rollWorldUser over the
        /// reader's line). Never stored; Core checks it like any written world.
        RollWorld: string -> CancellationToken -> Task<Result<Creation.WorldChoice, string>>
        /// The quest builder's calls (#222: BriefStep, before a story begins). Never stored.
        Builder: BriefStep.Builder
        /// The chronicler's answer (#29) to its prompt (TablePrompts.chronicleUser: what the players have read). The server
        /// asks after a stored page when an entry is due (Chronicles.record) and stores it (Store.appendChronicle).
        Chronicle: string -> CancellationToken -> Task<Result<Schema.ChronicleReply, string>>
    }

/// A hero on a tale's card: "Mira (rogue)" (#596).
let onCard (name: string) (classKey: string) = $"{name} ({classKey})"

let tale (key: string) (spec: Setup.OpeningSpec) =
    { Key = key
      Title = spec.Bible.Title
      Genre = spec.Bible.Genre
      Party = spec.Party |> List.map (fun hero -> onCard hero.Name hero.Class)
      World = None }

/// The sample openings, in the order the library shows them (until the new-story wizard exists).
let private samples =
    [ "compass"; "bell"; "greyhollow" ] |> List.map (fun key -> key, Samples.ready[key])

/// Our lands as tales, by their keys in `Lands.openings`.
let lands = Lands.openings |> Map.toList |> List.map (fun (key, spec) -> tale key spec)

/// A known land as a tale (#516): the player picks it by its name, or a surprise draws it.
let knownTale (known: RegionStore.KnownOpening) =
    { tale $"land-{known.Id}" known.Spec with
        World = Some known.World }

/// A campaign as a tale (#515): its card has its name and its line, and nothing of the plot.
let campaignTale (ready: CampaignStore.Ready) =
    { tale $"campaign-{ready.Campaign.Id}" ready.Spec with
        Title = ready.Campaign.Name
        Genre = ready.Campaign.Line }

/// The campaign with this tale's key.
let campaignOf (campaigns: CampaignStore.Ready list) (key: string) =
    campaigns |> List.tryFind (fun ready -> (campaignTale ready).Key = key)

/// The opening of a tale or a land, by its key.
let openingOf (known: RegionStore.KnownOpening list) (key: string) : Result<Setup.OpeningSpec, string> =
    samples
    @ Map.toList Lands.openings
    @ (known |> List.map (fun land -> (knownTale land).Key, land.Spec))
    |> List.tryFind (fun (candidate, _) -> candidate = key)
    |> Option.map (fun (_, spec) -> Ok spec)
    |> Option.defaultValue (Error $"no tale '{key}'")

/// See Backend.WithHeroes. A tale or a land then begins as a world of the player's own does.
let withHeroes
    (campaigns: CampaignStore.Ready list)
    (known: RegionStore.KnownOpening list)
    (key: string)
    (heroes: Setup.PcSpec list)
    =
    match campaignOf campaigns key with
    | Some ready -> CampaignStore.withHeroes heroes ready |> Result.map Planned
    | None ->
        result {
            let! spec = openingOf known key |> Result.mapError List.singleton

            // As a campaign does (`Campaign.openingWith`): "we go to X" must not name a hero too.
            let places = spec.Bible.Title :: spec.StartName :: (spec.Nearby |> List.map _.Name)

            do!
                heroes
                |> List.filter (fun hero -> places |> List.exists (Slug.samePlace hero.Name))
                |> List.map (fun hero -> $"another name for {hero.Name}: this tale has one too like it already")
                |> function
                    | [] -> Ok()
                    | reasons -> Error reasons

            let spec = { spec with Party = heroes }
            let! _ = Setup.opening spec
            return Written(spec, None)
        }

/// A story that begins in a known land is given its people of the library (`Locals.settle`); any other, and one that nobody
/// fits, begins as it did. The library is read only for a known land.
let withLocals
    (known: RegionStore.KnownOpening list)
    (library: unit -> CharacterLibrary.LibraryCharacter list)
    (seed: uint64)
    (beginning: Beginning)
    =
    let spec =
        match beginning with
        | FromTale key -> openingOf known key |> Result.toOption
        | Written(spec, _) -> Some spec
        | NextBook _
        | Planned _ -> None

    spec
    |> Option.bind (fun spec ->
        known
        |> List.tryFind (fun opening -> spec.Land |> Option.exists (fun land -> land.Name = opening.Land.Name))
        |> Option.bind (fun opening ->
            let settled = Locals.settle seed opening.Land.Year (library ()) spec

            if settled = spec then
                None
            else
                Some(
                    match beginning with
                    | Written(_, style) -> Written(settled, style)
                    | _ -> Written(settled, None)
                )))
    |> Option.defaultValue beginning

/// The known lands as the acts of a story take them, each with its people of the library.
let private peopled (library: unit -> CharacterLibrary.LibraryCharacter list) (known: RegionStore.KnownOpening list) =
    known
    |> List.map (fun opening ->
        match opening.Spec.Land with
        | Some land ->
            { opening.Land with
                Joined = fun year taken rows -> Locals.join land year taken rows (library ()) }
        | None -> opening.Land)

/// The land that a surprise begins in: one that no saved story is told in, else the one told longest ago.
let surprise (rng: Rng) (stories: Store.StoriesRoot) (lands: Tale list) : Tale option =
    let key =
        lands |> List.map (fun land -> land.Key, land.Title) |> Lands.draw rng (Store.worldTitles stories)

    lands |> List.tryFind (fun land -> land.Key = key)

/// The real pipeline against LM Studio (`model`: where it answers), its plot step's calls (#30: the DM's notebook, always on in play) and who speaks a
/// page's quotes (#46).
let live
    (model: Llm.Settings)
    (campaigns: CampaignStore.Ready list)
    (known: RegionStore.KnownOpening list)
    (published: string list)
    (library: unit -> CharacterLibrary.LibraryCharacter list)
    =
    let http = Cassette.httpClient Cassette.Live

    let engine =
        { Shared.create http model with
            Published = published
            KnownLands = peopled library known }

    // Each page that begins a chapter is titled by the model (#113); any failure leaves the code-made name.
    let titler = TableCalls.titleChapter engine

    { Tales =
        (samples |> List.map (fun (key, spec) -> tale key spec))
        @ List.map campaignTale campaigns
        @ List.map knownTale known
      Lands = lands @ List.map knownTale known
      WithHeroes = withHeroes campaigns known
      WithLocals = withLocals known
      Opening =
        ChapterTitles.opening titler (fun beginning told header emit ct ->
            match beginning with
            | Written(spec, _) -> Pipeline.openingAfter engine header.Seed told spec emit ct
            | NextBook(sequel, _) -> Pipeline.sequel engine header.Seed sequel emit ct
            | Planned events -> Pipeline.campaign engine events emit ct
            | FromTale key ->
                match campaignOf campaigns key, openingOf known key with
                | Some ready, _ -> Pipeline.campaign engine ready.Events emit ct
                | None, Ok spec -> Pipeline.openingAfter engine header.Seed told spec emit ct
                | None, Error error -> Task.FromResult(Error error))
      Turn = ChapterTitles.turn titler (Pipeline.turnOrAsk engine)
      Suggest = TableCalls.suggest engine
      Ask = TableCalls.ask engine
      RollWorld = TableCalls.rollWorld engine
      Builder = BriefStep.builder engine
      Chronicle = TableCalls.chronicle engine },
    PlotStep.plotter engine,
    SideQuestions.voicedQuotes (SideQuestions.speakerOdds engine)
