/// One page: Interpret (model) -> Mechanics (code) -> Resolve (model, one repair pass) -> Decide (code)
/// -> commit -> Narrate (model, streamed). Stage events go to `emit` as they happen (the server relays them
/// over SSE). The caller stores the returned page.
module RPGGen.Engine.Pipeline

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
    | Failed of error: string

/// The object copier's reply: for each actor, the object words copied from the player's text ("" for none).
type CopiedObject = { Actor: CharacterId; Words: string }

type CopiedObjects = { Objects: CopiedObject list }

/// The attack question's reply (#180, `AttackChoice`): whom, then what with; each an enum.
type AttackReply =
    { Target: AttackTargetId
      Weapon: WieldId }

/// The target question's answer (#135): one id of everything here, or "none" (the enum is
/// `Obstacles.offered` plus `Obstacles.noTarget`).
type TargetReply = { Target: ObstacleId }

/// How a page's picture cast is chosen (#183, docs/design/picture-cast.md): from the cast question's answer about each
/// person present outside the standing party, and the shot's names.
type CastRule =
    /// The question's answer alone (the run of 12 Dec, `20261212-025757-183-ask`).
    | QuestionOnly
    /// Drawn only when the question and the name match both say so (Ryan, 12 Dec: the play default until the tiebreak passed).
    | Both
    /// Both, and where the two disagree on a person, the tiebreak question decides (Prompts.castTiebreakQuestion;
    /// docs/design/picture-cast.md section 6). The play default since its gate passed (docs/evals.md "Tiebreaker",
    /// `20261212-111859-183-tie`, `20261212-112508-183-tie-confirm`).
    | Tiebreak

type Engine =
    {
        Interpreter: Llm.Agent
        /// The combat Interpreter (#99): the same job for one round of a fight, with its own instructions and schema.
        Orders: Llm.Agent
        ObjectCopier: Llm.Agent
        /// The attack question (#180): whom a party member's attack is aimed at, and what with.
        Attacker: Llm.Agent
        /// The target question (#135): what a check is made against, among the things and exits here.
        Targeter: Llm.Agent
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
        /// For direct calls that need what the Agent Framework does not surface (logprobs: the roll check).
        Http: HttpClient
        Settings: Llm.Settings
        /// Holly's worn-phrase note for the narrator (switchable for eval arms).
        WornNote: bool
        /// The DM's notebook (#30): the Resolver's turn-page request carries the notebook's note (Prompts.notebookNote).
        /// Off by default here (the Server turns it on unless `--pacing off`; Eval by `--notebook`); with it off, or
        /// with an empty notebook, every request is as before.
        Notebook: bool
        /// The fail-forward note (#30, Prompts.failNote) on a turn page with a failed roll. Off by default here and in
        /// the Server (`--fail-forward on`; Eval by `--fail-forward`).
        FailForward: bool
        /// The picture cast (#183, docs/design/picture-cast.md): after a page, ask the cast question about each person
        /// present outside the standing party, combine it with the name match by this rule (castChoice) and keep the
        /// choice on the page (`Page.Cast`). `Some Tiebreak` by default (its gate passed, 12 Dec); None asks nothing,
        /// `Page.Cast` is None and the picture keeps the name match.
        PictureCast: CastRule option
    }

let create (http: HttpClient) (settings: Llm.Settings) =
    let client = Llm.chatClient http settings

    { Interpreter = Llm.agent client "interpreter" Prompts.interpreter 0.2f
      Orders = Llm.agent client "orders" Prompts.orders 0.2f
      ObjectCopier = Llm.agent client "objects" Prompts.objectCopier 0.0f
      Attacker = Llm.agent client "attacker" Prompts.attacker 0.0f
      Targeter = Llm.agent client "targets" Prompts.targeter 0.0f
      Resolver = Llm.agent client "resolver" Prompts.resolver 0.4f
      Narrator = Llm.agent client "narrator" Prompts.narrator 0.9f
      Suggester = Llm.agent client "suggester" Prompts.suggester 0.9f
      WorldRoller = Llm.agent client "worldroller" Prompts.worldRoller 0.9f
      Asker = Llm.agent client "asker" Prompts.asker 0.4f
      ChapterTitler = Llm.agent client "chaptertitler" Prompts.chapterTitler 0.6f
      Chronicler = Llm.agent client "chronicler" Prompts.chronicler 0.0f
      Plotter = Llm.agent client "plotter" Prompts.plotter 0.8f
      Http = http
      Settings = settings
      WornNote = true
      Notebook = false
      FailForward = false
      PictureCast = Some Tiebreak }

let private narrate (engine: Engine) (prompt: string) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    task {
        use span = Telemetry.span "narrate"
        // With thinking off Gemma sometimes opens with a lone "thought" (Holly); drop it.
        let clean started (delta: string) =
            if started then
                delta
            else
                let trimmed = delta.TrimStart()

                if trimmed = "" then ""
                elif trimmed = "thought" || trimmed.StartsWith "thought\n" then trimmed.Substring(7).TrimStart()
                else trimmed

        // Text so far (newest first), the first token's time, whether the cap stopped it, and the total once the
        // stream finishes.
        let! parts, firstAt, capped, total =
            Llm.stream engine.Narrator prompt ct
            |> TaskSeq.fold
                (fun (parts: string list, firstAt: float option, capped: bool, total: float option) item ->
                    match item with
                    | Llm.Delta(text, at) ->
                        let firstAt = firstAt |> Option.orElse (Some at)

                        match clean (not parts.IsEmpty) text with
                        | "" -> parts, firstAt, capped, total
                        | delta ->
                            emit (NarrationDelta delta)
                            delta :: parts, firstAt, capped, total
                    | Llm.Capped _ -> parts, firstAt, true, total
                    | Llm.Finished seconds -> parts, firstAt, capped, Some seconds)
                ([], None, false, None)

        let record = total |> Option.map (Llm.streamRecord engine.Narrator.Name firstAt)
        let narration = String.Concat(List.rev parts).Trim()
        span.Tag("rpggen.narration", narration)
        firstAt |> Option.iter (fun first -> span.Tag("rpggen.first_text_seconds", first))

        // Neither is a page: a narration at the cap is a repetition loop, and an empty one tells nothing.
        if capped then
            let error =
                $"the storyteller ran past {Llm.maxProseDeltas} tokens without finishing (a repetition loop)"

            span.Fail error
            return Error error
        elif narration = "" then
            let error = "the storyteller wrote nothing"
            span.Fail error
            return Error error
        else
            return Ok(narration, record)
    }

/// A step's result with its extra values carried inside the Ok, for `let!` in taskResult.
let private withExtras (result, firstExtra, secondExtra) =
    result |> Result.map (fun value -> value, firstExtra, secondExtra)

let private seconds (stopwatch: Stopwatch) = Math.Round(stopwatch.Elapsed.TotalSeconds, 2)

/// The opening page: setup events from the spec, then the storyteller sets the scene.
let opening (engine: Engine) (spec: Setup.OpeningSpec) (emit: TurnEvent -> unit) (ct: CancellationToken) =
    taskResult {
        let total = Stopwatch.StartNew()
        use span = Telemetry.span "opening"
        span.Tag("rpggen.title", spec.Bible.Title)
        let! events = Setup.opening spec |> Result.mapError (fun errs -> String.Join("; ", errs))
        let world = Evolve.fold Evolve.empty events
        emit (Stage "narrating")
        let! narration, call = narrate engine (Prompts.openingUser (Prompts.stateSlice world [])) emit ct

        let page =
            { Number = 0
              Input = ""
              Actions = []
              Rolls = []
              Round = None
              Defaulted = None
              Requested = []
              Rejected = []
              Repaired = false
              Asides = None
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Cost = None
              Cast = None
              FirstOps = None
              FirstRejected = None
              Events = events
              Beat = ""
              Summary =
                $"""The story began at {spec.StartName} with {String.Join(" and ", spec.Party |> List.map _.Name)}."""
              Narration = narration
              Shot = None
              ImagePrompt = None
              Image = None
              Audio = None
              Timings =
                Map
                    [ "narrate", call |> Option.map _.Seconds |> Option.defaultValue 0.0
                      "narrate_first", call |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
                      "total", seconds total ] }

        emit (PageReady page)
        return page
    }

