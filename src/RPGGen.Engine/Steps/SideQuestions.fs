/// The side questions asked beside a page: the no-magic check, the picture cast, rulings, objects, target and attack.
module RPGGen.Engine.SideQuestions

open System
open System.Diagnostics
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// The no-magic question (#129, docs/design/no-magic-question.md): each action Mundane.asked about, in both orders,
/// with the player's words for a single action and otherwise the action's intent (as the roll check; a no is then asked
/// again of the player's words, docs/design/only-magic.md), and the world's
/// Magic line. `put` asks one question (noMagicOdds, or a fake in tests). Each action after its verdict
/// (Mundane.settle; `players`, the world as the players know it, for its reason), with the odds and call of each order asked; none for an action not asked.
let noMagicCheck
    (put:
        string
            -> (string list -> string)
            -> CancellationToken
            -> Threading.Tasks.Task<(Map<string, float> option * Llm.CallRecord) list>)
    (players: World)
    (world: World)
    (input: string)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    let rule = QuestionPrompts.noMagicRule world.Bible.Magic

    actions
    |> inOrder (fun action ->
        task {
            if Mundane.asked world input action then
                let text = if actions.Length = 1 then input else action.Intent
                let! answers = put rule (QuestionPrompts.noMagicQuestion text) ct

                let name =
                    world.Characters.TryFind action.Actor
                    |> Option.map _.Name
                    |> Option.defaultValue (Id.character action.Actor)

                let settled = Mundane.settle name action (List.map fst answers)

                // With several acts the question read the Interpreter's wording, which may have added the magic. The no
                // stands only if the player's own words say so too (docs/design/only-magic.md).
                let! settled, answers =
                    task {
                        if actions.Length = 1 || settled = action then
                            return settled, answers
                        else
                            let! own = put rule (QuestionPrompts.ownWordsMagicQuestion input name) ct
                            let stands = Mundane.needsMagic (List.map fst own)
                            return (if stands then settled else action), answers @ own
                    }

                let settled =
                    match (if settled = action then None else CastChoice.whyNoMagic players input action) with
                    | Some why -> { settled with Kind = Impossible why }
                    | None -> settled

                return settled, answers
            else
                return action, []
        })

/// The no-magic question against the engine's model.
let noMagicOdds (engine: Engine) =
    fun rule question ct ->
        askClosed engine "magiccheck" rule Mundane.words Mundane.needsMagic question QuestionPrompts.yesNoOrders ct

/// The cast question (#183, docs/design/picture-cast.md): for each person present outside the standing party (sheet
/// order), "is this person in the picture?" in both orders. `odds` asks one question (yesNoOdds, or a fake in tests).
/// The chosen ids (Illustrate.chosenFrom; None when some odds are missing) and the seconds taken. Nobody to ask: no
/// call, Some [].
let private castQuestion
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
                            QuestionPrompts.castRule
                            (QuestionPrompts.castQuestion character.Name (Illustrate.looks character) shot)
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
                PlayersView.present world
                |> List.filter (fun other -> other.Id <> character.Id)
                |> List.map (fun other -> other.Name, Illustrate.looks other)

            let! answers =
                odds
                    QuestionPrompts.castTiebreakRule
                    (QuestionPrompts.castTiebreakQuestion character.Name (Illustrate.looks character) others shot)
                    ct

            // Whether the tiebreak gave odds, so only an answer it gave counts as overturning the name match (#259).
            return
                match Illustrate.chosenFrom [ character.Id, answers ] with
                | Some chosen -> character.Id, not chosen.IsEmpty, true
                | None -> character.Id, List.contains character.Id asked, false
        })

/// What the cast rule did on a page (#259): people the cast question asked about, people the tiebreak was asked
/// about, and tiebreaks that went against the name match.
type CastCounts =
    { Asked: int
      Tiebreaks: int
      Overturned: int }

/// The picture's cast choice (#183): the cast question, then the name match (Illustrate.namedOutside), and where the
/// two disagree on a person the tiebreak question decides (QuestionPrompts.castTiebreakQuestion; docs/design/picture-cast.md
/// section 6). None when the question gave no answer: the page keeps the name match. The seconds taken, the tiebreak
/// included, and what the rule did (`CastCounts`, #259).
let castChoiceCounted odds (world: World) (shot: string) (ct: CancellationToken) =
    task {
        let clock = Diagnostics.Stopwatch.StartNew()
        let! asked, _ = castQuestion odds world shot ct
        let named = Illustrate.namedOutside world shot
        let people = (Illustrate.outsideParty world).Length

        let! chosen, tiebreaks, overturned =
            match asked with
            | None -> Threading.Tasks.Task.FromResult(None, 0, 0)
            | Some ids ->
                let agreed = ids |> List.filter (fun id -> List.contains id named)

                task {
                    let disputed =
                        Illustrate.outsideParty world
                        |> List.filter (fun character ->
                            List.contains character.Id ids <> List.contains character.Id named)

                    let! decided = tiebreak odds world shot ids disputed ct

                    let kept =
                        decided |> List.filter (fun (_, inPicture, _) -> inPicture) |> List.map (fun (id, _, _) -> id)

                    let overturned =
                        decided
                        |> List.filter (fun (id, inPicture, answered) ->
                            answered && inPicture <> List.contains id named)
                        |> List.length

                    return
                        Illustrate.outsideParty world
                        |> List.map _.Id
                        |> List.filter (fun id -> List.contains id agreed || List.contains id kept)
                        |> Some,
                        decided.Length,
                        overturned
                }

        return
            chosen,
            clock.Elapsed.TotalSeconds,
            { Asked = people
              Tiebreaks = tiebreaks
              Overturned = overturned }
    }

/// `castChoiceCounted` without the counts: the chosen ids and the seconds taken.
let castChoice odds (world: World) (shot: string) (ct: CancellationToken) =
    task {
        let! chosen, seconds, _ = castChoiceCounted odds world shot ct
        return chosen, seconds
    }

/// Where the picture is set (#373, #374): the setting question about the shot, then the look question about the place's
/// look (a place without one has nothing to disagree). An answer stands when both orders give it at least 0.8 of the odds; None when
/// either question has none: the prompt then says no more than the look.
let askSetting odds (world: World) (shot: string) (ct: CancellationToken) =
    let place = World.tryLocation world.PartyLocation world

    let ask question =
        odds QuestionPrompts.settingRule question ct
        |> Task.map (Odds.verdict 0.8 [ "YES"; "NO" ] >> Option.map ((=) "YES"))

    taskOption {
        let! underSky = ask (QuestionPrompts.settingQuestion place shot)

        let! lookUnderSky =
            match place |> Option.map _.Visual |> Option.filter (String.IsNullOrWhiteSpace >> not) with
            | Some look -> ask (QuestionPrompts.lookQuestion look)
            | None -> TaskOption.some underSky

        return
            { UnderSky = underSky
              LookFits = (lookUnderSky = underSky) }
    }

/// The setting questions against the engine's model.
let settingOdds (engine: Engine) = fun rule question ct -> yesNoOdds engine "settingcheck" rule question ct

/// The ruling question for one action (#181, docs/design/rulings-questions.md), if a ruling may read it: an
/// contest of strength, a no-roll act by someone holding a healing potion whose words name a potion or a drink, a
/// Medicine check with two or more dying here. Its rule, its options, its wording for an option order, and how its
/// odds (one per order) read as an answer. Lay on Hands on someone Poisoned is not asked: the words decide cure or
/// heal.
let rulingQuestion (world: World) (action: PlannedAction) =
    match Rulings.contestAsked world action, Rulings.drinkAsked world action, Rulings.tendAsked world action with
    | Some(actor, loser), _, _ ->
        Some(
            QuestionPrompts.contestRule,
            QuestionPrompts.contestOptions actor.Name loser.Name,
            QuestionPrompts.contestQuestion action.Intent actor.Name loser.Name,
            Rulings.contestVerdict >> Option.map ContestAnswer
        )
    | _, Some(actor, potion), _ ->
        Some(
            QuestionPrompts.drinkRule,
            QuestionPrompts.drinkOptions actor.Name potion.Name,
            QuestionPrompts.drinkQuestion action.Intent actor.Name potion.Name,
            Rulings.drinkVerdict >> Option.map DrinkAnswer
        )
    | _, _, Some(healer, dying, words) ->
        Some(
            QuestionPrompts.tendRule,
            QuestionPrompts.tendOptions dying words,
            QuestionPrompts.tendQuestion action.Intent healer.Name,
            Rulings.tendVerdict words >> Option.map TendAnswer
        )
    | _ -> None

