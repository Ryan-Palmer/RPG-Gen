/// Asking someone to join the party (#224, docs/design/companions.md section 11): the ask, from the command or read from
/// typed words by one closed question; the person's own willingness, which sets the roll; and what the dice made of it,
/// settled before the Resolver writes.
module RPGGen.Engine.JoinStep

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The page's ask, before the dice.
type Asking =
    | Nobody
    | Asks of Recruit.Ask * action: PlannedAction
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

/// How willing the person is, or None for one who never comes (`Companions.ownsFront`). Someone hostile is not asked.
let private willingness (engine: Engine) (world: World) (pages: Page list) (person: Character) ct =
    task {
        if Companions.ownsFront world person.Id then
            return None, []
        elif person.Attitude = Hostile then
            return Some Recruit.Unwilling, []
        else
            let known = AskPerson.view world pages person |> AskedPrompts.known world
            let! answer = CompanionStep.askWilling engine known ct
            return Some(Recruit.tier answer.Odds), answer.Calls
    }

let private asks (engine: Engine) (world: World) (pages: Page list) (ask: Recruit.Ask) ct =
    task {
        let! tier, calls = willingness engine world pages world.Characters[ask.Who] ct
        return Recruit.action world ask tier, calls @ [ marker "joinasked" ]
    }

/// The `/recruit` command's ask.
let ofCommand (engine: Engine) (world: World) (pages: Page list) (ask: Recruit.Ask) ct =
    task {
        let! action, calls = asks engine world pages ask ct

        return
            { nothing [ action ] with
                Asking = Asks(ask, action)
                Calls = calls }
    }

/// Do the player's words ask this person to become one of the party?
let private invited (engine: Engine) (world: World) (input: string) (person: Character) ct =
    task {
        let party = world.Party |> List.map (Slice.name world)
        let question = CompanionPrompts.invited party person.Name input

        let put order = askOdds engine "joincheck" CompanionPrompts.invitedRule (question order) Recruit.invitedWords ct

        let! first, call = put Recruit.invitedOrders.Head

        if not (Recruit.again first) then
            return [ first ], [ call ]
        else
            let! second, again = put (List.last Recruit.invitedOrders)
            return [ first; second ], [ call; again ]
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
                let check = swayed |> Option.filter (fun (swayed, _) -> swayed.Id = person.Id) |> Option.map snd

                Recruit.typedAsk world person check actions |> Option.map (fun ask -> ask, check))

        match confirmed with
        | Some(ask, check) ->
            let! action, calls = asks engine world pages ask ct

            return
                { nothing (Recruit.placed action check actions) with
                    Asking = Asks(ask, action)
                    Calls = calls }
        | None ->

            let asker = AskPerson.asker engine
            let! read = AskPerson.readWith asker world pages input actions ct

            let meant =
                match swayed with
                | Some(person, check) -> Some(person, Some check)
                | None ->
                    read.Reading
                    |> Option.filter (fun reading -> reading.Want = Asked.Want.Deed)
                    |> Option.bind (fun reading -> players.Characters.TryFind(CharacterId reading.Person))
                    |> Option.filter (Recruit.mayBeMeant players)
                    |> Option.map (fun person -> person, None)

            let asPlayed odds (calls: Llm.CallRecord list) =
                task {
                    let! asked = AskPerson.answerWith asker world pages input read ct

                    return
                        { nothing (Asked.settle asked.Answer actions) with
                            Asked = asked
                            Invited = odds
                            Calls = calls }
                }

            match meant with
            | None -> return! asPlayed [] []
            | Some(person, _) when sent.Answering ->
                let! played = asPlayed [] [ marker "joinaside" ]
                return { played with Asking = Aside person.Id }
            | Some(person, check) ->
                let! odds, calls = invited engine players input person ct
                // The person is not asked for the deed as well: a yes to it would read as a yes to joining.
                let unasked = { read with Ask = None }

                let outside (actions: PlannedAction list) =
                    { nothing actions with
                        Asking = Outside person.Id
                        Asked = unasked
                        Invited = odds
                        Calls = calls @ [ marker "joinoutside" ] }

                match Recruit.invited odds, Recruit.typedAsk world person check actions with
                | Recruit.AsksNot, _ -> return! asPlayed odds calls
                | Recruit.Doubt, _
                | _, None -> return outside actions
                // They cannot join now, or their no still holds: no roll can change that.
                | Recruit.Asks, Some ask when not (Recruit.problems world world.Characters[person.Id]).IsEmpty ->
                    let talked =
                        { Actor = ask.By
                          Intent = Recruit.intent world ask
                          Kind = NoRoll "it is not up to the dice" }

                    return outside (Recruit.placed talked check actions)
                | Recruit.Asks, Some _ ->
                    return
                        { nothing actions with
                            Asking = Offers person.Id
                            Invited = odds
                            Calls = calls }
    }

/// The class a person with none takes up; a fighter when the model gives no answer, since the dice have said yes.
let private classFor (engine: Engine) (person: Character) (intent: string) ct =
    task {
        match person.Class with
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
let settle (engine: Engine) (rng: Rng) (asking: Asking) (mechanics: Mechanics.Outcome) ct =
    let withEvents (events: Event list) =
        { mechanics with
            World = Evolve.fold mechanics.World events
            Events = mechanics.Events @ events }

    let answer who reply : Recruit.Answer option = Some { Who = who; Reply = reply }

    task {
        match asking with
        | Nobody
        // The page is not written until the player has answered.
        | Offers _ -> return mechanics, None, []
        | Aside who -> return mechanics, answer who Recruit.NotMeant, []
        | Outside who -> return mechanics, answer who Recruit.NotAsked, []
        | Asks(ask, action) ->
            let person = mechanics.World.Characters[ask.Who]

            let rolls =
                mechanics.Played
                |> List.tryFind (fun (played, _) -> played = action)
                |> Option.map snd
                |> Option.defaultValue []

            match Recruit.reply action rolls with
            | Recruit.Joins ->
                let! classKey, calls = classFor engine person action.Intent ct
                let context = CompanionStep.context rng
                let joined = Decide.applyInOrder context mechanics.World [ JoinParty(person.Id, classKey) ]

                // The page's own acts may have changed who can join.
                if joined.Rejected.IsEmpty then
                    return withEvents joined.Events, answer person.Id Recruit.Joins, calls @ [ marker "joinyes" ]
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