/// Sequential, in list order (one model, parallel 1): the call order is part of the cassette.
let private inOrder (step: 'a -> Threading.Tasks.Task<'b>) (items: 'a list) =
    TaskSeq.ofList items |> TaskSeq.mapAsync step |> TaskSeq.toListAsync

/// A side question read from odds (Llm.firstWordOdds).
let private askOdds (engine: Engine) agent rule question answers (ct: CancellationToken) =
    task {
        // A direct HTTP call (not through the chat client), so its span is ours: the question and the odds.
        use span = Telemetry.span agent
        span.Tag("rpggen.question", question)
        let! answerOdds, oddsCall = Llm.firstWordOdds engine.Http engine.Settings agent rule question answers ct

        match answerOdds with
        | Some found ->
            span.Tag(
                "rpggen.odds",
                found |> Map.toList |> List.map (fun (answer, odds) -> $"{answer} {odds:F2}") |> String.concat ", "
            )
        | None -> span.Fail "no odds"

        return answerOdds, oddsCall
    }

/// A yes/no side question in both option orders (Prompts.yesNoOrders), read from odds: the odds in each order, None
/// where there were none.
let private yesNoOdds (engine: Engine) agent rule (question: string list -> string) (ct: CancellationToken) =
    Prompts.yesNoOrders
    |> inOrder (fun order ->
        task {
            use span = Telemetry.span agent
            let asked = question order
            span.Tag("rpggen.question", asked)
            let! odds, _ = Llm.firstWordOdds engine.Http engine.Settings agent rule asked [ "YES"; "NO" ] ct

            if odds.IsNone then
                span.Fail "no odds"

            return odds
        })

/// The cast question (#183, docs/design/picture-cast.md): for each person present outside the standing party (sheet
/// order), "is this person in the picture?" in both orders. `odds` asks one question (yesNoOdds, or a fake in tests).
/// The chosen ids (Illustrate.chosenFrom; None when some odds are missing) and the seconds taken. Nobody to ask: no
/// call, Some [].
let castQuestion
    (odds:
        string -> (string list -> string) -> CancellationToken -> Threading.Tasks.Task<Map<string, float> option list>)
    (world: World)
    (shot: string)
    (ct: CancellationToken)
    =
    task {
        let clock = Diagnostics.Stopwatch.StartNew()

        let! answers =
            Illustrate.outsideParty world
            |> inOrder (fun character ->
                task {
                    let! answers =
                        odds
                            Prompts.castRule
                            (Prompts.castQuestion character.Name (Illustrate.looks character) shot)
                            ct

                    return character.Id, answers
                })

        return Illustrate.chosenFrom answers, clock.Elapsed.TotalSeconds
    }

/// The cast question against the engine's model.
let castOdds (engine: Engine) = fun rule question ct -> yesNoOdds engine "castcheck" rule question ct

/// The tiebreak (#183): for each person the question and the name match disagree on, the tiebreak question in both
/// orders, with everyone else present listed. A person is chosen on a mean YES share of at least 0.5; with no answer
/// the question's answer stands.
let private tiebreak odds (world: World) (shot: string) (asked: CharacterId list) (disputed: Character list) ct =
    disputed
    |> inOrder (fun (character: Character) ->
        task {
            let others =
                World.present world
                |> List.filter (fun other -> other.Id <> character.Id)
                |> List.map (fun other -> other.Name, Illustrate.looks other)

            let! answers =
                odds
                    Prompts.castTiebreakRule
                    (Prompts.castTiebreakQuestion character.Name (Illustrate.looks character) others shot)
                    ct

            return
                match Illustrate.chosenFrom [ character.Id, answers ] with
                | Some chosen -> character.Id, not chosen.IsEmpty
                | None -> character.Id, List.contains character.Id asked
        })

/// The picture's cast choice (#183): the cast question, then `rule` with the name match (Illustrate.namedOutside).
/// None when the question gave no answer: the page keeps the name match. The seconds taken, the tiebreak included.
let castChoice rule odds (world: World) (shot: string) (ct: CancellationToken) =
    task {
        let clock = Diagnostics.Stopwatch.StartNew()
        let! asked, _ = castQuestion odds world shot ct
        let named = Illustrate.namedOutside world shot

        let! chosen =
            match asked with
            | None -> Threading.Tasks.Task.FromResult None
            | Some ids ->
                let agreed = ids |> List.filter (fun id -> List.contains id named)

                match rule with
                | QuestionOnly -> Threading.Tasks.Task.FromResult(Some ids)
                | Both -> Threading.Tasks.Task.FromResult(Some agreed)
                | Tiebreak ->
                    task {
                        let disputed =
                            Illustrate.outsideParty world
                            |> List.filter (fun character ->
                                List.contains character.Id ids <> List.contains character.Id named)

                        let! decided = tiebreak odds world shot ids disputed ct
                        let kept = decided |> List.filter snd |> List.map fst

                        return
                            Illustrate.outsideParty world
                            |> List.map _.Id
                            |> List.filter (fun id -> List.contains id agreed || List.contains id kept)
                            |> Some
                    }

        return chosen, clock.Elapsed.TotalSeconds
    }

/// The ruling question for one action (#181, docs/design/rulings-questions.md), if a ruling may read it: an
/// Athletics contest, a no-roll act by someone holding a healing potion whose words name a potion or a drink, a
/// Medicine check with two or more dying here, Lay on Hands on someone Poisoned. Its rule, its options, its wording
/// for an option order, and how its odds (one per order) read as an answer.
/// `cure`: whether Lay on Hands is asked too. Play never asks it (Ryan, 12 Dec): the cure question failed the blind
/// set, so the words decide cure or heal as before; `RPGGen.Eval rulings --cure` still measures it.
let rulingQuestionWith (cure: bool) (world: World) (action: PlannedAction) =
    match
        Rulings.contestAsked world action,
        Rulings.drinkAsked world action,
        Rulings.tendAsked world action,
        (if cure then Rulings.cureAsked world action else None)
    with
    | Some(actor, loser), _, _, _ ->
        Some(
            Prompts.contestRule,
            Prompts.contestOptions actor.Name loser.Name,
            Prompts.contestQuestion action.Intent actor.Name loser.Name,
            Rulings.contestVerdict >> Option.map ContestAnswer
        )
    | _, Some(actor, potion), _, _ ->
        Some(
            Prompts.drinkRule,
            Prompts.drinkOptions actor.Name potion.Name,
            Prompts.drinkQuestion action.Intent actor.Name potion.Name,
            Rulings.drinkVerdict >> Option.map DrinkAnswer
        )
    | _, _, Some(healer, dying, words), _ ->
        Some(
            Prompts.tendRule,
            Prompts.tendOptions dying words,
            Prompts.tendQuestion action.Intent healer.Name,
            Rulings.tendVerdict words >> Option.map TendAnswer
        )
    | _, _, _, Some(paladin, touched) ->
        Some(
            Prompts.cureRule,
            Prompts.cureOptions touched.Name,
            Prompts.cureQuestion action.Intent paladin.Name touched.Name (touched.Hp.Current < touched.Hp.Max),
            Rulings.cureVerdict >> Option.map CureAnswer
        )
    | _ -> None

/// The ruling question play asks: contest, drink and stabilise; never cure (`rulingQuestionWith`).
let rulingQuestion (world: World) (action: PlannedAction) = rulingQuestionWith false world action


/// One ruling question asked (#181): the odds in each option order ("rulingcheck", Rulings verdicts), the answer if
/// they are clear in both, and the calls. None when no ruling reads this action.
let askRulingWith (cure: bool) (engine: Engine) (world: World) (action: PlannedAction) (ct: CancellationToken) =
    task {
        match rulingQuestionWith cure world action with
        | None -> return None
        | Some(rule, options, wording, read) ->
            let! answers =
                Prompts.rulingOrders options
                |> inOrder (fun order -> askOdds engine "rulingcheck" rule (wording order) (List.map fst options) ct)

            let odds = answers |> List.map fst
            return Some(odds, read odds, answers |> List.map snd)
    }

/// `askRulingWith` as play asks it: never cure.
let askRuling (engine: Engine) (world: World) (action: PlannedAction) (ct: CancellationToken) =
    askRulingWith false engine world action ct

/// The rulings' focused questions for a page's actions (#181), asked before the dice. An answer is kept only when
/// its odds are clear in both orders; otherwise the ruling's words decide, as before (any failure keeps the words).
/// Returns the answers and the calls.
let askRulings (engine: Engine) (world: World) (actions: PlannedAction list) (ct: CancellationToken) =
    task {
        let! asked =
            actions
            |> inOrder (fun action ->
                task {
                    let! found = askRuling engine world action ct

                    return
                        match found with
                        | None -> None, []
                        | Some(_, answer, calls) ->
                            answer |> Option.map (fun answer -> (action.Actor, action.Intent), answer), calls
                })

        let answers: RulingAnswers = asked |> List.choose fst |> Map.ofList
        return answers, asked |> List.collect snd
    }

/// The object check (Core/Objects.fs): the player gave the actor something nobody has. The words are copied by their
/// own call; inside the Interpreter the extra field shifted roll choices (DECISIONS 8 Dec). Returns the checked
/// actions and the calls (the copier, then the owner questions).
let private checkObjects
    (engine: Engine)
    (world: World)
    (input: string)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    task {
        let open' = actions |> List.filter (fun action -> not action.Kind.IsImpossible)

        let! copied, objectsCall =
            if open'.IsEmpty || not (Objects.mayCue input) then
                Threading.Tasks.Task.FromResult(Map.empty, None)
            else
                task {
                    use copySpan = Telemetry.span "objects"
                    let schema = Schema.forType<CopiedObjects>(Schema.Ids.ofWorld world)

                    let! copyResult, _, copyCall =
                        Llm.runJson<CopiedObjects>
                            engine.ObjectCopier
                            "CopiedObjects"
                            schema
                            (Prompts.objectsUser world input open')
                            ct

                    // A failed copy never refuses anything.
                    let words =
                        match copyResult with
                        | Ok reply ->
                            reply.Objects |> List.rev |> List.map (fun copy -> copy.Actor, copy.Words) |> Map.ofList
                        | Error _ -> Map.empty

                    copySpan.Tag(
                        "rpggen.objects",
                        words
                        |> Map.toList
                        |> List.map (fun (actor, said) -> $"{Id.character actor}: {said}")
                        |> String.concat "; "
                    )

                    return words, Some copyCall
                }

        let odds agent rule question answers = askOdds engine agent rule question answers ct

        // The owner question (8 Dec): when another character is named before the his/her/their/its in front of
        // the copied object, ask whose it is; someone else's thing ("borrow his oilskin coat") is not checked.
        // Every other copy is checked as before. Any failure keeps the check.
        let! owners =
            copied
            |> Map.toList
            |> List.filter (fun (actor, words) -> Objects.otherOwnerNamed world actor input words)
            |> inOrder (fun (actor, words) ->
                task {
                    let! answers =
                        Prompts.ownerOrders
                        |> inOrder (fun order ->
                            odds
                                "ownercheck"
                                Prompts.ownerRule
                                (Prompts.ownerQuestion world.Characters[actor].Name (Objects.bare words) input order)
                                [ "OWN"; "OTHER" ])

                    return actor, answers
                })

        let othersThings =
            owners
            |> List.filter (fun (_, answers) -> Objects.someoneElses (answers |> List.map fst))
            |> List.map fst
            |> Set.ofList

        let ownerCalls = owners |> List.collect (snd >> List.map snd)
        let copied = copied |> Map.filter (fun actor _ -> not (othersThings.Contains actor))

        let checkedActions =
            actions
            |> List.map (fun action ->
                if action.Kind.IsImpossible then
                    action
                else
                    match
                        Objects.checkAction
                            world
                            world.Characters[action.Actor]
                            input
                            action
                            (copied.TryFind action.Actor)
                    with
                    | Some reason -> { action with Kind = Impossible reason }
                    | None -> action)

        return checkedActions, Option.toList objectsCall @ ownerCalls
    }

/// The target question (#135, docs/design/sticky-dcs.md) for one action: for a skill or ability check, which of the
/// things and exits here it is made against, or none, as the check's `against`; any other action, or nothing here,
/// is returned as it is with no call. A failed call leaves the check with no target, as before #135. A step of its
/// own (with `Obstacles.settle` and `Obstacles.rolling` for the DC store), so another flow can reuse it (#178).
let askTarget (engine: Engine) (world: World) (input: string) (action: PlannedAction) (ct: CancellationToken) =
    task {
        match Obstacles.offered world action, action.Kind with
        | [], _ -> return action, None
        | offered, Check(reason, check, difficulty, advantage, _) ->
            use span = Telemetry.span "targets"
            let ids = offered |> List.map (_.Id >> Id.obstacle)

            let schema =
                Schema.forType<TargetReply>
                    { Schema.Ids.Empty with
                        Obstacles = ids @ [ Obstacles.noTarget ] }

            let! result, _, call =
                Llm.runJson<TargetReply>
                    engine.Targeter
                    "TargetReply"
                    schema
                    (Prompts.targetUser world input action offered)
                    ct

            let against =
                match result with
                | Ok reply -> Obstacles.tie offered (Id.obstacle reply.Target)
                | Error error ->
                    span.Fail error
                    None

            span.Tag("rpggen.target", against |> Option.map Id.obstacle |> Option.defaultValue Obstacles.noTarget)

            return
                { action with
                    Kind = Check(reason, check, difficulty, advantage, against) },
                Some call
        | _ -> return action, None
    }

/// `askTarget` for each action in order. Returns the actions and the calls.
let private askTargets
    (engine: Engine)
    (world: World)
    (input: string)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    task {
        let! answered = actions |> inOrder (fun action -> askTarget engine world input action ct)
        return answered |> List.map fst, answered |> List.choose snd
    }

/// Only party members act on the player's word (foes act on code's orders in a round).
let private partyOnly (world: World) (action: PlannedAction) =
    if not (world.Party |> List.contains action.Actor) then
        { action with
            Kind = Impossible "only the party acts on the player's word" }
    else
        action

/// The attack question (#180, docs/design/attack-questions.md) for one action: for a party member's attack
/// (`AttackChoice.asks`), whom it is aimed at (the people and creatures here, or NOBODY) and what it is made with (the
/// attacker's own weapons, IMPROVISED or UNARMED), as one small structured call; `AttackChoice.settle` applies the
/// answer. Any other action is returned as it is, with no call. A failed call keeps the Interpreter's attack, and
/// code's guards decide as before #180.
let askAttack (engine: Engine) (world: World) (input: string) (action: PlannedAction) (ct: CancellationToken) =
    task {
        if not (AttackChoice.asks world action) then
            return action, None
        else
            use span = Telemetry.span "attacker"
            let actor = world.Characters[action.Actor]

            let schema =
                Schema.forType<AttackReply>
                    { Schema.Ids.Empty with
                        AttackTargets = AttackChoice.offeredTargets world actor |> List.map (_.Id >> Id.character)
                        Wielded = AttackChoice.offeredWeapons world actor |> List.map (_.Id >> Id.item) }

            let! result, _, call =
                Llm.runJson<AttackReply> engine.Attacker "AttackReply" schema (Prompts.attackUser world input action) ct

            match result with
            | Ok reply ->
                let (AttackTargetId target) = reply.Target
                let (WieldId weapon) = reply.Weapon
                span.Tag("rpggen.attack.target", target)
                span.Tag("rpggen.attack.weapon", weapon)
                return AttackChoice.settle world action target weapon, Some call
            | Error error ->
                span.Fail error
                return action, Some call
    }

/// The Interpreter's request for these words: its schema and its user prompt. The cast kind and the spell note (#119)
/// are there only for the casters `Spellcasting.offeredCasters` picks, the feature kind and its note (#27) only for the
/// features `ClassFeatures.offered` picks; on any other turn the request is as it was before either.
let interpretRequest (world: World) (slice: string) (input: string) =
    let offered = Spellcasting.offeredCasters world input world.Party
    let features = ClassFeatures.offered world input world.Party

    Schema.forType<Interpretation>(
        ((Schema.Ids.ofWorld world).offering world offered).withFeatures(ClassFeatures.offeredKeys features)
    ),
    Prompts.interpretUser slice input
    + Prompts.spellNote world offered
    + Prompts.featureNote false features

/// The combat Interpreter's request for these words: its ids, schema and user prompt, as `interpretRequest` with the
/// members who can act as the casters and feature users.
let ordersRequest (world: World) (fight: Combat) (slice: string) (input: string) =
    let fightIds = Schema.Ids.forFight PartySide world fight
    let members = fightIds.Members |> List.map CharacterId
    let offered = Spellcasting.offeredCasters world input members
    let features = ClassFeatures.offered world input members
    let ids = (fightIds.offering world offered).withFeatures(ClassFeatures.offeredKeys features)

    // At most one order per member who can act: the grammar ends a repetition loop there. Without it, a line for
    // a downed member (not in the member list) looped the other member's order to the 16-item cap (skirmish
    // recording, 9 Dec). Code still refuses a second order for one member.
    ids,
    Schema.forType<Orders.RoundOrders> ids |> Schema.capTopList "Orders" ids.Members.Length,
    Prompts.ordersUser slice (Prompts.roundBlock world fight) input
    + Prompts.spellNote world offered
    + Prompts.featureNote true features

let interpret (engine: Engine) (world: World) (slice: string) (input: string) ct =
    task {
        use span = Telemetry.span "interpret"
        span.Tag("rpggen.input", input)
        let schema, prompt = interpretRequest world slice input

        let! result, _, call = Llm.runJson<Interpretation> engine.Interpreter "Interpretation" schema prompt ct

        match
            result
            |> Result.map (fun interpretation ->
                interpretation.Actions
                |> Mechanics.dropUnasked world input
                |> Spellcasting.refuseUnknown world input
                |> Spellcasting.refuseMismatch world input
                |> Jumps.refuseBeyond world input
                |> Targets.refuseAbsent world slice input
                |> List.map (partyOnly world))
        with
        | Error error ->
            span.Fail error
            return Error error, call, []
        | Ok interpreted ->
            // The attack question (#180), first: whom and what with, from enums. Then the named-target check again on the
            // target it chose: the Interpreter's forced self-target passes that check whenever the words name the attacker
            // ("Mira stabs the goblin lookout", with no lookout here), and the question may move it onto someone the words
            // do not name.
            let! asked = interpreted |> inOrder (fun action -> askAttack engine world input action ct)
            let attacked = asked |> List.map fst |> Targets.refuseAbsent world slice input
            let attackCalls = asked |> List.choose snd
            // The target question (#135), then stored DCs (Obstacles.settle), so the roll decisions below see the
            // difficulty that stands; then very easy checks need no roll (settleTrivial).
            let! targeted, targetCalls = askTargets engine world input attacked ct
            let settledDcs, dcKept, dcChanged = Obstacles.settle world targeted
            let actions = settledDcs |> List.map (Mechanics.settleTrivial world)
            span.Tag("rpggen.actions.interpreted", Json.serialize actions)
            span.Tag("rpggen.dckept", dcKept)
            span.Tag("rpggen.dcchanged", dcChanged)
            let! checkedActions, objectCalls = checkObjects engine world input actions ct
            let odds agent rule question answers = askOdds engine agent rule question answers ct

            // The roll check (Mechanics.settleByOdds): Easy checks that may need no roll at all. The question sees
            // the player's words for a single action, otherwise the action's intent (as in the spike).
            let! rolled =
                checkedActions
                |> inOrder (fun action ->
                    task {
                        // Not for a check on a DC that stands (#135): it always rolls.
                        if Mechanics.rollCheckCandidate world action && not (Obstacles.holdsDc world action) then
                            let text = if checkedActions.Length = 1 then input else action.Intent

                            let! answers =
                                [ true; false ]
                                |> inOrder (fun rollFirst ->
                                    odds
                                        "rollcheck"
                                        Prompts.rollRule
                                        (Prompts.rollQuestion text rollFirst)
                                        [ "ROLL"; "NO" ])

                            let pairs =
                                answers
                                |> List.map (
                                    fst >> Option.map (fun answerOdds -> answerOdds["ROLL"], answerOdds["NO"])
                                )

                            return
                                Mechanics.settleByOdds action pairs |> Option.defaultValue action,
                                answers |> List.map snd
                        else
                            return action, []
                    })

            let settled = rolled |> List.map fst
            let rollCalls = rolled |> List.collect snd

            // The rest check (Mechanics.settleRest): when the words could mean a rest, a side question sets the
            // kind, or adds the one rest the Interpreter missed. Never removes a rest; any failure changes nothing.
            let! final, restCalls =
                if not (Mechanics.mayRest input) then
                    Threading.Tasks.Task.FromResult(settled, [])
                else
                    task {
                        let! answers =
                            Prompts.restOrders
                            |> inOrder (fun order ->
                                odds
                                    "restcheck"
                                    Prompts.restRule
                                    (Prompts.restQuestion input order)
                                    [ "LONG"; "SHORT"; "NO" ])

                        let actions, added =
                            Mechanics.settleRest world (Mechanics.restVerdict (answers |> List.map fst)) settled

                        // Recorded in the page timings as "restadded" (a marker, like "resampled").
                        let marker: Llm.CallRecord =
                            { Agent = "restadded"
                              Seconds = 0.0
                              FirstTokenSeconds = None
                              InputTokens = None
                              OutputTokens = None
                              Resampled = false
                              Salvaged = false }

                        return actions, (answers |> List.map snd) @ (if added then [ marker ] else [])
                    }

            // Recorded in the page timings as "dckept" and "dcchanged" (markers, like "restadded").
            let marker (agent: string) : Llm.CallRecord =
                { Agent = agent
                  Seconds = 0.0
                  FirstTokenSeconds = None
                  InputTokens = None
                  OutputTokens = None
                  Resampled = false
                  Salvaged = false }

            let dcCalls = List.replicate dcKept (marker "dckept") @ List.replicate dcChanged (marker "dcchanged")

            span.Tag("rpggen.actions", Json.serialize final)
            return Ok final, call, (attackCalls @ targetCalls @ objectCalls @ rollCalls @ restCalls @ dcCalls)
    }

/// The combat Interpreter (#99, docs/combat-rounds.md §5): the player's words as one order per party member for this
/// round, with the combat-only schema (`Orders.RoundOrders`, role ids from `Schema.Ids.forFight`). Then, as outside a
/// fight: `dropUnasked` (and `dropForTheFallen`, #116), the spell checks (#119), the jump check (#129), the named-target check (#132), the party only, `settleTrivial` and the object check. No roll or rest check: a round has no
/// rests, and every act in a fight is worth its roll. Nobody able to act: no call and no orders.
let interpretOrders (engine: Engine) (world: World) (fight: Combat) (slice: string) (input: string) ct =
    task {
        use span = Telemetry.span "orders"
        span.Tag("rpggen.input", input)
        let members = (Schema.Ids.forFight PartySide world fight).Members

        if members.IsEmpty then
            return Ok [], None, []
        else
            let _, schema, prompt = ordersRequest world fight slice input
            let! result, _, call = Llm.runJson<Orders.RoundOrders> engine.Orders "RoundOrders" schema prompt ct

            match
                result
                |> Result.map (fun answer ->
                    answer.Orders
                    // A feature order that names a foe to strike as well is two actions (#27).
                    |> List.collect Orders.toActions
                    |> Mechanics.dropUnasked world input
                    |> Mechanics.dropForTheFallen world input
                    // The spell checks, as outside a fight (#119): an unknown spell, or a cast the words ask for
                    // by another name.
                    |> Spellcasting.refuseUnknown world input
                    |> Spellcasting.refuseMismatch world input
                    |> Jumps.refuseBeyond world input
                    |> Targets.refuseAbsent world slice input
                    |> List.map (partyOnly world >> Mechanics.settleTrivial world))
            with
            | Error error ->
                span.Fail error
                return Error error, Some call, []
            | Ok actions ->
                let! checkedActions, objectCalls = checkObjects engine world input actions ct
                span.Tag("rpggen.actions", Json.serialize checkedActions)
                return Ok checkedActions, Some call, objectCalls
    }

let private resolve (engine: Engine) (world: World) (prompt: string) ct =
    task {
        let schema = Schema.forType<Resolution>(Schema.Ids.ofWorld world)
        let! result, raw, call = Llm.runJson<Resolution> engine.Resolver "Resolution" schema prompt ct
        return result, raw, call
    }

/// The hostile check (Core/Hostility.fs): on a calm page, each character the Resolver creates Hostile is asked
/// about from the beat; a confident NOT makes them Indifferent. Any failure keeps them Hostile.
let private settleHostile (engine: Engine) (actions: PlannedAction list) (resolution: Resolution) ct =
    task {
        if not (Hostility.calm actions) then
            return resolution, []
        else
            let! settled =
                resolution.Ops
                |> inOrder (fun op ->
                    task {
                        match Hostility.createdHostile op with
                        | None -> return op, []
                        | Some created ->
                            let! answers =
                                Prompts.hostileOrders
                                |> inOrder (fun order ->
                                    askOdds
                                        engine
                                        "hostilecheck"
                                        Prompts.hostileRule
                                        (Prompts.hostileQuestion created.Name created.Concept resolution.Beat order)
                                        [ "ENEMY"; "NOT" ]
                                        ct)

                            let calls = answers |> List.map snd

                            return
                                (if Hostility.notEnemy (answers |> List.map fst) then Hostility.calmDown op else op),
                                calls
                    })

            return
                { resolution with
                    Ops = settled |> List.map fst },
                settled |> List.collect snd
    }

/// The quest check (Core/Completion.fs): before each CompleteQuest, ask whether the goal is met from the goal, the
/// player's words and the beat; a confident NO keeps the quest open (the outcome becomes a progress note). Any failure,
/// or a quest the world does not hold, lets the completion stand (Decide judges it as before).
let private settleQuests (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let! settled =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match Completion.completes op |> Option.bind (fun (quest, _) -> World.tryQuest quest world) with
                    | None -> return op, []
                    | Some quest ->
                        let! answers =
                            Prompts.questOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "questcheck"
                                    Prompts.questRule
                                    (Prompts.questQuestion quest.Goal input resolution.Beat order)
                                    [ "YES"; "NO" ]
                                    ct)

                        let calls = answers |> List.map snd

                        return
                            (if Completion.notMet (answers |> List.map fst) then Completion.keepOpen op else op), calls
                })

        return
            { resolution with
                Ops = settled |> List.map fst },
            settled |> List.collect snd
    }