/// One ruling question asked (#181): the odds in each option order asked ("rulingcheck", Rulings verdicts), the answer if
/// they are clear in both, and the calls. None when no ruling reads this action.
let askRuling (engine: Engine) (world: World) (action: PlannedAction) (ct: CancellationToken) =
    task {
        match rulingQuestion world action with
        | None -> return None
        | Some(rule, options, wording, read) ->
            let! answers =
                askClosed
                    engine
                    "rulingcheck"
                    rule
                    (List.map fst options)
                    (read >> Option.isSome)
                    wording
                    (QuestionPrompts.rulingOrders options)
                    ct

            let odds = answers |> List.map fst
            return Some(odds, read odds, answers |> List.map snd)
    }

/// The members who stay when the orders take the party out of the fight (#397): one question for each member of
/// `Leaving.asked`, in both option orders; whoever does not clearly go stays, a failed call included.
let askWhoStays (engine: Engine) (world: World) (input: string) members (answer: Orders.RoundOrders) ct =
    task {
        let party = world.Party |> List.map (fun id -> world.Characters[id].Name)

        let! answered =
            Leaving.asked world input members answer
            |> inOrder (fun id ->
                task {
                    let hero = world.Characters[id].Name

                    let! answers =
                        askClosed
                            engine
                            "leavecheck"
                            QuestionPrompts.leaveRule
                            [ "GO"; "STAY" ]
                            Rulings.leaveVerdict
                            (QuestionPrompts.leaveQuestion input party hero)
                            (QuestionPrompts.rulingOrders (QuestionPrompts.leaveOptions hero))
                            ct

                    return id, Rulings.leaveVerdict (List.map fst answers), List.map snd answers
                })

        let stay = answered |> List.filter (fun (_, goes, _) -> not goes) |> List.map (fun (id, _, _) -> id)

        return
            stay,
            (answered |> List.collect (fun (_, _, calls) -> calls))
            @ markers "leaveasked" answered.Length
            @ markers "leavestayed" stay.Length
    }

/// The skill or ability an act rolls, in one word ("Deception"); a check is all the edge question is asked about.
let private checkName (check: CheckKind) =
    match check with
    | SkillCheck skill -> string skill
    | AbilityCheck ability
    | SavingThrow ability -> string ability

let private rolledFor (kind: ActionKind) =
    match kind with
    | Check(_, check, _, _, _)
    | Contest(check, _, _) -> checkName check
    | _ -> "a check"

/// What this act gives against the foe if it is won (#398): the odds in each option order asked, the answer if they are
/// clear in both, and the calls.
let askEdge (engine: Engine) (intent: string) (actor: string) (rolled: string) (foe: string) (ct: CancellationToken) =
    task {
        let! answers =
            askClosed
                engine
                "edgecheck"
                QuestionPrompts.edgeRule
                (List.map fst Rulings.edgeWords)
                (Rulings.edgeVerdict >> Option.isSome)
                (QuestionPrompts.edgeQuestion intent actor rolled foe)
                (QuestionPrompts.rulingOrders (QuestionPrompts.edgeOptions actor foe))
                ct

        let odds = answers |> List.map fst
        return odds, Rulings.edgeVerdict odds, answers |> List.map snd
    }

/// Whether this act gets its hero out of the way (#547): the odds in each option order asked, and the calls.
let askClear (engine: Engine) (intent: string) (actor: string) (rolled: string) (ct: CancellationToken) =
    task {
        let! answers =
            askClosed
                engine
                "clearcheck"
                QuestionPrompts.clearRule
                Rulings.clearWords
                Rulings.clearVerdict
                (QuestionPrompts.clearQuestion intent actor rolled)
                (QuestionPrompts.rulingOrders (QuestionPrompts.clearOptions actor))
                ct

        return List.map fst answers, List.map snd answers
    }

/// Whether this act is a deed at the story's great moment: the odds in each option order asked, and the calls.
let askDeed (engine: Engine) (moment: DeedPrompts.Moment) (input: string) (actor: string) (intent: string) ct =
    task {
        let! answers =
            askClosed
                engine
                "deedcheck"
                DeedPrompts.rule
                Deeds.words
                (Deeds.isDeed moment.Settles.IsSome)
                (DeedPrompts.question moment input actor intent)
                QuestionPrompts.yesNoOrders
                ct

        return List.map fst answers, List.map snd answers
    }

/// What one act gives if it is won: the edge question, and for a bodily act that does nothing to the foe whether it gets
/// the hero out of the way (#547). The edge play uses, whether the edge question was clear, and the calls.
let askAct (engine: Engine) (intent: string) (actor: string) (check: CheckKind) (foe: string) (ct: CancellationToken) =
    task {
        let rolled = checkName check
        let! odds, answer, calls = askEdge engine intent actor rolled foe ct

        match answer with
        | Some NoEdge when Edges.isBodily check ->
            let! odds, clearCalls = askClear engine intent actor rolled ct
            let isClear = Rulings.clearVerdict odds

            return
                Some(if isClear then Clear else NoEdge),
                true,
                calls @ clearCalls @ markers "clearasked" 1 @ markers "clearused" (if isClear then 1 else 0)
        // Unclear odds hinder the foe; a failed call, in either order, gives nothing.
        | None when List.forall Option.isSome odds -> return Some Hinder, false, calls
        | _ -> return answer, answer.IsSome, calls
    }

/// The edge question for each act of the round that may win one (`Edges.asked`), on top of the rulings' answers: a
/// contest's own answer comes first, and only one that found no hold or shove is asked about. `foes`: the round's foes,
/// the nearest first; none off a round page. An unclear answer hinders the foe.
let askEdges
    (engine: Engine)
    (world: World)
    (foes: CharacterId list)
    (answers: RulingAnswers)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    task {
        let! asked =
            actions
            |> List.choose (fun action ->
                match action.Kind with
                | Check(_, check, _, _, _)
                | Contest(check, _, _) ->
                    Edges.asked (RulingAnswers.tryFind answers action) world foes action
                    |> Option.map (fun aimed -> action, check, aimed)
                | _ -> None)
            |> inOrder (fun (action, check, (actor, foe)) ->
                task {
                    let! edge, isClear, calls = askAct engine action.Intent actor.Name check foe.Name ct

                    return
                        edge |> Option.map (fun edge -> (action.Actor, action.Intent), EdgeAnswer(foe.Id, edge)),
                        isClear,
                        calls
                })

        let found = asked |> List.choose (fun (edge, _, _) -> edge)
        let clear = asked |> List.filter (fun (_, clear, _) -> clear)

        return
            found |> List.fold (fun kept (key, answer) -> Map.add key answer kept) answers,
            (asked |> List.collect (fun (_, _, calls) -> calls))
            @ markers "edgeasked" asked.Length
            @ markers "edgeused" clear.Length
    }

/// What one kind of foe wants (#399): its aim (`Aims.chosen`), each order's list with its odds, and the calls. No question for
/// a kind with one aim only. The question holds who the foe is, so its span is the DM's.
let askAim (engine: Engine) (world: World) (foes: Character list) (wants: string option) (page: string) ct =
    task {
        match Aims.mayWant foes.Head with
        | [ only ] -> return only, [], []
        | aims ->
            let words = Creatures.letters aims.Length

            let! answers =
                [ aims; List.rev aims ]
                |> inOrder (fun order ->
                    task {
                        let wording = AimPrompts.question world foes wants page order
                        let! odds, call = askSecretOdds engine "aimcheck" AimPrompts.rule wording words ct
                        return (order, odds), call
                    })

            let orders = answers |> List.map fst
            return Aims.chosen orders, orders, answers |> List.map snd
    }

