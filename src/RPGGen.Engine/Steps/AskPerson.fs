/// The person asked answers (#263, docs/design/npc-question.md): one small reader call says whom the party asks for what,
/// then that person answers YES or NO from their own view, read from odds in both orders. Before the dice; the answer is
/// a fact for the Resolver (`AskedPrompts.resolverNote`) and Core holds it to that (`Denials.Answer`).
module RPGGen.Engine.AskPerson

open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The reader's reply: ids and choices only. `Person` is an id offered or `AskedPrompts.nobody`, `Thing` the id of
/// something those people hold or `AskedPrompts.noThing`.
type Reading = Schema.AskedReply

/// What happened on a page.
type Outcome =
    {
        /// The reader's reply; None when nobody could be asked or the call failed.
        Reading: Reading option
        /// The question put to the person, if there was one.
        Ask: Asked.Ask option
        /// The person's odds in each order (`QuestionPrompts.yesNoOrders`).
        Odds: Map<string, float> option list
        /// What they said; None when nobody was asked or nothing was clear.
        Said: bool option
        /// What the page is held to (`Asked.answer`).
        Answer: Asked.Answer option
        /// Whose gift the player's words told (`Asked.tells`, #261) and the last page did not offer: the rules give the party nothing of theirs on those words.
        Told: CharacterId option
        /// The offer question's odds in each order asked (#261).
        Offered: Map<string, float> option list
        /// The words only ask about a price (#490, `OnlyAsksStep`).
        Price: OnlyAsks.Price option
        /// The calls and the counts as markers (what is wanted: `askedthing` and so on; `giftasked`, `gifttold`; `personasked`, `persontold`, `personyes`, `personno`, `personunclear`).
        Calls: Llm.CallRecord list
    }

/// Nobody was asked.
let nothing =
    { Reading = None
      Ask = None
      Odds = []
      Said = None
      Answer = None
      Told = None
      Offered = []
      Price = None
      Calls = [] }

/// Did the reader find that the party wants something of a person outside the party (#449)?
let dealing (world: World) (outcome: Outcome) =
    outcome.Reading
    |> Option.exists (fun reading ->
        let person = CharacterId reading.Person

        reading.Want <> Asked.Want.Nothing
        && world.Characters.ContainsKey person
        && not (List.contains person world.Party))

let private newest count (items: 'item list) = items |> List.skip (max 0 (items.Length - count))

/// The pages after which `who` was with the party and alive, oldest first (from the log, as #253 read it).
let private presentFor (pages: Page list) (who: CharacterId) =
    pages
    |> List.scan (fun (world, _) page -> Evolve.fold world (Evolve.pageEvents page), Some page) (Evolve.empty, None)
    |> List.choose (fun (world, page) ->
        world.Characters.TryFind who
        |> Option.filter (fun person -> person.Location = world.PartyLocation && person.Life <> Dead)
        |> Option.bind (fun _ -> page))

/// How many earlier pages' summaries the person's view holds.
let private summaries = 3

/// The person's aim: in the story's arc, or at a job's place (#334).
let aim (world: World) (person: CharacterId) =
    world.Arc
    |> Option.bind (fun arc ->
        arc.Cast |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person)))
    |> Option.bind _.Wants
    |> Option.orElse (
        world.Hooks
        |> List.choose _.Place
        |> List.collect _.Wants
        |> List.tryFind (fst >> (=) person)
        |> Option.map snd
    )

/// What the person knows (section 4): from Core state and the pages they were present for.
let view (world: World) (pages: Page list) (person: Character) : AskedPrompts.View =
    let present = presentFor pages person.Id
    let latest = List.tryLast present

    { Person = person
      Holds = Asked.carried world person.Id
      Wants = Option.toList (world.Notebook.Agendas.TryFind person.Id) @ Option.toList (aim world person.Id)
      Owes = Promises.opened world |> List.filter (fun promise -> promise.From = person.Id)
      Seen =
        present
        |> List.filter (fun page -> Some page.Number <> (latest |> Option.map _.Number))
        |> List.map _.Summary
        |> List.filter (fun summary -> summary <> "")
        |> newest summaries
      Latest = latest |> Option.map _.Narration |> Option.filter (fun narration -> narration <> "") }

/// The calls the step makes, so a test can stand in for the model.
type Asker =
    {
        /// The reader: the schema and the request.
        Read: string -> string -> CancellationToken -> Task<Result<Reading, string> * Llm.CallRecord>
        /// The offer question in one order: the rule and the question.
        Offer: string -> string -> CancellationToken -> Task<Map<string, float> option * Llm.CallRecord>
        /// The person's question in one order: the rule and the question.
        Answer: string -> string -> CancellationToken -> Task<Map<string, float> option * Llm.CallRecord>
    }

/// The engine's model.
let asker (engine: Engine) =
    { Read =
        fun schema request ct ->
            task {
                use span = Telemetry.span "asked"

                let! reply, call = tryJson<Reading> engine.Asked "AskedReply" schema request ct

                match reply with
                | Ok reading -> span.Tag("rpggen.asked", Json.serialize reading)
                | Error error -> span.Fail error

                return reply, call
            }
      Offer = fun rule question ct -> askOdds engine "offercheck" rule question Asked.words ct
      // Their agenda, their aim in the arc and an arc person's role are in the question: the DM's secrets.
      Answer = fun rule question ct -> askSecretOdds engine "personcheck" rule question Asked.words ct }