/// The slip check (Core/Slips.fs): for each bludgeoning Damage on someone no damaging Fall covers, ask how they were
/// hurt from the player's words and the beat; a confident SLIP drops the op. Returns the answer without the dropped
/// ops, and the dropped ops. Any failure keeps the Damage.
let private settleSlips (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        let askedAbout = Slips.askedAbout resolution.Ops

        let! settled =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match askedAbout op with
                    | None -> return op, true, []
                    | Some who ->
                        let name =
                            world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

                        let! answers =
                            Prompts.slipOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "slipcheck"
                                    Prompts.slipRule
                                    (Prompts.slipQuestion name (Some input) resolution.Beat order)
                                    Slips.answers
                                    ct)

                        return op, not (Slips.onlySlipped (answers |> List.map fst)), answers |> List.map snd
                })

        let kept, dropped = settled |> List.partition (fun (_, keep, _) -> keep)
        let ops (entries: (Op * bool * Llm.CallRecord list) list) = entries |> List.map (fun (op, _, _) -> op)
        return { resolution with Ops = ops kept }, ops dropped, settled |> List.collect (fun (_, _, calls) -> calls)
    }

/// The fit check (#30 round 5, Rulings.fitAsked): on a page with a cost, for each condition that the answer puts on a
/// party member, ask whether what happened leaves them in it (Prompts.fitQuestion: the beat and the SRD's text of the
/// condition, no state and no story). Anything short of a YES in both orders makes the op unfit. Returns how many
/// conditions were asked about, the unfit ops (the caller refuses or drops them) and the calls. A failed call keeps
/// the condition.
let private settleFit (engine: Engine) (world: World) (cost: FailCost option) (resolution: Resolution) ct =
    task {
        let! settled =
            resolution.Ops
            |> inOrder (fun op ->
                task {
                    match Rulings.fitAsked world cost op with
                    | None -> return op, None, []
                    | Some(who, condition) ->
                        let name =
                            world.Characters.TryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)

                        let! answers =
                            Prompts.yesNoOrders
                            |> inOrder (fun order ->
                                askOdds
                                    engine
                                    "fitcheck"
                                    (Prompts.fitRule condition)
                                    (Prompts.fitQuestion name condition resolution.Beat order)
                                    [ "YES"; "NO" ]
                                    ct)

                        return op, Some(Rulings.fitKept (answers |> List.map fst)), answers |> List.map snd
                })

        let asked = settled |> List.filter (fun (_, kept, _) -> kept.IsSome) |> List.length

        let unfit =
            settled |> List.filter (fun (_, kept, _) -> kept = Some false) |> List.map (fun (op, _, _) -> op)

        return asked, unfit, settled |> List.collect (fun (_, _, calls) -> calls)
    }