/// What a hero has from this won act (#400): the odds in each option order asked, the gain if it is clear in both, and the
/// calls. `who`, `what`: the names.
let askGain (engine: Engine) (intent: string) (actor: string) (rolled: string) who what (gains: WonTries.Gain list) ct =
    task {
        let! answers =
            askClosed
                engine
                "gaincheck"
                QuestionPrompts.gainRule
                (List.map fst (WonTries.words gains) @ [ WonTries.none ])
                (WonTries.verdict gains >> Option.isSome)
                (QuestionPrompts.gainQuestion intent actor rolled)
                (QuestionPrompts.rulingOrders (QuestionPrompts.gainOptions actor who what gains))
                ct

        let odds = answers |> List.map fst
        return odds, WonTries.verdict gains odds, answers |> List.map snd
    }

/// The tries of a round (#400), in turn order: who took the turn, code's line for it (`Prompts.tryLine`) and the events of
/// what the try gave. The question is asked for a won try that the dice gave nothing. All of it is told as it was when the
/// turn was over (`RoundOutcome.Taken`), whatever came after it.
let tellTries (engine: Engine) (answers: RulingAnswers) (round: RoundTurns.Round) (outcome: RoundOutcome) ct =
    task {
        // Whether a foe gives up when told to is settled after every turn, and belongs to the turn that told it to.
        let refusals =
            outcome.Events
            |> List.filter (function
                | EdgeWon edge -> edge.Kind = EdgeKind.Steeled
                | _ -> false)

        let! told =
            round.Turns
            |> List.filter Prompts.tellsTurn
            |> List.choose (fun turn ->
                option {
                    let! taken = outcome.Taken.TryFind turn.Who
                    let ended = Evolve.fold taken.Began taken.Events
                    let! made = TryLines.ofTurn ended turn

                    let isDemand =
                        taken.Events
                        |> List.exists (function
                            | EdgeWon edge -> edge.By = turn.Who && edge.Kind = EdgeKind.Unbalanced
                            | _ -> false)

                    let made = { made with IsDemand = isDemand }
                    return turn, taken, ended, made
                })
            |> inOrder (fun (turn, taken, ended, made) ->
                task {
                    let line = Prompts.tryLine ended turn made

                    match
                        TryLines.known ended (taken.Events @ refusals) (RulingAnswers.tryFind answers made.Order) made
                    with
                    | Some result -> return (turn.Who, line result, []), []
                    | None ->
                        let gains = WonTries.offered ended (WonTries.watched taken.Began made.Order) made.Order

                        let! _, gain, calls =
                            askGain
                                engine
                                made.Order.Intent
                                (Slice.name ended turn.Who)
                                (rolledFor made.Order.Kind)
                                (Slice.name ended)
                                (fun thing -> ended.Items[thing].Name)
                                gains
                                ct

                        // With no clear answer the line says only that the hero manages it: the Resolver told such a
                        // win as a failure.
                        let said =
                            gain |> Option.map (TryLines.gained ended turn.Who) |> Option.defaultValue "" |> line

                        // The hero may have fallen since, but holds what they took.
                        let events =
                            gain |> Option.map (WonTries.events outcome.World turn.Who) |> Option.defaultValue []

                        return
                            (turn.Who, said, events),
                            calls @ markers "wontryasked" 1 @ markers "wontrytold" (if gain.IsSome then 1 else 0)
                })

        return List.map fst told, List.collect snd told
    }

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

        // Counted in the page timings (#259): rulings asked, and answers clear enough to be used over the words.
        let asks = asked |> List.filter (fun (_, calls) -> not calls.IsEmpty) |> List.length

        return answers, (asked |> List.collect snd) @ markers "rulingasked" asks @ markers "rulingused" answers.Count
    }

/// The object copier's schema over these ids (#247: the Interpreter's view, `Schema.Ids.ofSeen`, so no hidden person's
/// id is an enum value).
let copierSchema (ids: Schema.Ids) = Schema.forType<CopiedObjects> ids

/// The lack question (#456) about the thing an act is about to be refused for, in both orders. `carries`: the names of what
/// the hero holds.
let askLack (engine: Engine) (hero: string) (carries: string list) (intent: string) (words: string) (input: string) ct =
    askClosed
        engine
        "lackcheck"
        QuestionPrompts.lackRule
        Objects.lackAnswers
        everyOrder
        (QuestionPrompts.lackQuestion hero carries intent (Objects.bare words) input)
        QuestionPrompts.lackOrders
        ct

/// The object check (Core/Objects.fs): the player gave the actor something nobody has. The words are copied by their
/// own call; inside the Interpreter the extra field shifted roll choices (DECISIONS 8 Dec). Returns the checked
/// actions and the calls (the copier, then the owner questions). `ids`: what the copier's schema may name. `shown`: the words of
/// the page before.
let checkObjects
    (engine: Engine)
    (world: World)
    (ids: Schema.Ids)
    (shown: string)
    (input: string)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    task {
        let open' = actions |> List.filter (fun action -> not action.Kind.IsImpossible)

        // The copy call is made only where some copy could refuse an action.
        let mayRefuse =
            Objects.mayCue input
            && open'
               |> List.exists (fun action -> Objects.mayRefuse shown world world.Characters[action.Actor] input action)

        let! copied, objectsCall =
            if not mayRefuse then
                Threading.Tasks.Task.FromResult(Map.empty, None)
            else
                task {
                    use copySpan = Telemetry.span "objects"
                    let schema = copierSchema ids

                    let! copyResult, copyCall =
                        tryJson<CopiedObjects>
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
                        askClosed
                            engine
                            "ownercheck"
                            QuestionPrompts.ownerRule
                            [ "OWN"; "OTHER" ]
                            Objects.someoneElses
                            (QuestionPrompts.ownerQuestion world.Characters[actor].Name (Objects.bare words) input)
                            QuestionPrompts.ownerOrders
                            ct

                    return actor, answers
                })

        let othersThings =
            owners
            |> List.filter (fun (_, answers) -> Objects.someoneElses (answers |> List.map fst))
            |> List.map fst
            |> Set.ofList

        // Counted in the page timings (#259): owner questions asked, and those answered OTHER (the check let go).
        let ownerCalls =
            (owners |> List.collect (snd >> List.map snd))
            @ markers "ownerasked" owners.Length
            @ markers "ownerother" othersThings.Count

        let copied = copied |> Map.filter (fun actor _ -> not (othersThings.Contains actor))

        // The lack question (#456): before the check refuses an act for a thing the player gave the hero, is it one that
        // the act needs and the hero has not got? Any failure keeps the refusal.
        let! judged =
            actions
            |> inOrder (fun action ->
                task {
                    let actor = world.Characters[action.Actor]
                    let words = copied.TryFind action.Actor

                    let refusal =
                        if action.Kind.IsImpossible then
                            None
                        else
                            Objects.checkAction shown world actor input action words

                    match refusal, words with
                    | Some reason, Some words when Objects.asksLack actor words reason ->
                        let carries =
                            World.itemsHeldBy actor.Id world
                            |> List.collect (fun item -> item.Name :: Packs.told world item)

                        let! answers = askLack engine actor.Name carries action.Intent words input ct
                        let kept = if Objects.notLacking (answers |> List.map fst) then None else refusal
                        return kept, Some answers
                    | _ -> return refusal, None
                })

        let checkedActions =
            List.zip actions judged
            |> List.map (fun (action, (refusal, _)) ->
                match refusal with
                | Some reason -> { action with Kind = Impossible reason }
                | None -> action)

        let lacks =
            judged
            |> List.choose (fun (refusal, answers) -> answers |> Option.map (fun asked -> refusal, asked))

        // Counted in the page timings (#259): lack questions asked, and those that let the refusal go.
        let lackCalls =
            (lacks |> List.collect (snd >> List.map snd))
            @ markers "lackasked" lacks.Length
            @ markers "lackfreed" (lacks |> List.filter (fst >> Option.isNone) |> List.length)

        // Counted in the page timings as "objectrefused" (#259): actions the object check refused.
        let refused =
            List.zip actions checkedActions
            |> List.filter (fun (before, after) -> before <> after)
            |> List.length

        return checkedActions, Option.toList objectsCall @ ownerCalls @ lackCalls @ markers "objectrefused" refused
    }