/// The person's answer to one question; no clear word in one order is no answer.
let private put (asker: Asker) (world: World) (pages: Page list) (input: string) (ask: Asked.Ask) ct =
    let known = view world pages world.Characters[ask.Person]

    QuestionPrompts.yesNoOrders
    |> untilShort (Asked.verdict >> Option.isSome) (fun order ->
        asker.Answer AskedPrompts.personRule (AskedPrompts.personQuestion world known input ask.Favour order) ct)

/// Did the last page offer what the player's words tell of `who` (#261)? The odds in each order asked.
let private putOffer (asker: Asker) (world: World) (pages: Page list) (input: string) (who: CharacterId) ct =
    let page = pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

    QuestionPrompts.yesNoOrders
    |> untilShort Asked.notOffered (fun order ->
        asker.Offer AskedPrompts.offerRule (AskedPrompts.offerQuestion page input (Slice.name world who) order) ct)

/// Who is asked for what: the reader's reply and the question it calls for. `world`: before the page; `actions`: the
/// page's planned actions.
let readWith (asker: Asker) (world: World) (pages: Page list) (input: string) (actions: PlannedAction list) ct =
    task {
        // Whom the players can see (#247): someone the arc made and no page has named cannot be asked.
        match
            Asked.offered (PlayersView.world pages world) actions
            // Nor is a beaten foe asked for what is taken off them (#584).
            |> List.filter (fun person -> not (Mechanics.isDisarmed world actions person.Id))
        with
        | [] -> return nothing
        | people ->
            let schema =
                Schema.askedReply
                    [ yield! people |> List.map (_.Id >> Id.character); yield AskedPrompts.nobody ]
                    [ yield!
                          people
                          |> List.collect (fun person -> Asked.holdings world person.Id)
                          |> List.map (_.Id >> Id.item)
                      yield AskedPrompts.noThing ]

            let! reply, readCall = asker.Read schema (AskedPrompts.readerUser world input people) ct
            let reading = Result.toOption reply

            let person =
                reading
                |> Option.bind (fun reading ->
                    people |> List.tryFind (fun person -> Id.character person.Id = reading.Person))

            let owed = Promises.opened world

            let ask, tells =
                match reading, person with
                | Some reading, Some person ->
                    let thing = if reading.Thing = AskedPrompts.noThing then None else Some(ItemId reading.Thing)

                    Asked.ofReading world owed input person.Id reading.Way reading.Want thing,
                    (if Asked.tells owed person.Id reading.Way reading.Want thing then Some person.Id else None)
                | _ -> None, None

            // Told, and perhaps offered on the last page: only a clear no leaves it told.
            let! offers =
                match tells with
                | Some who -> putOffer asker world pages input who ct
                | None -> Task.FromResult []

            let offered = offers |> List.map fst
            let told = tells |> Option.filter (fun _ -> Asked.notOffered offered)

            let wanted =
                match reading |> Option.map _.Want with
                | Some Asked.Want.Thing -> [ marker "askedthing" ]
                | Some Asked.Want.Deed -> [ marker "askeddeed" ]
                | Some Asked.Want.Reward -> [ marker "askedreward" ]
                | Some Asked.Want.Owed -> [ marker "askedowed" ]
                | Some Asked.Want.Nothing
                | None -> []

            return
                { nothing with
                    Reading = reading
                    Ask = ask
                    Told = told
                    Offered = offered
                    Calls =
                        [ yield readCall
                          yield! offers |> List.map snd
                          yield! wanted
                          if tells.IsSome then
                              yield marker "giftasked"
                          if told.IsSome then
                              yield marker "gifttold" ] }
    }

/// What the person says to the reader's question. Any doubt (nobody to ask, a failed call, no clear answer) leaves the
/// page as it was before #263.
let answerWith (asker: Asker) (world: World) (pages: Page list) (input: string) (read: Outcome) ct =
    task {
        match read.Ask with
        | None -> return read
        | Some ask ->
            let! answered = put asker world pages input ask ct
            let odds = answered |> List.map fst
            let said = Asked.verdict odds

            let count =
                match said with
                | Some true -> "personyes"
                | Some false -> "personno"
                | None -> "personunclear"

            return
                { read with
                    Odds = odds
                    Said = said
                    Answer = Asked.answer ask said
                    Calls =
                        [ yield! read.Calls
                          yield! answered |> List.map snd
                          yield marker "personasked"
                          if not ask.Open then
                              yield marker "persontold"
                          yield marker count ] }
    }

/// Who is asked for what, and what they say.
let askWith (asker: Asker) (world: World) (pages: Page list) (input: string) (actions: PlannedAction list) ct =
    task {
        let! read = readWith asker world pages input actions ct
        return! answerWith asker world pages input read ct
    }

/// `askWith` against the engine's model.
let ask (engine: Engine) = askWith (asker engine)