/// The party-move questions as asked (#182): the first question's words and odds in each order (Prompts.moveOrders;
/// None where there were none), the second's when it was asked, what code chose ("STAY", "NEW" or "ENTER <name>")
/// and whether the answer's ops changed. Runs saved before the redesign hold the one-question words in Words.
type MoveCheck =
    { Words: string list
      Odds: Map<string, float> option list
      WhereWords: string list option
      WhereOdds: Map<string, float> option list option
      Choice: string
      Moved: bool }

/// The new place for a NEW answer (#182): one small JSON call on the Resolver's agent, made a CreateLocation that
/// enters by code (PartyMove.newPlace). None when the call fails or the sketch would be refused.
let private newPlace (engine: Engine) (here: Location) (input: string) (beat: string) ct =
    task {
        try
            let! result, _, call =
                Llm.runJson<PartyMove.Sketch>
                    engine.Resolver
                    "newplace"
                    Schema.newPlace
                    (Prompts.newPlaceUser here input beat)
                    ct

            return result |> Result.toOption |> Option.bind PartyMove.newPlace, [ { call with Agent = "newplace" } ]
        with
        | :? OperationCanceledException when ct.IsCancellationRequested -> return raise (OperationCanceledException ct)
        | _ -> return None, []
    }

/// One party-move question in both option orders (Prompts.moveOrders): each order's odds and call. Public for the move
/// set's probe.
let moveOdds (engine: Engine) agent (words: string list) (prompt: string list -> string) ct =
    Prompts.moveOrders words
    |> inOrder (fun order -> askOdds engine agent Prompts.moveRule (prompt order) words ct)

/// The party-move questions for an asked Question (Core/PartyMove.fs, #182): has the whole party left `hereName`,
/// then, on YES with places made, where is it now. Returns the choice, the check (Moved false: the caller sets it) and
/// the calls. Public for the move set (Eval MoveSet), so it measures this code.
let askMove (engine: Engine) (hereName: string) (input: string) (beat: string) (question: PartyMove.Question) ct =
    task {
        let ask agent words prompt = moveOdds engine agent words prompt ct

        let! leftAnswers = ask "movecheck" PartyMove.leftWords (Prompts.leftQuestion hereName input beat)
        let leftOdds = leftAnswers |> List.map fst
        let hasLeft = PartyMove.left leftOdds

        let! whereAnswers =
            if hasLeft && not question.Created.IsEmpty then
                ask "movecheck" question.WhereWords (Prompts.whereQuestion hereName input beat question)
            else
                Threading.Tasks.Task.FromResult []

        let whereOdds = whereAnswers |> List.map fst
        let choice = PartyMove.choose question hasLeft whereOdds

        let check =
            { Words = PartyMove.leftWords
              Odds = leftOdds
              WhereWords = if whereAnswers.IsEmpty then None else Some question.WhereWords
              WhereOdds = if whereAnswers.IsEmpty then None else Some whereOdds
              Choice =
                match choice with
                | PartyMove.Stay -> "STAY"
                | PartyMove.GoNew -> PartyMove.somewhereNew
                | PartyMove.Enter name -> $"ENTER {name}"
              Moved = false }

        return choice, check, (leftAnswers |> List.map snd) @ (whereAnswers |> List.map snd)
    }