/// The target question (#135, docs/design/sticky-dcs.md) for one action: for a skill or ability check, which of the
/// things and exits here it is made against, or none, as the check's `against`; any other action, or nothing here,
/// is returned as it is with no call. A failed call leaves the check with no target, as before #135. A step of its
/// own (with `Obstacles.settle` and `Obstacles.rolling` for the DC store), so another flow can reuse it (#178).
let private askTarget (engine: Engine) (world: World) (input: string) (action: PlannedAction) (ct: CancellationToken) =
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

            let! result, call =
                tryJson<TargetReply>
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
let askTargets (engine: Engine) (world: World) (input: string) (actions: PlannedAction list) (ct: CancellationToken) =
    task {
        let! answered = actions |> inOrder (fun action -> askTarget engine world input action ct)
        return answered |> List.map fst, answered |> List.choose snd
    }

/// Only party members act on the player's word (foes act on code's orders in a round).
let partyOnly (world: World) (action: PlannedAction) =
    if not (world.Party |> List.contains action.Actor) then
        { action with
            Kind = Impossible Commands.onlyTheParty }
    else
        action

/// The strike question (#317, docs/design/ready-question.md) for one action: for a party member's attack
/// (`AttackChoice.asks`), whether the player's words have that hero strike now. Asked again in the other order only when the
/// first says no blow; `AttackChoice.settleStrike` applies the odds. Any other action is returned as it is, with no call.
let askStrike (engine: Engine) (world: World) (input: string) (action: PlannedAction) (ct: CancellationToken) =
    task {
        if not (AttackChoice.asks world action) then
            return action, []
        else
            let! answers =
                askClosed
                    engine
                    "strikecheck"
                    QuestionPrompts.strikeRule
                    AttackChoice.strikeWords
                    AttackChoice.noBlow
                    (QuestionPrompts.strikeQuestion input world.Characters[action.Actor].Name)
                    QuestionPrompts.strikeOrders
                    ct

            let settled = AttackChoice.settleStrike action (answers |> List.map fst)

            // Counted in the page timings (#259): asked, and the attack taken away.
            return
                settled,
                (answers |> List.map snd)
                @ [ marker "strikeasked" ]
                @ markers "strikenone" (if settled <> action then 1 else 0)
                @ markers "strikefailed" (answers |> List.filter (fst >> Option.isNone) |> List.length)
    }

/// The answer question (#492, docs/design/dangers.md): while somebody who can speak threatens the party, whether the player's
/// line does what was asked or answers it plainly. Those acts then need no roll, and the danger ends (`Dangers.obeyed`). In
/// doubt, or on a failed call, the acts stay as they are. `pages`: before the page being written.
let askObeyed (engine: Engine) (pages: Page list) (world: World) (input: string) (actions: PlannedAction list) ct =
    task {
        let waiting =
            Dangers.live pages world
            |> Option.bind (fun danger -> world.Characters.TryFind danger.Foe)
            |> Option.filter (fun foe -> Srd.talks foe.StatBlock && Dangers.mayBeObeyed world foe.Id actions)

        match waiting, List.tryLast pages with
        | Some foe, Some page ->
            let party = World.heroes world |> List.map _.Name

            let! answers =
                askClosed
                    engine
                    "obeycheck"
                    QuestionPrompts.obeyRule
                    Dangers.obeyWords
                    Dangers.obeys
                    (QuestionPrompts.obeyQuestion page.Narration foe.Name input party)
                    QuestionPrompts.obeyOrders
                    ct

            let isAnswer = answers |> List.map fst |> Dangers.obeys

            return
                (if isAnswer then Dangers.settleObeyed world foe.Id actions else actions),
                List.map snd answers @ markers "obeyasked" 1 @ markers "obeyed" (if isAnswer then 1 else 0)
        | _ -> return actions, []
    }

/// The skill question (#351, docs/design/lost-skill.md): does this act call on that skill? Asked again in the other order only when
/// the first says so. With each order's odds and call.
let askSkill (engine: Engine) (skill: Skill) (hero: string) (intent: string) (reason: string) (ct: CancellationToken) =
    askClosed
        engine
        "skillcheck"
        QuestionPrompts.skillRule
        [ "YES"; "NO" ]
        Mechanics.isSkill
        (QuestionPrompts.skillQuestion skill hero intent reason)
        QuestionPrompts.yesNoOrders
        ct

/// A plain check that may have lost its skill (`Mechanics.mayLoseSkill`) gets it back on a clear yes. Any other action is
/// returned as it is, with no call.
let askLostSkill (engine: Engine) (world: World) (action: PlannedAction) (ct: CancellationToken) =
    task {
        match Mechanics.mayLoseSkill world action, action.Kind with
        | Some skill, Check(reason, _, _, _, _) ->
            let! answers = askSkill engine skill world.Characters[action.Actor].Name action.Intent reason ct
            let settled = Mechanics.withSkill skill (List.map fst answers) action

            return
                settled,
                List.map snd answers
                @ markers "skillasked" 1
                @ markers "skillfound" (if settled <> action then 1 else 0)
        | _ -> return action, []
    }

/// The fist question (#543, docs/design/fist-for-weapon.md): do the player's words tell of a blow with this hero's own body, or
/// leave open what it is made with? Whether `answer` is clear in both orders (the other is asked only when the first says so),
/// with each order's odds and call.
let askFist (engine: Engine) (input: string) (hero: string) (answer: string) (ct: CancellationToken) =
    task {
        let! answers =
            askClosed
                engine
                "fistcheck"
                QuestionPrompts.fistRule
                AttackChoice.fistWords
                (AttackChoice.fistIs answer)
                (QuestionPrompts.fistQuestion input hero)
                QuestionPrompts.fistOrders
                ct

        return AttackChoice.fistIs answer (answers |> List.map fst), answers
    }

/// The attack question's weapon answer, or the Interpreter's own weapon when UNARMED would take it from the hero and the
/// player's words name no part of the body (`askFist`). Any other answer is returned as it is, with no call.
let private keepWeapon engine (world: World) (input: string) (action: PlannedAction) (answer: string) ct =
    task {
        match AttackChoice.weaponTaken world action answer with
        | None -> return answer, []
        | Some weapon ->
            let! isOpen, answers = askFist engine input world.Characters[action.Actor].Name AttackChoice.Open ct

            // Counted in the page timings (#259): asked, and the weapon given back.
            return
                (if isOpen then Id.item weapon.Id else answer),
                (answers |> List.map snd) @ [ marker "fistasked" ] @ markers "fistarmed" (if isOpen then 1 else 0)
    }

/// The blow and the attack question's target; or both at the foe who gave up, when the player's words mean them (#588,
/// `AttackChoice.yieldedTarget`). With nobody like that, they are returned as they are, with no call.
let private aimAtYielded engine (world: World) (input: string) (action: PlannedAction) (answer: string) ct =
    task {
        match AttackChoice.yieldedTarget world input action answer with
        | None -> return action, answer, []
        | Some foe ->
            let actor = world.Characters[action.Actor]

            let others =
                AttackChoice.offeredTargets world actor
                |> List.filter (fun other -> other.Id <> foe.Id)
                |> List.map _.Name

            let! answers =
                askClosed
                    engine
                    "yieldedcheck"
                    QuestionPrompts.yieldedRule
                    AttackChoice.yieldedWords
                    AttackChoice.isAtYielded
                    (QuestionPrompts.yieldedQuestion input actor.Name foe.Name others)
                    QuestionPrompts.yieldedOrders
                    ct

            let isAtThem = AttackChoice.isAtYielded (answers |> List.map fst)

            // Counted in the page timings (#259): asked, and the blow that is at them.
            return
                (if isAtThem then AttackChoice.atYielded action foe else action),
                (if isAtThem then Id.character foe.Id else answer),
                (answers |> List.map snd)
                @ [ marker "yieldedasked" ]
                @ markers "yieldedstruck" (if isAtThem then 1 else 0)
    }

