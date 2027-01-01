/// What every pipeline step shares: the events a turn emits, the Engine of agents, and the odds-question helpers.
module RPGGen.Engine.Shared

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core

type TurnEvent =
    | Stage of name: string
    | Interpreted of actions: PlannedAction list
    | Rolled of text: string
    | Resolved of beat: string * summary: string * rejected: int * shot: Shot option
    | NarrationDelta of text: string
    | PageReady of Page
    /// The stored page's picture, drawn after its PageReady (the server's engraver; never from the pipeline itself).
    | PictureReady of Store.Picture
    /// A chronicle entry written after the stored page (#29; the server's background step, never the pipeline itself).
    | ChronicleReady of Store.ChronicleLine
    /// The DM asks the player first (#224): do they mean to ask `invites` to join the party? No page was written, and the
    /// turn is still theirs.
    | Questioned of question: string * invites: CharacterId option
    /// The words are put to the DM (docs/design/sheet-talk.md): no page was written. The reader's page asks the question
    /// (`/ask`) and sends the act, if any.
    | PutToDm of SheetTalk.PutToDm
    | Failed of error: string

/// What the player sent for a turn. `Answering`: the DM has asked about these words already (#224), so their page is
/// written; nobody is asked twice. `Invites`: whom the player chose to ask to join the party; None when they carried on.
/// `Toward`: the place that the map's button sets out for (#348); None for the player's own words.
type PlayerTurn =
    { Input: string
      Answering: bool
      Invites: CharacterId option
      Toward: LocationId option }

module PlayerTurn =
    /// Words sent for the first time.
    let first (input: string) =
        { Input = input
          Answering = false
          Invites = None
          Toward = None }

/// What a turn came to (#224): its page, or with nothing rolled and nothing to store the DM's question, or the player's own.
type Turned =
    | Written of Page
    | DmAsks of question: string * invites: CharacterId option
    | AsksDm of SheetTalk.PutToDm

/// The object copier's reply: for each actor, the object words copied from the player's text ("" for none).
type CopiedObject = { Actor: CharacterId; Words: string }

type CopiedObjects = { Objects: CopiedObject list }

/// The attack question's reply (#180, `AttackChoice`): whom, then what with; each an enum.
type AttackReply =
    { Target: AttackTargetId
      Weapon: WieldId }

/// Whether an act is the spell cast now, and on what (#333): people here, a thing or a place, or somebody who is not
/// here; or another deed than the cast, or the spell only named.
type CastAnswer =
    | OnPeople
    | OnThing
    | OnAbsent
    | OtherDeed
    | OnlyNamed

/// The cast question's reply (#333). `People` counts only with OnPeople.
type CastReply =
    { Answer: CastAnswer
      People: AttackTargetId list }

/// The power question's reply (#588). `People` counts only with a power.
type PowerReply =
    { Power: PowerId
      People: AttackTargetId list }

/// The target question's answer (#135): one id of everything here, or "none" (the enum is
/// `Obstacles.offered` plus `Obstacles.noTarget`).
type TargetReply = { Target: ObstacleId }