/// The party-move check (Core/PartyMove.fs, #182): when the answer shows a move that does not land, ask whether the
/// party has left and where it is; code makes the move. Returns the answer (changed only when the party moves), the
/// check as asked (None when not asked) and the calls. Any failure changes nothing.
let private settleMove (engine: Engine) (world: World) (input: string) (resolution: Resolution) ct =
    task {
        match PartyMove.question world resolution.Ops with
        | None -> return resolution, None, []
        | Some question ->
            let here = world.Locations.TryFind question.Here
            let hereName = here |> Option.map _.Name |> Option.defaultValue (Id.location question.Here)
            let! choice, check, calls = askMove engine hereName input resolution.Beat question ct

            let! made, placeCalls =
                match choice, here with
                | PartyMove.GoNew, Some place -> newPlace engine place input resolution.Beat ct
                | _ -> Threading.Tasks.Task.FromResult(None, [])

            let rewritten = PartyMove.rewrite world resolution.Ops choice made

            return
                (match rewritten with
                 | Some ops -> { resolution with Ops = ops }
                 | None -> resolution),
                Some { check with Moved = rewritten.IsSome },
                calls @ placeCalls
    }

/// What the side questions did to one Resolver answer.
type private Settled =
    {
        Answer: Resolution
        SlipDropped: Op list
        /// The conditions on party members that the fit check asked about (#30 round 5), and the AddCondition ops it
        /// found unfit. They are still in `Answer`: the first answer's are refused (Rulings.fitLimits, in `attempt`),
        /// the repair's are dropped.
        FitAsked: int
        Unfit: Op list
        MoveCheck: MoveCheck option
        Calls: Llm.CallRecord list
    }

/// The side questions on a Resolver answer, in order: the hostile check, the quest check, the slip check, the fit
/// check on a page with a cost (#30 round 5), then the party-move check (#182).
let private settle
    (engine: Engine)
    (world: World)
    (actions: PlannedAction list)
    (cost: FailCost option)
    (input: string)
    (resolution: Resolution)
    ct
    =
    task {
        let! afterHostile, hostileCalls = settleHostile engine actions resolution ct
        let! afterQuests, questCalls = settleQuests engine world input afterHostile ct
        let! afterSlips, slipDropped, slipCalls = settleSlips engine world input afterQuests ct
        let! fitAsked, unfit, fitCalls = settleFit engine world cost afterSlips ct
        let! afterMove, moveCheck, moveCalls = settleMove engine world input afterSlips ct

        return
            { Answer = afterMove
              SlipDropped = slipDropped
              FitAsked = fitAsked
              Unfit = unfit
              MoveCheck = moveCheck
              Calls = hostileCalls @ questCalls @ slipCalls @ fitCalls @ moveCalls }
    }

/// One Resolver answer after the rest rule, applied to the world.
type Attempt =
    {
        Resolution: Resolution // its ops without the rest-dropped ones
        World: World
        Events: Event list
        Rejected: Rejection list // by the rules (Decide); never the rest-dropped ops
        RestDropped: Op list // AdvanceTime ops dropped because the rest already advanced the clock
        FallDropped: Op list // bludgeoning Damage ops dropped because the same character's Fall does that damage
        ShapeDropped: Op list // moves to where the party already is (Mechanics.shapeMoves, #131)
        /// Ops for results code already applied by rule (#133: Rulings.dropApplied, Rulings.dropXp).
        RuleDropped: Op list
        /// Charges for SRD gear code set to the SRD price, as the Resolver wrote them (#133: Rulings.fixPrices).
        PriceFixed: Op list
    }

/// Apply one answer: drop its AdvanceTime ops if the party rested (Mechanics.restTime) and any bludgeoning Damage to
/// someone who falls on the page (Mechanics.fallDamage), and fix the shape of its moves (Mechanics.shapeMoves: a party
/// member's MoveCharacter becomes MoveParty, a move to where the party is goes, #131); all are code's own decisions,
/// not rule rejections, so the dropped ops are neither rejected nor requested. The page's time passes first (`Decide.pageTime`, #1: nothing on a
/// rest page or in a fight), so conditions already running can end and one the page adds starts at its end. Then
/// apply the rest.
///
/// Results the dice already fixed are code's too (#133, Rulings): ops for what the mechanics applied (a won shove's
/// Prone, a drunk potion) and an AwardXp on a page where code pays XP are dropped the same way, and foes overcome
/// without a fight pay their XP after the ops. `before`: the world before the page's mechanics.
///
/// `cost`: what a failed roll on this page costs (#30, Notebook.failCost; None with fail forward off). What a cost may
/// not do (Rulings.costLimits) is a rule's refusal, so those ops are rejections and call for a repair. So are the
/// conditions of a cost that the fit question refused (`unfit`, round 5: Rulings.fitLimits).
let attempt
    (context: Decide.Ctx)
    (before: World)
    (mechanics: Mechanics.Outcome)
    (cost: FailCost option)
    (unfit: Op list)
    (input: string)
    (raw: Resolution)
    =
    let world, rested = mechanics.World, mechanics.Rested
    let afterRest, restDropped = Mechanics.restTime rested raw.Ops
    let afterFall, fallDropped = Mechanics.fallDamage afterRest
    let shaped, shapeDropped = Mechanics.shapeMoves world afterFall
    let priced, priceFixed = Rulings.fixPrices world input shaped
    let unapplied, appliedDropped = Rulings.dropApplied world mechanics.Events priced
    let ops, xpDropped = Rulings.dropXp before world mechanics.Rolls unapplied
    let time = Decide.pageTime world rested raw.Time
    let withinLimits, costRefused = Rulings.costLimits world cost ops
    let allowed, fitRefused = Rulings.fitLimits unfit withinLimits
    let costRefused = costRefused @ fitRefused
    let paid = Rulings.applyPaying context before (Evolve.fold world time) mechanics.Rolls allowed
    let lateDropped = paid.XpDropped |> List.map _.Op
    let xpDropped = xpDropped @ paid.XpDropped

    { Resolution =
        { raw with
            Ops = ops |> List.filter (fun op -> not (List.contains op lateDropped)) }
      World = paid.World
      Events = time @ paid.Events @ paid.OvercomeXp
      Rejected = costRefused @ paid.Rejected
      RestDropped = restDropped |> List.map _.Op
      FallDropped = fallDropped |> List.map _.Op
      ShapeDropped = shapeDropped |> List.map _.Op
      RuleDropped = appliedDropped @ xpDropped |> List.map _.Op
      PriceFixed = priceFixed }

/// Keep the repair if the rules accepted at least as many of its ops (an empty repair must not replace a mostly
/// valid answer); on a tie in accepted ops, fewer rejections wins.
let better (first: Attempt) (repair: Attempt) =
    let accepted (attempt: Attempt) = attempt.Resolution.Ops.Length - attempt.Rejected.Length

    if
        accepted repair > accepted first
        || (accepted repair = accepted first && repair.Rejected.Length <= first.Rejected.Length)
    then
        repair
    else
        first

type Resolved =
    {
        Resolution: Resolution
        World: World // after mechanics and the accepted ops
        Events: Event list // the page's time and the accepted ops (mechanics events are in the Mechanics.Outcome)
        Rejected: Rejection list
        RestDropped: Op list // of the kept answer (Attempt.RestDropped)
        FallDropped: Op list // of the kept answer (Attempt.FallDropped)
        ShapeDropped: Op list // of the kept answer (Attempt.ShapeDropped)
        RuleDropped: Op list // of the kept answer (Attempt.RuleDropped, #133)
        PriceFixed: Op list // of the kept answer (Attempt.PriceFixed, #133)
        SlipDropped: Op list // bludgeoning Damage the slip check dropped, from the first answer and the repair
        /// The conditions on party members that the fit check asked about on a page with a cost (#30 round 5), first
        /// answer and repair; the first answer's AddCondition ops that it refused (rejections, so a repair follows);
        /// and the repair's that it dropped (the cost then stands without the condition).
        FitAsked: int
        FitRefused: Op list
        FitDropped: Op list
        /// On a round page (#99), the kept answer's Damage to combatants, dropped before anything else (the dice did
        /// the harm); empty on other pages.
        HarmDropped: Op list
        /// On a round page, the kept answer's AwardXp ops, dropped (code awards the fight's XP); empty on other pages.
        XpDropped: Op list
        /// On a round page (#117), the kept answer's Prone on combatants who lost no contest, dropped (code owns Prone
        /// in a fight: Combat.dropResolverProne); empty on other pages.
        ProneDropped: Op list
        Repaired: bool
        FirstOps: Op list // the first answer as the model gave it, before the rest rule (the Resolver set scores it)
        First: Attempt // the first answer applied
        ResolveCall: Llm.CallRecord
        RepairCall: Llm.CallRecord option // the repair call, if there was one (kept or not)
        RepairSeconds: float
        /// The side questions' calls (hostile check, quest check, slip check, move check), first answer and repair.
        SettleCalls: Llm.CallRecord list
        /// The party-move questions asked (#182), on the first answer and the repair, in that order.
        MoveChecks: MoveCheck list
        /// The kept answer's party move was made by the move question (#182).
        MoveMade: bool
        /// What the fail-forward note said the page's failed roll costs (#30); None without the note.
        Cost: FailCost option
    }