/// A blow, a striking feature or a harmful spell without the beaten or tied up people whom the player's words do not name, each kept only
/// when the yielded question says that it is at them. With nobody left it is not done. Those whom only the player's words name are
/// named in the intent too, which every later guard reads.
let askAtSpent (engine: Engine) (world: World) (input: string) (action: PlannedAction) (ct: CancellationToken) =
    task {
        let actor =
            world.Characters.TryFind action.Actor
            |> Option.filter (fun actor -> List.contains actor.Id world.Party)

        let targets =
            match action.Kind, actor with
            | Cast(spell, targets), Some _ when RightTarget.harms spell -> targets
            | Attack(target, _), Some _ -> [ target ]
            | UseFeature(feature, Some target), Some actor ->
                let isSpark =
                    feature = FeatureId "divine-spark"
                    && world.Characters.TryFind target
                       |> Option.exists (fun person -> Mechanics.isSearing actor person action.Intent)

                if RightTarget.isStrike action.Kind || isSpark then [ target ] else []
            | _ -> []

        let spent =
            targets
            |> List.choose world.Characters.TryFind
            |> List.filter (fun person -> person.Location = world.PartyLocation && RightTarget.isSpent world person)

        match actor with
        | Some actor when not spent.IsEmpty ->
            let unsaid = spent |> List.filter (RightTarget.isUnsaid world input action.Intent)

            let action =
                spent
                |> List.filter (fun person ->
                    RightTarget.givesName input person
                    && not (Cues.namesSomeone person.Name (Id.character person.Id) action.Intent))
                |> List.fold AttackChoice.atYielded action

            let! asked =
                unsaid
                |> inOrder (fun person ->
                    task {
                        let others =
                            AttackChoice.offeredTargets world actor
                            |> List.filter (fun other -> other.Id <> person.Id)
                            |> List.map _.Name

                        let! answers =
                            askClosed
                                engine
                                "yieldedcheck"
                                QuestionPrompts.yieldedRule
                                AttackChoice.yieldedWords
                                AttackChoice.isAtYielded
                                (QuestionPrompts.yieldedQuestion input actor.Name person.Name others)
                                QuestionPrompts.yieldedOrders
                                ct

                        return
                            (person, AttackChoice.isAtYielded (List.map fst answers)),
                            List.map snd answers @ [ marker "yieldedasked" ]
                    })

            let calls = List.collect snd asked
            let meant, spared = asked |> List.map fst |> List.partition snd
            let named = (action, meant) ||> List.fold (fun act (person, _) -> AttackChoice.atYielded act person)
            let left = targets |> List.filter (fun id -> spared |> List.forall (fun (person, _) -> person.Id <> id))

            let kind =
                if spared.IsEmpty then
                    action.Kind
                else
                    match action.Kind with
                    | Cast(spell, _) when not left.IsEmpty -> Cast(spell, left)
                    | _ -> Impossible(AttackChoice.nobodyReason action.Intent)

            return { named with Kind = kind }, calls
        | _ -> return action, []
    }

/// The answers with the foes left alive whom the player wants spared, of those that a hero's melee blow killed in this round's
/// play (#546), and the calls. `earlier`: what the player wrote on this fight's pages before, oldest first. With nobody
/// killed so there is no call; one whom several heroes strike down together is asked about once.
let askSpared
    (engine: Engine)
    (world: World)
    (earlier: string list)
    (input: string)
    (answers: RulingAnswers)
    felled
    ct
    =
    task {
        let! asked =
            felled
            |> List.distinctBy snd
            |> inOrder (fun (order: PlannedAction, foe) ->
                task {
                    let! odds =
                        askClosed
                            engine
                            "sparecheck"
                            QuestionPrompts.spareRule
                            Spare.words
                            Spare.isSure
                            (QuestionPrompts.spareQuestion earlier input (World.characterName world foe))
                            QuestionPrompts.spareOrders
                            ct

                    let isSpared = Spare.isSure (odds |> List.map fst)

                    return
                        (if isSpared then Some(order, foe) else None),
                        (odds |> List.map snd) @ [ marker "spareasked" ] @ markers "spared" (if isSpared then 1 else 0)
                })

        let spared =
            asked
            |> List.choose fst
            |> List.groupBy (fun (order, _) -> order.Actor, order.Intent)
            |> List.map (fun (key, foes) -> key, List.map snd foes)

        return
            spared
            |> List.fold
                (fun (answers: RulingAnswers) (key, foes) ->
                    match answers.TryFind key with
                    | Some(SpareAnswer others) -> answers.Add(key, SpareAnswer(others @ foes))
                    | _ -> answers.Add(key, SpareAnswer foes))
                answers,
            asked |> List.collect snd
    }

/// The attack question's call: whom the blow is aimed at and what it is made with, by the player's words and the action's.
let private askAttacker (engine: Engine) (world: World) (input: string) (action: PlannedAction) ct =
    let actor = world.Characters[action.Actor]

    let schema =
        Schema.forType<AttackReply>
            { Schema.Ids.Empty with
                AttackTargets = AttackChoice.offeredTargets world actor |> List.map (_.Id >> Id.character)
                Wielded = AttackChoice.offeredWeapons world actor |> List.map (_.Id >> Id.item) }

    tryJson<AttackReply> engine.Attacker "AttackReply" schema (Prompts.attackUser world input action) ct

/// A later round's order to strike with a thing, made a blow with the body when the player's words say so (#558,
/// docs/design/fight-lines.md): the fist question must say BODY and then the attack question UNARMED, at the same foe. That
/// one reads a plain intent, since the order's own may name a weapon that the player did not write. In any doubt the order
/// stands.
let private askBody
    (engine: Engine)
    (world: World)
    (voice: string)
    target
    (action: PlannedAction)
    (ct: CancellationToken)
    =
    task {
        let nameOf id = world.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)
        let hero = nameOf action.Actor
        let! isBody, answers = askFist engine voice hero AttackChoice.Body ct
        let fistCalls = answers |> List.map snd

        if not isBody then
            return action, fistCalls
        else
            let bare =
                { action with
                    Kind = Attack(target, None) }

            let plain =
                { bare with
                    Intent = $"{hero} attacks {nameOf target}" }

            let! reply, call = askAttacker engine world voice plain ct

            let isUnarmed =
                match reply with
                | Ok { Target = AttackTargetId at
                       Weapon = WieldId weapon } -> weapon = AttackChoice.Unarmed && at = Id.character target
                | Error _ -> false

            return
                (if isUnarmed then bare else action),
                fistCalls @ [ call ] @ markers "bodymade" (if isUnarmed then 1 else 0)
    }

/// The orders of a later round, each blow that the words make with the body made so (`askBody`). With several to ask about, the
/// line is asked first whether it tells of any such blow, so most rounds cost one call.
let askBodies (engine: Engine) (world: World) (input: string) (actions: PlannedAction list) (ct: CancellationToken) =
    task {
        // A threat that a hero shouts is no blow.
        let voice = Cues.outsideQuotes input

        match AttackChoice.mayBeBare world voice actions with
        | [] -> return actions, []
        | armed ->
            let! lineTells, lineCalls =
                task {
                    match armed with
                    | [ _ ] -> return true, []
                    | _ ->
                        let! odds, call =
                            askOdds
                                engine
                                "fistcheck"
                                QuestionPrompts.fistRule
                                (QuestionPrompts.anyFistQuestion voice AttackChoice.fistWords)
                                AttackChoice.fistWords
                                ct

                        return AttackChoice.mayBeBody odds, [ call ]
                }

            let! asked =
                actions
                |> inOrder (fun action ->
                    match action.Kind with
                    | Attack(target, Some _) when lineTells && List.contains action armed ->
                        askBody engine world voice target action ct
                    | _ -> Task.FromResult(action, []))

            // Counted in the page timings (#259): a page on which it was asked, and each blow made with the body.
            return List.map fst asked, lineCalls @ List.collect snd asked @ [ marker "bodyasked" ]
    }

