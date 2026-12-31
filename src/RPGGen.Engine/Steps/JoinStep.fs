/// Asking someone to join the party (#224, docs/design/companions.md section 11): the ask, from the command or read from
/// typed words by one closed question; the person's own willingness, which sets the roll; and what the dice made of it,
/// settled before the Resolver writes.
module RPGGen.Engine.JoinStep

open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The page's ask, before the dice.
type Asking =
    | Nobody
    /// `animal` (#319): known by its block, or read to be one.
    | Asks of Recruit.Ask * animal: bool * action: PlannedAction
    /// The words ask them, and the player is asked whether they mean it, before any dice.
    | Offers of CharacterId
    /// The player did not mean it: the page plays as written.
    | Aside of CharacterId
    /// Somebody the words may bring into the party, who was not asked: the page says so.
    | Outside of CharacterId

type Outcome =
    {
        /// The page's actions, with the ask among them.
        Actions: PlannedAction list
        Asking: Asking
        /// The odds of the question about typed words, in the orders it was asked; none when it was not.
        Invited: Map<string, float> option list
        /// The person asked for something else (#263), when nobody was asked to join.
        Asked: AskPerson.Outcome
        /// The calls, then the counts as markers (`joinasked`, `joinoutside`).
        Calls: Llm.CallRecord list
    }

/// Nobody is asked anything.
let nothing (actions: PlannedAction list) =
    { Actions = actions
      Asking = Nobody
      Invited = []
      Asked = AskPerson.nothing
      Calls = [] }

/// How willing the person is. Someone hostile is not asked.
let private willingness (engine: Engine) (world: World) (pages: Page list) (person: Character) ct =
    task {
        if person.Attitude = Hostile then
            return Recruit.Unwilling, []
        else
            let known = AskPerson.view world pages person |> AskedPrompts.known world
            let! answer = CompanionStep.askWilling engine known ct
            return Recruit.tier answer.Odds, answer.Calls
    }

/// Is it an animal (#319)? Its block says so; only a commoner without a class may be a stray made without one.
let private isAnimal (engine: Engine) (person: Character) ct =
    task {
        if CompanionCheck.mayBeStray person then
            let! nature = CompanionStep.askNature engine person ct
            return CompanionCheck.isAnimal nature.Odds, nature.Calls
        else
            return World.isAnimal person, []
    }

/// `typed`: the player's words, when it is not the command, which says itself whether there is food.
let private asks (engine: Engine) (world: World) (pages: Page list) (typed: string option) (ask: Recruit.Ask) ct =
    task {
        let person = world.Characters[ask.Who]

        let asking animal action calls = Asks(ask, animal, action), action, calls @ [ marker "joinasked" ]

        // One who never comes is asked nothing.
        if Companions.ownsFront world person.Id then
            return asking (World.isAnimal person) (Recruit.action world ask None) []
        else
            let! animal, natureCalls = isAnimal engine person ct

            if animal then
                let! food, foodCalls =
                    match typed with
                    | None -> Task.FromResult(ask.Food, [])
                    | Some input ->
                        task {
                            let! food = CompanionStep.askFood engine person.Name input ct
                            return CompanionCheck.isYes food.Odds, food.Calls
                        }

                return asking true (Recruit.winning world { ask with Food = food }) (natureCalls @ foodCalls)
            else
                let! tier, calls = willingness engine world pages person ct
                return asking false (Recruit.action world ask (Some tier)) (natureCalls @ calls)
    }

/// The `/recruit` command's ask.
let ofCommand (engine: Engine) (world: World) (pages: Page list) (ask: Recruit.Ask) ct =
    task {
        let! asking, action, calls = asks engine world pages None ask ct

        return
            { nothing [ action ] with
                Asking = asking
                Calls = calls }
    }

/// Do the player's words ask this person to become one of the party?
let private invited (engine: Engine) (world: World) (input: string) (person: Character) ct =
    task {
        let party = world.Party |> List.map (Slice.name world)
        let question = CompanionPrompts.invited party person.Name input

        let! answers =
            askClosed
                engine
                "joincheck"
                CompanionPrompts.invitedRule
                Recruit.invitedWords
                (List.forall Recruit.again)
                question
                Recruit.invitedOrders
                ct

        return List.map fst answers, List.map snd answers
    }