/// Resolve the rolled actions: one Resolver call, then one repair pass if the rules rejected any ops. `fight`: the
/// fight a round page plays (#99), which adds the combat note and drops the answer's harm and XP (Combat.dropResolverOps)
/// and Prone (Combat.dropResolverProne, #117)
/// before the side questions; None on every other page, where nothing differs.
let private resolveWith
    (fight: Combat option)
    (tier: XpAward)
    (engine: Engine)
    (world0: World)
    (mechanics: Mechanics.Outcome)
    (pages: Page list)
    (input: string)
    (actions: PlannedAction list)
    (rng: Rng)
    (emit: TurnEvent -> unit)
    ct
    =
    taskResult {
        emit (Stage "resolving")
        use span = Telemetry.span "resolve"
        let slice1 = Prompts.stateSlice mechanics.World pages
        let rollText = Prompts.rolls mechanics.World mechanics.Rolls
        let mechanicsFacts = Prompts.facts world0 mechanics.World mechanics.Events

        let note =
            fight
            |> Option.map (fun fight -> Prompts.combatNote fight.Round (Prompts.downNote world0 mechanics.World fight))
            |> Option.defaultValue ""

        // What a failed roll on this page costs (#30, Notebook.failCost): on turn pages only, with fail forward on.
        let cost =
            match fight with
            | None when engine.FailForward -> Notebook.failCost world0 pages mechanics.Rolls
            | _ -> None

        // The DM's notebook and the fail-forward rule (#30), on turn pages only and only when switched on: with both
        // off (or nothing to say) the request is byte-identical.
        let pacing =
            match fight with
            | Some _ -> ""
            | None ->
                (if engine.Notebook then Prompts.notebookNote world0 pages else "")
                + Prompts.failNote world0 pages mechanics.Rolls cost

        let prompt =
            Prompts.resolveUser slice1 input actions rollText mechanicsFacts
            + Prompts.questNote mechanics.World
            + note
            + pacing

        let context: Decide.Ctx =
            { Rng = rng
              AttackedThisPage = mechanics.Attacked
              // On a round page, the foes with a cause to stop fighting (§3.2); off one, nobody is a foe.
              MayStopFighting = Combat.stopCauses mechanics.World actions mechanics.Rolls
              // One Hostile foe over the encounter budget a chapter (#134), for the chapter this page is in (#171).
              // The tier is the story's difficulty's (#154).
              Budget = Decide.budgetFor tier pages }

        let dropFight (resolution: Resolution) =
            match fight with
            | None -> resolution, ([], [], [])
            | Some fight ->
                let unharmed, harm, xp = Combat.dropResolverOps fight resolution.Ops
                let kept, prone = Combat.dropResolverProne fight mechanics.Rolls unharmed
                { resolution with Ops = kept }, (harm, xp, prone)

        let! unsettled, _, resolveCall = resolve engine mechanics.World prompt ct |> Task.map withExtras
        let undropped1, drops1 = dropFight unsettled

        let! settled1 = settle engine mechanics.World actions cost input undropped1 ct
        let raw1 = settled1.Answer
        // The rest already advanced the clock: the Resolver's AdvanceTime is dropped (attempt); a dropped op does not
        // call for a repair.
        let first = attempt context world0 mechanics cost settled1.Unfit input raw1
        span.Tag("rpggen.beat", first.Resolution.Beat)
        span.Tag("rpggen.ops", Json.serialize first.Resolution.Ops)
        span.Tag("rpggen.rejected", Json.serialize first.Rejected)
        span.Tag("rpggen.restdropped", Json.serialize first.RestDropped)
        span.Tag("rpggen.falldropped", Json.serialize first.FallDropped)
        span.Tag("rpggen.shapedropped", Json.serialize first.ShapeDropped)
        span.Tag("rpggen.ruledropped", Json.serialize first.RuleDropped)
        span.Tag("rpggen.pricefixed", Json.serialize first.PriceFixed)
        span.Tag("rpggen.slipdropped", Json.serialize settled1.SlipDropped)
        span.Tag("rpggen.fitrefused", Json.serialize settled1.Unfit)

        let resolved
            (kept: Attempt)
            (repairCall: Llm.CallRecord option)
            (settled: Settled list)
            (moveMade: bool)
            (harm, xp, prone)
            =
            { Resolution = kept.Resolution
              World = kept.World
              Events = kept.Events
              Rejected = kept.Rejected
              RestDropped = kept.RestDropped
              FallDropped = kept.FallDropped
              ShapeDropped = kept.ShapeDropped
              RuleDropped = kept.RuleDropped
              PriceFixed = kept.PriceFixed
              SlipDropped = settled |> List.collect _.SlipDropped
              FitAsked = settled |> List.sumBy _.FitAsked
              FitRefused = settled1.Unfit
              FitDropped = settled |> List.tail |> List.collect _.Unfit
              HarmDropped = harm
              XpDropped = xp
              ProneDropped = prone
              Repaired = repairCall.IsSome
              FirstOps = raw1.Ops
              First = first
              ResolveCall = resolveCall
              RepairCall = repairCall
              RepairSeconds = repairCall |> Option.map (fun call -> max call.Seconds 0.001) |> Option.defaultValue 0.0
              SettleCalls = settled |> List.collect _.Calls
              MoveChecks = settled |> List.choose _.MoveCheck
              MoveMade = moveMade
              Cost = cost }

        let moved (check: MoveCheck option) = check |> Option.exists _.Moved

        if first.Rejected.IsEmpty then
            return resolved first None [ settled1 ] (moved settled1.MoveCheck) drops1
        else
            emit (Stage "repairing")
            use repairSpan = Telemetry.span "repair"

            let! unsettledRepair, _, repairCall =
                resolve engine mechanics.World (Prompts.repairUser prompt first.Rejected) ct

            let! second, settled2, drops2 =
                match unsettledRepair with
                | Ok repair ->
                    let undropped, drops = dropFight repair

                    // The repair's unfit conditions are dropped without a word: the cost stands without them.
                    settle engine mechanics.World actions cost input undropped ct
                    |> Task.map (fun settled ->
                        let fitting =
                            settled.Answer.Ops |> List.filter (fun op -> not (List.contains op settled.Unfit))

                        Ok { settled.Answer with Ops = fitting }, Some settled, drops)
                | Error error -> Threading.Tasks.Task.FromResult(Error error, None, ([], [], []))

            // A repair that fails keeps the first.
            let kept =
                match second with
                | Ok repair -> better first (attempt context world0 mechanics cost [] input repair)
                | Error _ -> first

            let keptRepair = obj.ReferenceEquals(kept, first) |> not
            repairSpan.Tag("rpggen.repair.kept", keptRepair)
            repairSpan.Tag("rpggen.rejected", Json.serialize kept.Rejected)
            let drops = if keptRepair then drops2 else drops1
            let moveMade = moved (if keptRepair then settled2 |> Option.bind _.MoveCheck else settled1.MoveCheck)

            return resolved kept (Some repairCall) (settled1 :: Option.toList settled2) moveMade drops
    }

/// Resolve the rolled actions of a page outside a fight. Public so the Resolver's labelled set can call it on frozen
/// worlds with forced dice.
let resolveStep engine world0 mechanics pages input actions rng emit ct =
    resolveWith None Encounter.defaultTier engine world0 mechanics pages input actions rng emit ct

/// A turn page's timings: seconds per stage, plus counts kept with them ("restadded": the rest check added a
/// rest; "hostilecheck", "questcheck", "slipcheck": seconds of those side questions; "restdropped": the kept answer's AdvanceTime ops dropped after a rest, "falldropped": its Damage ops dropped because a Fall does that damage, and "shapedropped": its moves to where the party already is (#131), and "ruledropped": its ops for results code already applied by rule (#133), which are in neither Requested (and "pricefixed": its charges for SRD gear set to the SRD price, #133)
/// nor Rejected; "slipdropped": Damage ops the slip check dropped, first answer and repair; "movecheck": seconds of the party-move question and its new-place call, "movemade": 1 when that question made the kept answer's party move (#182); "resampled": model calls whose first reply did not parse, the repair call included; "salvaged": of those, the ones whose two replies were repetition loops and whose second was kept with its repeats dropped, #187).
let pageTimings
    (interpretCall: Llm.CallRecord)
    (extraCalls: Llm.CallRecord list)
    (resolved: Resolved)
    (narrateCall: Llm.CallRecord option)
    (totalSeconds: float)
    =
    let byAgent name = extraCalls |> List.filter (fun call -> call.Agent = name)
    let secondsOf name = byAgent name |> List.sumBy _.Seconds
    let structured = interpretCall :: resolved.ResolveCall :: Option.toList resolved.RepairCall @ extraCalls

    Map
        [ "interpret", interpretCall.Seconds
          "objects", secondsOf "objects"
          "targets", secondsOf "targets"
          "targetasked", float (byAgent "targets").Length
          "ownercheck", secondsOf "ownercheck"
          "rollcheck", secondsOf "rollcheck"
          "restcheck", secondsOf "restcheck"
          "rulingcheck", secondsOf "rulingcheck"
          "restadded", float (byAgent "restadded").Length
          "dckept", float (byAgent "dckept").Length
          "dcchanged", float (byAgent "dcchanged").Length
          "restdropped", float resolved.RestDropped.Length
          "falldropped", float resolved.FallDropped.Length
          "shapedropped", float resolved.ShapeDropped.Length
          "ruledropped", float resolved.RuleDropped.Length
          "pricefixed", float resolved.PriceFixed.Length
          "resolve", resolved.ResolveCall.Seconds
          "hostilecheck",
          resolved.SettleCalls
          |> List.filter (fun call -> call.Agent = "hostilecheck")
          |> List.sumBy _.Seconds
          "questcheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "questcheck") |> List.sumBy _.Seconds
          "slipcheck",
          resolved.SettleCalls |> List.filter (fun call -> call.Agent = "slipcheck") |> List.sumBy _.Seconds
          "slipdropped", float resolved.SlipDropped.Length
          "fitcheck", resolved.SettleCalls |> List.filter (fun call -> call.Agent = "fitcheck") |> List.sumBy _.Seconds
          "fitasked", float resolved.FitAsked
          "fitrefused", float resolved.FitRefused.Length
          "fitdropped", float resolved.FitDropped.Length
          "movecheck",
          resolved.SettleCalls
          |> List.filter (fun call -> call.Agent = "movecheck" || call.Agent = "newplace")
          |> List.sumBy _.Seconds
          "movemade", (if resolved.MoveMade then 1.0 else 0.0)
          "repair", resolved.RepairSeconds
          "narrate", narrateCall |> Option.map _.Seconds |> Option.defaultValue 0.0
          "narrate_first", narrateCall |> Option.bind _.FirstTokenSeconds |> Option.defaultValue 0.0
          "resampled", structured |> List.filter _.Resampled |> List.length |> float
          "salvaged", structured |> List.filter _.Salvaged |> List.length |> float
          "total", totalSeconds ]

/// The Interpreter's place in a command turn's timings: no call, no seconds.
let private commandCall: Llm.CallRecord =
    { Agent = "command"
      Seconds = 0.0
      FirstTokenSeconds = None
      InputTokens = None
      OutputTokens = None
      Resampled = false
      Salvaged = false }