/// Contests that the player's words make a plain blow with the body, made so (#613, docs/design/fight-lines.md): one question
/// for each, then the strike question (#317), so that one who only gets ready to kick strikes nobody. In any doubt the contest
/// stands.
let askKicks (engine: Engine) (world: World) (input: string) (actions: PlannedAction list) (ct: CancellationToken) =
    task {
        // A threat that a hero shouts is no blow.
        let voice = Cues.outsideQuotes input
        let asked = AttackChoice.mayBeKick world voice actions

        let! answered =
            actions
            |> inOrder (fun action ->
                task {
                    match action.Kind with
                    | Contest(_, opponent, _) when List.contains action asked ->
                        let! answers =
                            askClosed
                                engine
                                "kickcheck"
                                QuestionPrompts.fistRule
                                AttackChoice.kickWords
                                AttackChoice.isKick
                                (QuestionPrompts.kickQuestion voice world.Characters[action.Actor].Name)
                                QuestionPrompts.kickOrders
                                ct

                        let calls = List.map snd answers

                        if not (AttackChoice.isKick (List.map fst answers)) then
                            return action, calls
                        else
                            let kick =
                                { action with
                                    Kind = Attack(opponent, None) }

                            let! struck, strikeCalls = askStrike engine world voice kick ct
                            let isKick = struck.Kind.IsAttack

                            // Counted in the page timings (#259): each contest made a blow.
                            return
                                (if isKick then kick else action),
                                calls @ strikeCalls @ markers "kickmade" (if isKick then 1 else 0)
                    | _ -> return action, []
                })

        return List.map fst answered, List.collect snd answered
    }

/// The attack question (#180, docs/design/attack-questions.md) for one action: for a party member's attack
/// (`AttackChoice.asks`), whom it is aimed at (the people and creatures here, or NOBODY) and what it is made with (the
/// attacker's own weapons, IMPROVISED or UNARMED), as one small structured call; `AttackChoice.settle` applies the
/// answer. Any other action is returned as it is, with no call. A failed call keeps the Interpreter's attack, and
/// code's guards decide as before #180. An UNARMED against a held weapon is checked (`keepWeapon`). After a NOBODY, the blow question (#314) in both orders says whether the blow is
/// meant for a thing; `AttackChoice.settleBlow` applies it.
let askAttack (engine: Engine) (world: World) (input: string) (action: PlannedAction) (ct: CancellationToken) =
    task {
        if not (AttackChoice.asks world action) then
            return action, []
        else
            use span = Telemetry.span "attacker"
            let actor = world.Characters[action.Actor]
            let! result, call = askAttacker engine world input action ct

            match result with
            | Ok reply ->
                let (AttackTargetId answered) = reply.Target
                let! action, target, yieldedCalls = aimAtYielded engine world input action answered ct
                let (WieldId weapon) = reply.Weapon
                span.Tag("rpggen.attack.target", target)
                span.Tag("rpggen.attack.weapon", weapon)
                let isAttack = (AttackChoice.settle world input action target weapon).Kind.IsAttack

                let! weapon, fistCalls =
                    if isAttack then
                        keepWeapon engine world input action weapon ct
                    else
                        Threading.Tasks.Task.FromResult(weapon, [])

                let settled = AttackChoice.settle world input action target weapon

                if target <> AttackChoice.Nobody then
                    return settled, call :: yieldedCalls @ fistCalls
                else
                    let! answers =
                        askClosed
                            engine
                            "blowcheck"
                            QuestionPrompts.blowRule
                            AttackChoice.blowWords
                            everyOrder
                            (QuestionPrompts.blowQuestion input actor.Name action.Intent)
                            QuestionPrompts.blowOrders
                            ct

                    let final = AttackChoice.settleBlow world action weapon settled (answers |> List.map fst)

                    // Counted in the page timings (#259): asked, and the act the answer changed.
                    return
                        final,
                        call :: yieldedCalls
                        @ fistCalls
                        @ (answers |> List.map snd)
                        @ [ marker "blowasked" ]
                        @ markers "blowplayed" (if final <> settled then 1 else 0)
            | Error error ->
                span.Fail error
                return action, [ call ]
    }

/// Whom the cast question finds the spell cast on.
type private CastAim =
    | OnThese of string list
    /// Somebody at another place: the act as the cast on them.
    | OnAway of PlannedAction
    /// Somebody who is not here, and whom code does not know, by an act that stands for the cast and nothing else: a roll of the
    /// caster's own (`CastChoice.isRolledCast`), or a blow, when the words name the spell as theirs.
    | OnUnseen

/// The cast question (#333, docs/design/plain-casts.md) for one spell: whether the act is the member casting it now, and
/// on whom, asked again in the other order when the first says it is. `OnThese` when both say so, and name the same ones
/// (none for a thing or a place; for a spell that harms, those both name, or those one names when the other names none, the act is a
/// blow or the spell takes an area, and the player's words say the cast outright or name it as theirs), `OnAway` when both say that it is cast and one that it is on somebody who is not here; None otherwise.
let private askCast (engine: Engine) (world: World) (input: string) (action: PlannedAction) spell ct =
    task {
        use span = Telemetry.span "caster"
        let actor = world.Characters[action.Actor]

        let schema =
            Schema.forType<CastReply>
                { Schema.Ids.Empty with
                    AttackTargets = actor :: AttackChoice.offeredTargets world actor |> List.map (_.Id >> Id.character) }

        let ask flipped =
            task {
                let prompt = Prompts.casterUser world input action spell flipped
                let! reply, call = tryJson<CastReply> engine.Caster "CastReply" schema prompt ct

                // A spell the story tells the effect of, on the caster alone (Speak with Animals): whoever the words name,
                // it is cast on nobody else (#404).
                let isOnSelf = spell.Range.IsSelf && spell.Effect.IsNarrated

                let targets =
                    match reply with
                    | Ok { Answer = OnThing | OnPeople | OnAbsent } when isOnSelf -> Some(OnThese [])
                    | Ok { Answer = OnThing } -> Some(OnThese [])
                    | Ok { Answer = OnAbsent } ->
                        CastChoice.onAway world input spell action
                        |> Option.map OnAway
                        |> Option.orElse (
                            let mayBe = CastChoice.mayBeCast world input spell action

                            if
                                (Spells.harms spell && (mayBe || CastChoice.isRolledCast world input spell action))
                                || (action.Kind.IsAttack
                                    && (mayBe || CastChoice.namesHarm world input spell action.Actor))
                            then
                                Some OnUnseen
                            else
                                None
                        )
                    | Ok { Answer = OnPeople; People = ids } ->
                        ids
                        |> List.map (fun (AttackTargetId id) -> id)
                        |> List.filter ((<>) AttackChoice.Nobody)
                        |> List.distinct
                        |> List.sort
                        |> Some
                        |> Option.filter (List.isEmpty >> not)
                        |> Option.map OnThese
                    | _ -> None

                return targets, call
            }

        let! answers = [ false; true ] |> untilShort (List.forall Option.isSome) ask

        let targets =
            match answers |> List.map fst with
            | [ Some first; Some second ] when first = second -> Some first
            // "At the brigands": the orders may count differently who they are.
            | [ Some(OnThese first); Some(OnThese second) ] when Spells.harms spell ->
                match first |> List.filter (fun one -> List.contains one second) with
                | [] when
                    (first.IsEmpty || second.IsEmpty)
                    && (action.Kind.IsAttack || spell.Targets = Spells.Area)
                    && (CastChoice.saysCast world input spell action.Actor
                        || CastChoice.namesHarm world input spell action.Actor)
                    ->
                    Some(OnThese(first @ second))
                | [] -> None
                | both -> Some(OnThese both)
            // Cast, by both, and one says that it is on nobody here: the other picked from a list that has not got them.
            | [ Some(OnAway _ as away); Some _ ]
            | [ Some _; Some(OnAway _ as away) ] -> Some away
            | [ Some OnUnseen; Some(OnThese _ as these) ]
            | [ Some(OnThese _ as these); Some OnUnseen ] -> Some these
            | _ -> None

        span.Tag("rpggen.cast", $"{Id.character action.Actor} {spell.Key} %A{targets}")
        return targets, answers |> List.map snd
    }