type Engine =
    {
        Interpreter: Llm.Agent
        /// The combat Interpreter (#99): the same job for one round of a fight, with its own instructions and schema.
        Orders: Llm.Agent
        ObjectCopier: Llm.Agent
        /// The attack question (#180): whom a party member's attack is aimed at, and what with.
        Attacker: Llm.Agent
        /// The cast question (#333): whether an act is a spell the player's words name, and whom it is cast on.
        Caster: Llm.Agent
        /// The power question (#588): which of a hero's spells and features an act is, told by its look, and on whom.
        Powers: Llm.Agent
        /// The name of a creature that a page tells of and nobody made (`WhomStep`).
        WhomNamer: Llm.Agent
        /// The target question (#135): what a check is made against, among the things and exits here.
        Targeter: Llm.Agent
        /// The reader (#263): whom the party asks for what, and whether the player's words tell the answer.
        Asked: Llm.Agent
        Resolver: Llm.Agent
        Narrator: Llm.Agent
        /// Three moves for a hesitating reader (#43); never part of a turn.
        Suggester: Llm.Agent
        /// A new world and party from one line (#42); never part of a story.
        WorldRoller: Llm.Agent
        /// The DM answering a player's question between pages (#120); never part of a turn.
        Asker: Llm.Agent
        /// A title for a chapter that has just begun (#113); never part of a turn's own calls.
        ChapterTitler: Llm.Agent
        /// The rolling chronicle (#29): the story so far re-told every few pages; never part of a turn's own calls.
        Chronicler: Llm.Agent
        /// The DM planning between pages (#30): secrets, clocks and scene questions; never part of a turn's own calls.
        Plotter: Llm.Agent
        /// The story arc's writer and reviser (#211): before the opening, at act breaks and on code's revision
        /// triggers; never part of a turn's own calls.
        ArcWriter: Llm.Agent
        /// The storyteller of the quest builder (#222), before a story begins.
        QuestBuilder: Llm.Agent
        /// The look writer (#243): the look of a place or thing the arc made, from what the players may know; in the
        /// plot step.
        Describer: Llm.Agent
        /// The look writer for a person (#258): how they look on any day.
        PersonDescriber: Llm.Agent
        /// What a letter, a note or a book says when a hero first reads it (docs/design/paper-read.md).
        WritingWriter: Llm.Agent
        /// For direct calls that need what the Agent Framework does not surface (logprobs: the roll check).
        Http: HttpClient
        Settings: Llm.Settings
        /// The DM's notebook (#30): the Resolver's turn-page request carries the notebook's note (NotebookPrompts.notebookNote).
        /// On in play and by default; `RPGGen.Eval run --no-notebook` is the head arm. With it off, or with an empty
        /// notebook, every request is as before.
        Notebook: bool
        /// The people of published stories, from the player's own files (#516): a plan for a known land that has one of them
        /// is drawn again.
        Published: string list
        /// The lands of the player's own files, where an act of a story that began in one of them can happen (#516).
        KnownLands: StoryLand list
    }

let create (http: HttpClient) (settings: Llm.Settings) =
    let client = Llm.chatClient http settings

    { Interpreter = Llm.agent client "interpreter" Prompts.interpreter 0.2f
      Orders = Llm.agent client "orders" Prompts.orders 0.2f
      ObjectCopier = Llm.agent client "objects" QuestionPrompts.objectCopier 0.0f
      Attacker = Llm.agent client "attacker" Prompts.attacker 0.0f
      Caster = Llm.agent client "caster" Prompts.caster 0.0f
      Powers = Llm.agent client "powers" Prompts.powers 0.0f
      WhomNamer = Llm.agent client "whomnamer" WhomPrompts.namer 0.0f
      Targeter = Llm.agent client "targets" Prompts.targeter 0.0f
      Asked = Llm.agent client "asked" AskedPrompts.reader 0.0f
      Resolver = Llm.agent client "resolver" Prompts.resolver 0.4f
      Narrator = Llm.agent client "narrator" Prompts.narrator 0.9f
      Suggester = Llm.agent client "suggester" TablePrompts.suggester 0.9f
      WorldRoller = Llm.agent client "worldroller" TablePrompts.worldRoller 0.9f
      Asker = Llm.agent client "asker" TablePrompts.asker 0.4f
      ChapterTitler = Llm.agent client "chaptertitler" TablePrompts.chapterTitler 0.6f
      // A runaway answer is cut at 800 tokens (the longest kept one seen was 470) and not asked for again: code writes
      // the entry (TableCalls.chronicleEntry), and the next turn is not kept waiting for it (#292).
      Chronicler =
        { Llm.agent client "chronicler" TablePrompts.chronicler 0.0f with
            MaxTokens = 800
            AsksAgain = false }
      Plotter = Llm.agent client "plotter" NotebookPrompts.plotter 0.8f
      ArcWriter = Llm.agent client "arcwriter" ArcPrompts.arcWriter 0.8f
      QuestBuilder = Llm.agent client "questbuilder" BriefPrompts.questBuilder 0.7f
      Describer = Llm.agent client "describer" LookPrompts.describer 0.7f
      PersonDescriber = Llm.agent client "persondescriber" LookPrompts.personDescriber 0.7f
      WritingWriter = Llm.agent client "writingwriter" WritingPrompts.writer 0.7f
      Http = http
      Settings = settings
      Notebook = true
      Published = []
      KnownLands = [] }

/// A step's result with its extra values carried inside the Ok, for `let!` in taskResult.
let withExtras (result, firstExtra, secondExtra) = result |> Result.map (fun value -> value, firstExtra, secondExtra)