/// Take a turn on a story. Returns the finished page (not yet stored).
let turn
    (engine: Engine)
    (header: StoryHeader)
    (pages: Page list)
    (input: string)
    (emit: TurnEvent -> unit)
    (ct: CancellationToken)
    =
    taskResult {
        let total = Stopwatch.StartNew()
        let number = pages.Length
        use span = Telemetry.span "turn"
        span.Tag("rpggen.story", header.Id)
        span.Tag("rpggen.page", number)
        span.Tag("rpggen.input", input)
        let rng = Rng.forPageMixed header.Seed number
        // Death saves are rolled at every difficulty but Gentle (#154).
        let deathSaves = StoryDifficulty.rollsDeathSaves header.Difficulty
        let world0 = Evolve.ofPages pages
        let slice0 = Prompts.stateSlice world0 pages

        // 1. Interpret; a slash command (Core/Commands.fs, #89) is parsed by code instead, with no model call, and a
        // command that does not fit the world fails the turn with its reason. The Resolver and Narrator read a
        // command as its actions' intents; the page keeps what was typed. While a fight runs (#99), the player's
        // words are this round's orders (the combat Interpreter); a command line is parsed as a fight line.
        // The Interpreter's DCs then take the story's bias (#154, `Mechanics.biasDc`); a command's fixed Medium is kept.
        let biased = List.map (Mechanics.biasDc header.Difficulty world0)

        let! actions, interpretCall, extraCalls, said =
            match Commands.ofInput world0 input, world0.Combat with
            | None, None ->
                task {
                    emit (Stage "interpreting")
                    let! interpreted = interpret engine world0 slice0 input ct

                    return
                        interpreted
                        |> withExtras
                        |> Result.map (fun (actions, call, extra) -> biased actions, call, extra, input)
                }
            | None, Some fight ->
                task {
                    emit (Stage "interpreting")
                    let! result, call, extra = interpretOrders engine world0 fight slice0 input ct

                    return
                        result
                        |> Result.map (fun actions ->
                            biased actions, call |> Option.defaultValue commandCall, extra, input)
                }
            | Some parsed, _ ->
                span.Tag("rpggen.command", parsed |> Result.either Json.serialize id)

                parsed
                |> Result.map (fun actions -> actions, commandCall, [], Commands.said actions)
                |> Threading.Tasks.Task.FromResult

        // The rulings' focused questions (#181), on the model's actions only: a command's are code's own words.
        let! answers, rulingCalls =
            task {
                if (Commands.ofInput world0 input).IsSome then
                    return Ok(RulingAnswers.none, [])
                else
                    let! asked = askRulings engine world0 actions ct
                    return Ok asked
            }

        let extraCalls = extraCalls @ rulingCalls
        span.Tag("rpggen.rulings", Json.serialize (Map.toList answers))
        emit (Interpreted actions)

        // A round page (#99): the fight runs, or a party attack that passes every guard starts one (round 1).
        let lastRound =
            match world0.Combat, List.tryLast pages with
            | Some _, Some last when last.Round.IsSome -> last.Actions
            | _ -> []

        let play =
            let foes =
                if world0.Combat.IsSome then
                    []
                else
                    Combat.partyAttacks header.Seed number world0 actions |> Combat.startingFoes world0

            Combat.playRoundAnswered answers header.Difficulty header.Seed number world0 foes lastRound actions

        // 2. Mechanics: the page's actions in order, or on a round page every combatant's turn in initiative order
        // (each from its own dice stream).
        emit (Stage "rolling")

        let mechanics, rollText =
            use mechanicsSpan = Telemetry.span "mechanics"

            let mechanics =
                match play with
                | None -> Mechanics.runAnswered header.Difficulty answers rng world0 actions
                | Some play ->
                    { World = play.Outcome.World
                      Rolls = play.Outcome.Rolls
                      Events = play.Outcome.Events
                      Attacked =
                        play.Outcome.Rolls
                        |> List.choose (function
                            | Attacked(_, target, _, _, _, _, _, _) -> Some target
                            | _ -> None)
                        |> Set.ofList
                      Rested = false }

            let rollText = Prompts.rolls mechanics.World mechanics.Rolls
            mechanicsSpan.Tag("rpggen.rolls", rollText)
            mechanicsSpan.Tag("rpggen.events", Json.serialize mechanics.Events)
            mechanics, rollText

        emit (Rolled rollText)

        // A round page's actions are every order played, the defaults included, in initiative order.
        let played = play |> Option.map _.Orders |> Option.defaultValue actions

        // 3. Resolve, with one repair pass
        let! resolved =
            resolveWith
                (play |> Option.map _.Fight)
                (Encounter.tierFor header.Difficulty)
                engine
                world0
                mechanics
                pages
                said
                played
                rng
                emit
                ct

        let resolution, world2, events2, rejected, repaired =
            resolved.Resolution, resolved.World, resolved.Events, resolved.Rejected, resolved.Repaired
        // The first answer as applied (rest-dropped ops out of both, as on the final answer's Requested/Rejected).
        let first, rejected1 = resolved.First.Resolution.Ops, resolved.First.Rejected
        emit (Resolved(resolution.Beat, resolution.Summary, rejected.Length, Some resolution.Illustration))

        // The round closes after the Resolver's ops: the fight's end (with code's fight XP) or the next round. Off a
        // round page, an accepted StartFight begins a fight with initiative rolled now; round 1 is the next page.
        let closing, ambushRolls =
            match play with
            | Some _ -> Combat.close world2, []
            | None ->
                let accepted =
                    resolution.Ops |> List.filter (fun op -> not (rejected |> List.exists (fun no -> no.Op = op)))

                Combat.ambush header.Seed number world2 accepted

        // Off a round page, every party member dying since the page began makes one death save (#26, #110), each
        // from its own stream; nobody else's dice move, and a page with nobody dying rolls nothing.
        // At Gentle (#154) nobody makes death saves: anyone dying at the page's end, round page or not, is made Stable.
        let closing, ambushRolls =
            match play with
            | _ when not deathSaves -> closing @ Decide.stabiliseDying (Evolve.fold world2 closing), ambushRolls
            | Some _ -> closing, ambushRolls
            | None ->
                let saveRolls, saves = Decide.pageDeathSaves header.Seed number world0 (Evolve.fold world2 closing)

                closing @ saves, ambushRolls @ saveRolls

        // Sticky DCs (#135): whatever the page changed forgets the DCs set on it (the guard is alerted, the door is
        // barred). Nothing on a page that changes nothing with a DC.
        let closing =
            let events = mechanics.Events @ events2 @ closing
            closing @ Obstacles.forgotten (Evolve.fold world2 closing) events

        let world3 = Evolve.fold world2 closing

        // 4. Narrate
        emit (Stage "narrating")
        let allEvents = mechanics.Events @ events2 @ closing
        // The next round's start is the next page's business, not a fact of this one.
        let facts = Prompts.facts world0 world3 (allEvents |> List.filter (fun event -> not event.IsRoundBegan))
        let slice2 = Prompts.stateSlice world3 pages
        let worn = if engine.WornNote then Prompts.wornPhrases (pages |> List.map _.Narration) else []

        let roundNote =
            play
            |> Option.map (fun play -> Prompts.roundNote play.Round (Prompts.downNote world0 world3 play.Fight))
            |> Option.defaultValue ""

        let! narration, narrateCall =
            narrate engine (Prompts.narrateUser slice2 said resolution.Beat facts worn + roundNote) emit ct

        // The picture cast (#183), when on: who the picture's shot shows, kept on the page.
        let! chosen, castSeconds =
            match engine.PictureCast with
            | Some rule ->
                task {
                    let! chosen, castSeconds = castChoice rule (castOdds engine) world3 resolution.Illustration.Shot ct

                    return chosen, Some castSeconds
                }
            | None -> Threading.Tasks.Task.FromResult(None, None)

        let timings = pageTimings interpretCall extraCalls resolved narrateCall (seconds total)

        let timings =
            match castSeconds with
            | Some castSeconds -> timings |> Map.add "cast" castSeconds
            | None -> timings

        // Round pages carry their counts (docs/evals.md § 2b), 0 included; other pages never do.
        let timings =
            match play with
            | None -> timings
            | Some play ->
                timings
                |> Map.add "foefallbacks" (float play.FoeFallbacks)
                |> Map.add "harmdropped" (float resolved.HarmDropped.Length)
                |> Map.add "xpdropped" (float resolved.XpDropped.Length)
                |> Map.add "pronedropped" (float resolved.ProneDropped.Length)

        let page =
            { Number = number
              Input = input
              Actions = played
              Rolls = mechanics.Rolls @ ambushRolls
              Round = play |> Option.map _.Round
              Defaulted = play |> Option.map _.Defaulted
              Requested = resolution.Ops
              Rejected = rejected
              Repaired = repaired
              Asides = None
              ChapterTitle = None
              Chronicle = None
              Plotted = None
              Cost = resolved.Cost
              Cast = chosen
              FirstOps = if repaired then Some first else None
              FirstRejected = if repaired then Some rejected1 else None
              Events = allEvents
              Beat = resolution.Beat
              Summary = resolution.Summary
              Narration = narration
              Shot = Some resolution.Illustration
              ImagePrompt = None
              Image = None
              Audio = None
              Timings = timings }

        emit (PageReady page)
        return page
    }

/// Three moves for a hesitating reader (#43). `prompt` is Prompts.suggestUser over the players' view only. Never part
/// of a turn: nothing is stored or logged as a page, and the call is not queued in `engine.Calls` (turn timings).
let suggest (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Schema.Suggestions> engine.Suggester "suggestions" Schema.suggestions prompt ct

        return
            result
            |> Result.map (fun (moves: Schema.Suggestions) ->
                { moves with
                    Bold = Prompts.tidyMove moves.Bold
                    Careful = Prompts.tidyMove moves.Careful
                    Strange = Prompts.tidyMove moves.Strange })
            // The first line is for the reader; the page shows no chips on any failure anyway.
            |> Result.mapError (fun error -> error.Split('\n')[0])
    }

/// A title for a chapter that has just begun (#113). `prompt` is Prompts.chapterTitleUser over the players' view only.
/// Returns the model's words as written (the caller tidies and checks them: Prompts.tidyChapterTitle); never part of a
/// turn, and the call is not queued in `engine.Calls`.
let titleChapter (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Schema.ChapterTitle> engine.ChapterTitler "chaptertitle" Schema.chapterTitle prompt ct

        return
            result
            |> Result.map (fun (reply: Schema.ChapterTitle) -> reply.Title)
            |> Result.mapError (fun error -> error.Split('\n')[0])
    }

/// The chronicler's answer to `prompt` (Prompts.chronicleUser, #29), as written; the caller tidies it
/// (Prompts.tidyChronicle). Never part of a turn, and the call is not queued in `engine.Calls`.
let chronicle (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        use span = Telemetry.span "chronicle"

        let! result, _, _ =
            Llm.runJson<Schema.ChronicleReply> engine.Chronicler "chronicle" Schema.chronicle prompt ct

        match result with
        | Error error -> span.Fail error
        | Ok _ -> ()

        return result |> Result.mapError (fun error -> error.Split('\n')[0])
    }