/// The power question (#588) for one act: which of the hero's spells and features it is, told by its look, and on whom. None
/// unless both orders name the same power and have a person in common, or name nobody; the second is asked only when the first names one.
let private askPower (engine: Engine) (world: World) (input: string) (action: PlannedAction) offered ct =
    task {
        use span = Telemetry.span "powers"
        let actor = world.Characters[action.Actor]

        let schema =
            Schema.forType<PowerReply>
                { Schema.Ids.Empty with
                    Powers = offered |> List.map PlainPowers.keyOf
                    AttackTargets = actor :: AttackChoice.offeredTargets world actor |> List.map (_.Id >> Id.character) }

        let ask flipped =
            task {
                let prompt = Prompts.powersUser world input action offered flipped
                let! reply, call = tryJson<PowerReply> engine.Powers "PowerReply" schema prompt ct

                let answer =
                    match reply with
                    | Ok { Power = PowerId key; People = people } ->
                        offered
                        |> List.tryFind (PlainPowers.keyOf >> (=) key)
                        |> Option.map (fun power ->
                            power,
                            people
                            |> List.map (fun (AttackTargetId id) -> id)
                            |> List.filter ((<>) AttackChoice.Nobody)
                            |> List.distinct
                            |> List.sort)
                    | Error _ -> None

                return answer, call
            }

        let! answers = [ false; true ] |> untilShort (List.forall Option.isSome) ask

        let agreed =
            match answers |> List.map fst with
            // The people both orders name: "at Dirk and Nan" and "at Dirk" are the spell cast at Dirk.
            | [ Some(power, first); Some(again, second) ] when power = again ->
                match first |> List.filter (fun one -> List.contains one second) with
                | [] when first <> second -> None
                | both -> Some(power, both)
            | _ -> None

        span.Tag("rpggen.power", $"{Id.character action.Actor} %A{agreed |> Option.map (fst >> PlainPowers.keyOf)}")

        return
            agreed |> Option.map (fun (power, people) -> power, people |> List.map CharacterId),
            (answers |> List.map snd) @ [ marker "powerasked" ]
    }

/// The magic question (docs/design/blast-again.md), after the power question found nothing for a blow or for an act that only magic could do:
/// do the player's own words tell of an attack by this hero's magic? Then which cantrip, when the hero has several.
let private askBlast
    (engine: Engine)
    (world: World)
    (before: PlainBlasts.Before)
    (story: string)
    (input: string)
    (action: PlannedAction)
    ct
    =
    task {
        let hero = world.Characters[action.Actor]

        match PlainBlasts.cantrips before hero with
        | [] -> return action, []
        | offered ->
            let! answers =
                askClosed
                    engine
                    "blastcheck"
                    QuestionPrompts.blastRule
                    PlainBlasts.words
                    PlainBlasts.isMagic
                    (QuestionPrompts.blastQuestion input hero.Name (PlainBlasts.lastTold world before hero))
                    QuestionPrompts.yesNoOrders
                    ct

            // A refused act may be a claim of other magic ("raises the dead"): it stays refused.
            let! aims =
                if action.Kind.IsImpossible && PlainBlasts.isMagic (List.map fst answers) then
                    askClosed
                        engine
                        "blastaim"
                        QuestionPrompts.blastRule
                        PlainBlasts.aimWords
                        PlainBlasts.isBlow
                        (QuestionPrompts.blastAimQuestion input hero.Name)
                        [ PlainBlasts.aimWords; List.rev PlainBlasts.aimWords ]
                        ct
                else
                    Threading.Tasks.Task.FromResult []

            let isBlast =
                PlainBlasts.isMagic (List.map fst answers)
                && (not action.Kind.IsImpossible || PlainBlasts.isBlow (List.map fst aims))

            let! spell, which =
                task {
                    match isBlast, offered with
                    | false, _ -> return None, []
                    | true, [ only ] -> return Some only, []
                    | true, _ ->
                        let choices = PlainBlasts.choices offered
                        let words = (choices |> List.map fst) @ [ AttackChoice.Open ]

                        let! picks =
                            askClosed
                                engine
                                "blastwhich"
                                QuestionPrompts.blastRule
                                words
                                everyOrder
                                (QuestionPrompts.blastWhichQuestion input hero.Name choices)
                                [ words; List.rev words ]
                                ct

                        return Some(PlainBlasts.chosen offered (List.map fst picks)), List.map snd picks
                }

            let settled =
                spell
                |> Option.map (fun spell -> PlainBlasts.settle world story input spell action)
                |> Option.defaultValue action

            // Counted in the page timings (#259): asked, and the cantrips made.
            return
                settled,
                (answers @ aims |> List.map snd)
                @ which
                @ [ marker "blastasked" ]
                @ markers "blastmade" (if settled <> action then 1 else 0)
    }

/// The spells and features told by their look (#588): each act that could be one (`PlainPowers.offered`) is asked about, and
/// becomes it when both orders agree and `PlainPowers.settle` has no doubt. `answer`: as in `askCasts`, whose turn comes first.
let askPowers
    (engine: Engine)
    (world: World)
    (before: PlainBlasts.Before)
    (story: string)
    (input: string)
    (answer: PlannedAction list)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    task {
        let isOpen (action: PlannedAction) =
            not action.Kind.IsImpossible
            || answer |> List.exists (fun given -> given.Actor = action.Actor && given.Kind = action.Kind)

        // One act after another, each judged with the acts before it as they are by then: a hero has one power a turn.
        return!
            TaskSeq.ofList [ 0 .. actions.Length - 1 ]
            |> TaskSeq.foldAsync
                (fun (current: PlannedAction list, calls) index ->
                    task {
                        let action = current[index]

                        match (if isOpen action then PlainPowers.offered world input current action else []) with
                        | [] -> return current, calls
                        | offered ->
                            let! power, asked = askPower engine world input action offered ct

                            let settled =
                                power
                                |> Option.map (fun (power, people) ->
                                    PlainPowers.settle world story input power people action)
                                |> Option.defaultValue action

                            let! settled, blasts =
                                if power.IsNone && PlainBlasts.mayBe world action then
                                    askBlast engine world before story input action ct
                                else
                                    Threading.Tasks.Task.FromResult(settled, [])

                            // Counted in the page timings (#259): asked, and the powers made.
                            let isPower = settled <> action && power.IsSome
                            let made = markers "powermade" (if isPower then 1 else 0)
                            let kept = if PlainPowers.keepsCheck action settled then [ action ] else []
                            return List.updateAt index settled current @ kept, calls @ asked @ blasts @ made
                    })
                (actions, [])
    }

/// An act that the no-magic question refused (`before`: as it was): the hero's own spells are asked about first (`PlainPowers.ofMagic`),
/// so that "blesses all four of us" is the spell. As it was refused when it is none of them.
let askOwnMagic
    engine
    (world: World)
    (told: PlainBlasts.Before)
    (story: string)
    (input: string)
    (actions: PlannedAction list)
    (before: PlannedAction, action: PlannedAction)
    ct
    =
    task {
        let offered =
            match action.Kind with
            | Impossible reason when not before.Kind.IsImpossible && Mundane.isRefusal reason ->
                PlainPowers.ofMagic world input actions action
            | _ -> []

        if offered.IsEmpty then
            return action, []
        else
            let! power, asked = askPower engine world input action offered ct

            let settled =
                power
                |> Option.map (fun (power, people) -> PlainPowers.settle world story input power people action)
                |> Option.defaultValue action

            let! settled, blasts =
                if power.IsNone then
                    askBlast engine world told story input action ct
                else
                    Threading.Tasks.Task.FromResult(settled, [])

            let made = markers "powermade" (if settled <> action && power.IsSome then 1 else 0)
            return settled, asked @ blasts @ made
    }