/// Whom the words ask, of those they may be meant for: the first the question says yes about, else the first it is in doubt
/// about, else the last. With them, the question's odds and every call made.
let rec private asksOf (engine: Engine) (world: World) (input: string) (meant: (Character * 'check) list) ct =
    task {
        match meant with
        | [] -> return None
        | (person, check) :: others ->
            let! odds, calls = invited engine world input person ct
            let own = Some(person, check, odds, calls)

            if others.IsEmpty || Recruit.invited odds = Recruit.Asks then
                return own
            else
                match! asksOf engine world input others ct with
                | Some(_, _, others, more) when
                    Recruit.invited others <> Recruit.Asks && Recruit.invited odds = Recruit.Doubt
                    ->
                    return Some(person, check, odds, calls @ more)
                | Some(other, check, odds, more) -> return Some(other, check, odds, calls @ more)
                | None -> return own
    }

/// Typed words: who is asked for what (#263), and whether that is to join the party. The question follows a social check
/// aimed at a person, or a deed the reader found; the words may ask for it either way.
let ofWords (engine: Engine) (world: World) (pages: Page list) (sent: PlayerTurn) (actions: PlannedAction list) ct =
    task {
        let input = sent.Input
        let players = PlayersView.world pages world
        let swayed = Recruit.swayed players input actions

        let confirmed =
            sent.Invites
            |> Option.bind players.Characters.TryFind
            // As when it was offered: the choice comes from the browser.
            |> Option.filter (fun person ->
                Recruit.mayBeMeant players person && (Recruit.problems world world.Characters[person.Id]).IsEmpty)
            |> Option.bind (fun person ->
                let check = swayed |> List.tryFind (fun (swayed, _) -> swayed.Id = person.Id) |> Option.map snd

                Recruit.typedAsk world person check actions |> Option.map (fun ask -> ask, check))

        match confirmed with
        | Some(ask, check) ->
            let! asking, action, calls = asks engine world pages (Some input) ask ct

            return
                { nothing (Recruit.placed action check actions) with
                    Asking = asking
                    Calls = calls }
        | None ->

            let asker = AskPerson.asker engine
            let! read = AskPerson.readWith asker world pages input actions ct

            let meant =
                match swayed with
                | _ when Recruit.asksWhatIsThere input -> []
                | _ :: _ -> swayed |> List.map (fun (person, check) -> person, Some check)
                | [] ->
                    read.Reading
                    |> Option.filter (fun reading -> reading.Want = Asked.Want.Deed)
                    |> Option.bind (fun reading -> players.Characters.TryFind(CharacterId reading.Person))
                    |> Option.filter (Recruit.mayBeMeant players)
                    // Nobody reads what an animal is asked for: it is no person (#319).
                    |> Option.orElseWith (fun () -> Recruit.namedAnimal players input actions)
                    |> Option.map (fun person -> person, None)
                    |> Option.toList

            let asPlayed odds (calls: Llm.CallRecord list) =
                task {
                    // Asking what something costs is no wish for the person to grant (#490).
                    let! read = OnlyAsksStep.judge engine world pages input actions read ct
                    let! asked = AskPerson.answerWith asker world pages input read ct

                    return
                        { nothing (Asked.settle asked.Answer actions) with
                            Asked = asked
                            Invited = odds
                            Calls = calls }
                }

            match meant with
            | [] -> return! asPlayed [] []
            | (person, _) :: _ when sent.Answering ->
                let! played = asPlayed [] [ marker "joinaside" ]
                return { played with Asking = Aside person.Id }
            | meant ->
                match! asksOf engine players input meant ct with
                | None -> return! asPlayed [] []
                | Some(person, check, odds, calls) ->
                    // They are not asked for the deed as well: a yes to it would read as a yes to joining. Somebody else is.
                    let outside (actions: PlannedAction list) =
                        task {
                            let others =
                                { read with
                                    Ask = read.Ask |> Option.filter (fun ask -> ask.Person <> person.Id) }

                            let! asked = AskPerson.answerWith asker world pages input others ct

                            return
                                { nothing (Asked.settle asked.Answer actions) with
                                    Asking = Outside person.Id
                                    Asked = asked
                                    Invited = odds
                                    Calls = calls @ [ marker "joinoutside" ] }
                        }

                    match Recruit.invited odds, Recruit.typedAsk world person check actions with
                    | Recruit.AsksNot, _ -> return! asPlayed odds calls
                    | Recruit.Doubt, _
                    | _, None -> return! outside actions
                    // They cannot join now, or their no still holds: no roll can change that.
                    | Recruit.Asks, Some ask when not (Recruit.problems world world.Characters[person.Id]).IsEmpty ->
                        let talked =
                            { Actor = ask.By
                              Intent = Recruit.intent world ask
                              Kind = NoRoll "it is not up to the dice" }

                        return! outside (Recruit.placed talked check actions)
                    | Recruit.Asks, Some _ ->
                        return
                            { nothing actions with
                                Asking = Offers person.Id
                                Invited = odds
                                Calls = calls }
    }

/// The stat block an animal joins as (#319): its own, or the nearest for a stray; a dog's when the model gives no answer.
let private blockFor (engine: Engine) (animal: Character) ct =
    task {
        match animal.StatBlock with
        | Some key when World.isAnimal animal -> return key, []
        | _ ->
            let! picked, calls = CompanionStep.likeness engine animal ct
            return picked |> Option.defaultValue (CompanionCheck.blockKey CompanionCheck.Dog), calls
    }

/// The class a person with none takes up: that of their library file (#582), else the model's pick; a fighter when it gives
/// no answer, since the dice have said yes.
let private classFor (engine: Engine) (world: World) (person: Character) (intent: string) ct =
    task {
        match Companions.classOf world person with
        | Some key -> return key, []
        | None ->
            let request =
                CompanionPrompts.callingUser
                    person.Name
                    person.Concept
                    person.Visual
                    person.Description
                    $"{intent}, and {person.Name} agrees."

            let! picked, calls = CompanionStep.calling engine request ct
            return picked |> Option.defaultValue "fighter", calls
    }

/// What the dice made of the ask: the mechanics with the joining, or the no that holds, and the answer for the page.
let settle (engine: Engine) (rng: Rng) (pages: Page list) (asking: Asking) (mechanics: Mechanics.Outcome) ct =
    let withEvents (events: Event list) =
        { mechanics with
            World = Evolve.fold mechanics.World events
            Events = mechanics.Events @ events }

    let answered animal who reply : Recruit.Answer option =
        Some
            { Who = who
              Reply = reply
              Animal = animal }

    let answer = answered false

    task {
        match asking with
        | Nobody
        // The page is not written until the player has answered.
        | Offers _ -> return mechanics, None, []
        | Aside who -> return mechanics, answer who Recruit.NotMeant, []
        | Outside who -> return mechanics, answer who Recruit.NotAsked, []
        | Asks(ask, animal, action) ->
            let answer = answered animal
            let person = mechanics.World.Characters[ask.Who]

            let rolls =
                mechanics.Played
                |> List.tryFind (fun (played, _) -> played = action)
                |> Option.map snd
                |> Option.defaultValue []

            match Recruit.reply action rolls with
            | Recruit.Joins ->
                let! key, calls =
                    if animal then
                        blockFor engine person ct
                    else
                        classFor engine mechanics.World person action.Intent ct

                let context = Decide.unchecked rng
                let joined = Decide.applyInOrder context mechanics.World [ JoinParty(person.Id, key) ]

                // The page's own acts may have changed who can join.
                if joined.Rejected.IsEmpty then
                    let lent = CompanionCheck.partysOwn pages joined.World person.Id

                    // A wait told on this very page holds: whoever joins has no older one (#582).
                    let told =
                        mechanics.Events
                        |> List.filter (function
                            | WaitSet(who, Some _) -> who = person.Id
                            | _ -> false)

                    return
                        withEvents (joined.Events @ lent @ told),
                        answer person.Id Recruit.Joins,
                        calls @ [ marker "joinyes" ]
                else
                    return mechanics, answer person.Id Recruit.NotAsked, calls
            | Recruit.NotAsked
            | Recruit.NotMeant -> return mechanics, answer person.Id Recruit.NotAsked, []
            | Recruit.Refuses ->
                return
                    withEvents [ Recruit.refused mechanics.World person ],
                    answer person.Id Recruit.Refuses,
                    [ marker "joinno" ]
    }