/// The chronicle entry for the story told on `pages` (#29), written by `write` (`chronicle` or a fake): None when none
/// is due (Prompts.chronicleDue), else the entry or why there is none (then it is due again after the next page).
let chronicleEntry
    (write: string -> CancellationToken -> Threading.Tasks.Task<Result<Schema.ChronicleReply, string>>)
    (title: string)
    (pages: Page list)
    (ct: CancellationToken)
    =
    task {
        if not (Prompts.chronicleDue pages) then
            return None
        else
            let world = Evolve.ofPages pages
            let party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name
            let! reply = write (Prompts.chronicleUser title party pages) ct
            return Some(reply |> Result.bind (Prompts.tidyChronicle pages))
    }

/// A new world and party from one line the reader wrote (#42): `prompt` is Prompts.rollWorldUser. The answer only
/// fills the wizard's form: Core checks it (Creation.opening) like any written world, and nothing is stored here.
let rollWorld (engine: Engine) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ =
            Llm.runJson<Creation.WorldChoice>
                engine.WorldRoller
                "world"
                (Schema.worldChoice Illustrate.engraving)
                prompt
                ct

        // The first line is for the reader; the rest went to the logs with the call.
        return result |> Result.mapError (fun error -> error.Split('\n')[0])
    }

/// The DM's answer to a player's question between pages (#120). `prompt` is Prompts.askUser over the players' view
/// only, `schema` is Schema.tableReply for the world. Never part of a turn: the caller settles and stores the answer
/// (Ask.settle, Store.appendAside), no time passes, and the call is not queued in `engine.Calls`.
let ask (engine: Engine) (schema: string) (prompt: string) (ct: CancellationToken) =
    task {
        let! result, _, _ = Llm.runJson<Schema.TableReply> engine.Asker "answer" schema prompt ct

        return
            result
            |> Result.map (fun (reply: Schema.TableReply) ->
                match reply.Reply with
                | Schema.Told told ->
                    Schema.Told
                        { told with
                            Answer = Prompts.tidyAnswer told.Answer }
                | Schema.NeedsCheck needed ->
                    Schema.NeedsCheck
                        { needed with
                            Answer = Prompts.tidyAnswer needed.Answer })
            // The first line is for the reader; the rest went to the logs with the call.
            |> Result.mapError (fun error -> error.Split('\n')[0])
    }

// ---------- The plot step (#30, docs/design/dm-notebook.md §3) ----------

/// The plot step's model calls, so a fake can stand in for them (the server's fake engine, the tests).
type Plotter =
    {
        /// A yes/no side question about the page just written: the agent's name, the rule, and the question for an
        /// option order. The odds in each order (Prompts.yesNoOrders); None where there were none.
        Odds:
            string
                -> string
                -> (string list -> string)
                -> CancellationToken
                -> Threading.Tasks.Task<Map<string, float> option list>
        /// The plotter's whole plan for a world, from Prompts.plotUser.
        Plan: World -> string -> CancellationToken -> Threading.Tasks.Task<Result<Plot.Plan, string>>
        /// The plotter's next scene alone, from Prompts.plotUser.
        Scene: string -> CancellationToken -> Threading.Tasks.Task<Result<Plot.NextScene, string>>
    }

/// The plot step's calls against the model. Never part of a turn: none is queued in `engine.Calls`.
let plotter (engine: Engine) : Plotter =
    let firstLine (error: string) = error.Split('\n')[0]

    { Odds = fun agent rule question ct -> yesNoOdds engine agent rule question ct
      Plan =
        fun world prompt ct ->
            task {
                use span = Telemetry.span "plot"
                let! result, _, _ = Llm.runJson<Plot.Plan> engine.Plotter "plan" (Schema.plan world) prompt ct
                return result |> Result.mapError firstLine
            }
      Scene =
        fun prompt ct ->
            task {
                use span = Telemetry.span "plot"
                let! result, _, _ = Llm.runJson<Plot.NextScene> engine.Plotter "scene" Schema.nextScene prompt ct
                return result |> Result.mapError firstLine
            } }

/// What the plot step did after a page.
type PlotStep =
    {
        /// The notebook to record after the page; None when nothing changed.
        Notebook: DmNotebook option
        /// Why the plotter wrote nothing, when it was asked and failed (it is asked again after the next page).
        Problem: string option
    }

/// The plot step after the last of `pages` (#30): the DM's notebook moved on by one page.
/// 1. After a turn page with a notebook in play, three narrow questions about the page (the scene answered, each clue
///    that was on offer found, each running clock's plan hindered); YES needs both option orders (Notebook.yes), and
///    any failure answers no. The hinder question has its own, higher threshold (Notebook.hindered).
/// 2. Code moves the notebook (Notebook.advance): no model, no dice.
/// 3. If something is now missing (Notebook.needs: on the opening page, everything), the plotter writes it and code
///    keeps what it asked for (Notebook.merge). A plotter that fails costs nothing but its words: the notebook as code
///    moved it is still recorded. So does one that is slow: the plan call has its own `planDeadline` (#191), and when
///    it passes the step gives up on the plan, not the notebook.
/// After a round page only step 3 runs. A call that times out on its own (an HttpClient's timeout) is a failure like
/// any other; only `ct` cancels the step.
let plotStepWithin (planDeadline: TimeSpan) (calls: Plotter) (pages: Page list) (ct: CancellationToken) =
    task {
        match List.tryLast pages with
        | None -> return { Notebook = None; Problem = None }
        | Some last ->
            let world = Evolve.ofPages pages
            let before = world.Notebook

            let ask accepted agent rule question =
                task {
                    try
                        let! odds = calls.Odds agent rule question ct
                        return accepted odds
                    with
                    | :? OperationCanceledException when ct.IsCancellationRequested ->
                        return raise (OperationCanceledException ct)
                    | _ -> return false
                }

            let! advanced =
                if last.Number = 0 || last.Round.IsSome || Notebook.isEmpty before then
                    Threading.Tasks.Task.FromResult before
                else
                    task {
                        // What the Resolver was shown when it wrote the page: the world before it.
                        let shown = Evolve.ofPages (List.truncate (pages.Length - 1) pages)

                        let! sceneAnswered =
                            match before.Scene with
                            | Some scene ->
                                ask
                                    Notebook.yes
                                    "scenecheck"
                                    Prompts.sceneRule
                                    (Prompts.sceneQuestion scene last.Input last.Beat)
                            | None -> Threading.Tasks.Task.FromResult false

                        let! found =
                            Notebook.cluesOnOffer shown last.Number
                            |> inOrder (fun (place, clue) ->
                                task {
                                    let! got =
                                        ask
                                            Notebook.yes
                                            "cluecheck"
                                            Prompts.clueRule
                                            (Prompts.clueQuestion clue last.Input last.Beat)

                                    return if got then Some place else None
                                })

                        let! hindered =
                            Notebook.runningClocks before
                            |> inOrder (fun (index, clock) ->
                                task {
                                    let! setBack =
                                        ask
                                            Notebook.hindered
                                            "hindercheck"
                                            Prompts.hinderRule
                                            (Prompts.hinderQuestion clock last.Input last.Beat)

                                    return if setBack then Some index else None
                                })

                        return
                            Notebook.advance
                                pages
                                { SceneAnswered = sceneAnswered
                                  Found = List.choose id found
                                  Hindered = List.choose id hindered }
                    }

            let wanted = Notebook.needs advanced

            let! planned, problem =
                if not wanted.Any then
                    Threading.Tasks.Task.FromResult(advanced, None)
                else
                    task {
                        let lastScene =
                            advanced.Pending
                            |> List.tryPick (fun note ->
                                match note with
                                | SceneOver question -> Some question
                                | _ -> None)

                        let prompt =
                            Prompts.plotUser (Evolve.fold world [ NotebookUpdated advanced ]) pages wanted lastScene

                        let! plan =
                            task {
                                // The plan's own deadline (#191), inside the caller's: a plotter that never answers
                                // (even one that ignores its token) is left behind, and the moved notebook is kept.
                                use limit = CancellationTokenSource.CreateLinkedTokenSource ct
                                limit.CancelAfter planDeadline

                                try
                                    let call =
                                        if wanted.Secret || wanted.Clock then
                                            calls.Plan world prompt limit.Token
                                        else
                                            task {
                                                let! next = calls.Scene prompt limit.Token

                                                return
                                                    next
                                                    |> Result.map (fun (next: Plot.NextScene) ->
                                                        ({ Secrets = []
                                                           Clocks = []
                                                           Scene = next.Scene }
                                                        : Plot.Plan))
                                            }

                                    return! call.WaitAsync limit.Token
                                with
                                | :? OperationCanceledException when ct.IsCancellationRequested ->
                                    return raise (OperationCanceledException ct)
                                | :? OperationCanceledException when limit.IsCancellationRequested ->
                                    return Error $"no plan within {planDeadline.TotalSeconds} s"
                                | error -> return Error $"transport: {error.Message}"
                            }

                        match plan with
                        | Ok plan ->
                            let merged = Notebook.merge world last.Number wanted plan advanced

                            // #201: a scene drafted after a turn page must not ask about what that page settled.
                            match merged.Scene with
                            | Some scene when
                                scene.Began = last.Number
                                && merged.Scene <> advanced.Scene
                                && last.Number > 0
                                && last.Round.IsNone
                                ->
                                let! stale =
                                    ask
                                        Notebook.stale
                                        "stalecheck"
                                        Prompts.staleRule
                                        (Prompts.staleQuestion scene last.Input last.Beat)

                                return (if stale then { merged with Scene = advanced.Scene } else merged), None
                            | _ -> return merged, None
                        | Error error -> return advanced, Some error
                    }

            return
                { Notebook = (if planned = before then None else Some planned)
                  Problem = problem }
    }

/// How long the plotter may take to write its plan (#191): well inside the server's own deadline for the whole step
/// (Plots.deadline, 3 minutes), so a slow plotter still leaves time to record the moved notebook. Plot steps take
/// p95 2.6 s (docs/design/dm-notebook.md).
let planDeadline = TimeSpan.FromMinutes 1.0

/// The plot step with the plotter's usual deadline (`planDeadline`).
let plotStep calls pages ct = plotStepWithin planDeadline calls pages ct