/// A zero-second call record: a name in the page timings (like "restadded", "dckept", "command") for something that
/// was not a model call.
let marker (agent: string) : Llm.CallRecord =
    { Agent = agent
      Seconds = 0.0
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = false
      Salvaged = false
      Retried = None }

/// `count` zero-second markers named `agent`: a count kept in the page timings (#259: how often a net was asked, fired
/// or changed the outcome).
let markers (agent: string) (count: int) = List.replicate count (marker agent)

/// Sequential, in list order (one model, parallel 1): the call order is part of the cassette.
let inOrder (step: 'a -> Threading.Tasks.Task<'b>) (items: 'a list) =
    TaskSeq.ofList items |> TaskSeq.mapAsync step |> TaskSeq.toListAsync

/// A side question's odds as its span's `rpggen.odds` tag: "YES 0.82, NO 0.18".
let private oddsText (found: Map<string, float>) =
    found |> Map.toList |> List.map (fun (answer, odds) -> $"{answer} {odds:F2}") |> String.concat ", "

/// `Llm.runJson` for a question the page can do without: a call that throws (LM Studio gone away) is an Error, as an
/// unreadable reply is. A cancelled turn still stops.
let tryJson<'T> (agent: Llm.Agent) (schemaName: string) (schema: string) (prompt: string) (ct: CancellationToken) =
    task {
        try
            let! result, _, call = Llm.runJson<'T> agent schemaName schema prompt ct
            return result, call
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | error -> return Error error.Message, marker agent.Name
    }

/// A side question read from odds (Llm.firstWordOdds), in the span `spanOf` starts.
let private oddsIn (spanOf: string -> Telemetry.Span) (engine: Engine) agent rule question answers ct =
    task {
        // A direct HTTP call (not through the chat client), so its span is ours: the question and the odds.
        use span = spanOf agent
        span.Tag("rpggen.question", question)
        let! answerOdds, oddsCall = Llm.firstWordOdds engine.Http engine.Settings agent rule question answers ct

        match answerOdds with
        | Some found -> span.Tag("rpggen.odds", oddsText found)
        | None -> span.Fail "no odds"

        return answerOdds, oddsCall
    }

/// A side question read from odds.
let askOdds (engine: Engine) agent rule question answers (ct: CancellationToken) =
    oddsIn Telemetry.span engine agent rule question answers ct

/// `askOdds` for a question that holds the DM's secrets: a spoiler on the DM screen.
let askSecretOdds (engine: Engine) agent rule question answers (ct: CancellationToken) =
    oddsIn Telemetry.spoilerSpan engine agent rule question answers ct

/// A verdict for `untilShort` that no order's odds settle early: every order is asked.
let everyOrder (_: Map<string, float> option list) = true

/// Put a closed question in each option order, one at a time, and stop at the first whose odds alone do not hold: such an
/// order settles it (#326). `holds` must be a verdict that needs every order (Odds.allAtLeast, Odds.verdict), so that no
/// later order can turn a no into a yes. The answers of the orders asked.
let untilShort (holds: 'answer list -> bool) (put: 'order -> Threading.Tasks.Task<'answer * 'call>) orders =
    TaskSeq.ofList orders
    |> TaskSeq.mapAsync put
    |> TaskSeq.takeWhileInclusive (fun (answer, _) -> holds [ answer ])
    |> TaskSeq.toListAsync

/// A closed question of the engine's model, in `orders` until one is short (`untilShort`): each order's odds and call.
/// `wording` is the question for an order.
let askClosed (engine: Engine) agent rule words holds (wording: 'order -> string) (orders: 'order list) ct =
    orders |> untilShort holds (fun order -> askOdds engine agent rule (wording order) words ct)

/// A yes/no question in both option orders (QuestionPrompts.yesNoOrders), whatever the first says: the odds in each, None
/// where there were none.
let yesNoOdds (engine: Engine) agent rule (question: string list -> string) (ct: CancellationToken) =
    task {
        let! answers =
            askClosed engine agent rule [ "YES"; "NO" ] everyOrder question QuestionPrompts.yesNoOrders ct

        return answers |> List.map fst
    }

/// The first line of a failure, for the reader.
let firstLine (error: string) = error.Split('\n')[0]