/// The casts the Interpreter missed (#333), for each member and spell of `CastChoice.missedCasts`: every act of theirs that
/// could be the cast is asked about, and the act becomes a `Cast` when it alone says yes and `CastChoice.settle` has no
/// doubt. `story` is the slice the named-target check reads, `answer` the Interpreter's own acts: a refusal that code's
/// checks wrote stands, and only the Interpreter's is asked about (#441). Returns the actions and the calls.
let askCasts
    engine
    (world: World)
    (story: string)
    (input: string)
    (answer: PlannedAction list)
    (actions: PlannedAction list)
    (ct: CancellationToken)
    =
    let isOpen (action: PlannedAction) =
        not action.Kind.IsImpossible
        || answer |> List.exists (fun given -> given.Actor = action.Actor && given.Kind = action.Kind)

    let ask (current: PlannedAction list, calls) (actor, spell) =
        task {
            let askThose among =
                current
                |> List.indexed
                |> List.filter (fun (_, action) ->
                    action.Actor = actor && isOpen action && among world input spell action)
                |> inOrder (fun (index, action) ->
                    task {
                        let isSaid =
                            CastChoice.saysCast world input spell actor
                            && NotHere.named world input
                               |> List.exists (SpellAim.isOn world.Characters[actor] spell input)
                            && not (SpellAim.namesAfter world input spell actor)

                        match (if isSaid then CastChoice.onAway world input spell action else None) with
                        // "Casts Cure Wounds on Lysa", who is away: nothing to ask.
                        | Some cast -> return (index, action, Some(OnAway cast)), []
                        | None ->
                            let! targets, asked = askCast engine world input action spell ct
                            return (index, action, targets), asked @ [ marker "spellasked" ]
                    })
                |> Task.map List.unzip

            let! answers, asked = askThose CastChoice.canBeCast

            let! answers, asked =
                if answers |> List.exists (fun (_, _, aim) -> aim.IsSome) then
                    Task.FromResult(answers, asked)
                else
                    askThose CastChoice.mayBeCast |> Task.map (fun (more, calls) -> answers @ more, asked @ calls)

            let next =
                match
                    answers
                    |> List.choose (function
                        | index, action, Some(OnThese targets) -> Some(index, action, targets)
                        | _ -> None),
                    answers
                    |> List.choose (function
                        | index, _, Some(OnAway cast) -> Some(index, cast)
                        // Never a roll that casts it for nothing.
                        | index, action, Some OnUnseen -> Some(index, CastChoice.onNobody spell action)
                        | _ -> None)
                with
                | [ index, action, targets ], _ ->
                    let targets = targets |> List.map CharacterId
                    List.updateAt index (CastChoice.settle world story input spell targets action) current
                | several, _ when not several.IsEmpty ->
                    // Two say yes, and one of them is a roll that only names the spell ("sneaks past under her Sleep").
                    match
                        several
                        |> List.filter (fun (_, action, _) -> not (CastChoice.isRolledCast world input spell action))
                    with
                    | [ index, action, targets ] ->
                        let targets = targets |> List.map CharacterId
                        List.updateAt index (CastChoice.settle world story input spell targets action) current
                    | _ -> current
                | [], (index, cast) :: _ -> List.updateAt index cast current
                | _ -> current

            // "Puts her Hex on the wolf and stabs it", written as the blow: a Bonus Action leaves the blow its own action.
            let! kept, strikeCalls =
                match List.zip current next |> List.indexed |> List.tryFind (fun (_, (was, now)) -> was <> now) with
                | Some(index, (was, { Kind = Cast _ })) when
                    was.Kind.IsAttack && not (Spells.harms spell) && spell.CastingTime = Spells.BonusAction
                    ->
                    task {
                        let! struck, asked = askStrike engine world input was ct
                        return (if struck.Kind.IsAttack then List.insertAt (index + 1) was next else next), asked
                    }
                // "Puts a Hex on the shaman", who is not here, "and stabs the wolf": the blow is not lost with the spell.
                | Some(_, (was, { Kind = Impossible _ })) when
                    was.Kind.IsAttack && spell.CastingTime = Spells.BonusAction
                    ->
                    task {
                        let! struck, asked = askStrike engine world input was ct
                        return (if struck.Kind.IsAttack then current else next), asked
                    }
                | _ -> Task.FromResult(next, [])

            // Counted in the page timings (#259): asked, and the casts made.
            let made = markers "spellmade" (if next <> current then 1 else 0)
            return kept, calls @ List.concat asked @ strikeCalls @ made
        }

    CastChoice.missedCasts world input (List.filter isOpen actions)
    |> TaskSeq.ofList
    |> TaskSeq.foldAsync ask (actions, [])
    |> Task.map (fun (settled, calls) -> CastChoice.withAway world settled, calls)

/// Who of `company` may answer the player's words (#379): all of them, or nobody when the words clearly speak to none of
/// them. Any doubt lets them answer: a person spoken to who stays silent is the worse fault. `perhaps`: the words
/// are put to a hero or to somebody who is not here, so only a clear yes does (#491, #504). `odds` asks one question
/// (`askOdds`, or a fake in tests). The odds in each order asked, and the calls with their markers.
let spokenTo
    (perhaps: bool)
    (odds:
        string
            -> string
            -> string list
            -> CancellationToken
            -> Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (world: World)
    (pages: Page list)
    (input: string)
    (company: Character list)
    (ct: CancellationToken)
    =
    task {
        if company.IsEmpty then
            return [], [], []
        else
            let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
            let party = world.Party |> List.map (Slice.name world)

            let question = AskedPrompts.spokenToQuestion page input party (company |> List.map _.Name)

            let holds, silences =
                if perhaps then
                    (Asked.verdict >> (=) (Some true)), Asked.nobodyElseSpokenTo
                else
                    Asked.nobodySpokenTo, Asked.nobodySpokenTo

            let! answers =
                QuestionPrompts.yesNoOrders
                |> untilShort holds (fun order -> odds AskedPrompts.spokenToRule (question order) Asked.words ct)

            let answered = answers |> List.map fst
            let nobody = silences answered

            return
                (if nobody then [] else company),
                answered,
                [ yield! answers |> List.map snd
                  yield marker "spokenasked"
                  if nobody then
                      yield marker "spokennobody" ]
    }

/// The speaker question (#46, docs/design/npc-voices.md) for each quote of `narration`: its odds in the option orders asked
/// and the person whose voice it gets (Speakers.verdict; None: the narrator). `odds` asks one question (askOdds, or a
/// fake in tests). Nothing is asked when nobody outside the party could have spoken (Speakers.words).
let askSpeakers
    (odds:
        string
            -> string
            -> string list
            -> CancellationToken
            -> Threading.Tasks.Task<Map<string, float> option * Llm.CallRecord>)
    (party: CharacterId list)
    (people: Character list)
    (narration: string)
    (ct: CancellationToken)
    =
    match Speakers.words party people with
    | None -> Threading.Tasks.Task.FromResult(Speakers.quotes narration |> List.map (fun quote -> quote, [], None))
    | Some words ->
        Speakers.quotes narration
        |> inOrder (fun quote ->
            task {
                let verdict = Speakers.verdict party words

                let! answers =
                    QuestionPrompts.rulingOrders (QuestionPrompts.speakerOptions words)
                    |> untilShort (verdict >> Option.isSome) (fun order ->
                        odds
                            QuestionPrompts.speakerRule
                            (QuestionPrompts.speakerQuestion narration (Speakers.text narration quote) order)
                            (List.map fst words)
                            ct)

                let odds = answers |> List.map fst
                return quote, odds, verdict odds
            })

/// The speaker question against the engine's model.
let speakerOdds (engine: Engine) =
    fun rule question answers ct -> askOdds engine "speakercheck" rule question answers ct

/// The quotes of the last of `pages` that a person with a voice speaks, each with that person: anyone outside the party, and
/// a hero who `hasVoice` of their own (#654).
let voicedQuotes odds (hasVoice: Character -> bool) (pages: Page list) (ct: CancellationToken) =
    task {
        let world = Evolve.ofPages pages
        let silent = world.Party |> List.filter (fun id -> not (hasVoice world.Characters[id]))
        let! asked = askSpeakers odds silent (Speakers.people pages) (List.last pages).Narration ct
        return asked |> List.choose (fun (quote, _, person) -> person |> Option.map (fun person -> quote, person))
    }
