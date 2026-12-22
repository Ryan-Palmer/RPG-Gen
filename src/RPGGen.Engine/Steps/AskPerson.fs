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
        /// The calls, then the counts as markers (`personasked`, `persontold`, `personyes`, `personno`, `personunclear`).
        Calls: Llm.CallRecord list
    }

/// Nobody was asked.
let nothing =
    { Reading = None
      Ask = None
      Odds = []
      Said = None
      Answer = None
      Calls = [] }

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

/// What the person knows (section 4): from Core state and the pages they were present for.
let view (world: World) (pages: Page list) (person: Character) : AskedPrompts.View =
    let aim =
        world.Arc
        |> Option.bind (fun arc ->
            arc.Cast
            |> List.tryFind (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person.Id)))
        |> Option.bind _.Wants

    let present = presentFor pages person.Id
    let latest = List.tryLast present

    { Person = person
      Holds = Asked.carried world person.Id
      Wants = Option.toList (world.Notebook.Agendas.TryFind person.Id) @ Option.toList aim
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
      // Their agenda, their aim in the arc and an arc person's role are in the question: the DM's secrets.
      Answer = fun rule question ct -> askSecretOdds engine "personcheck" rule question Asked.words ct }

/// The person's answer to one question, in both orders.
let private put (asker: Asker) (world: World) (pages: Page list) (input: string) (ask: Asked.Ask) ct =
    let known = view world pages world.Characters[ask.Person]

    QuestionPrompts.yesNoOrders
    |> inOrder (fun order ->
        asker.Answer AskedPrompts.personRule (AskedPrompts.personQuestion world known input ask.Favour order) ct)

/// Whether the person would pay the party (YES) or the party them (NO), from the words alone, in both orders (#287).
let private whoPays (asker: Asker) (world: World) (input: string) (person: CharacterId) ct =
    QuestionPrompts.yesNoOrders
    |> inOrder (fun order ->
        asker.Answer AskedPrompts.payerRule (AskedPrompts.payerQuestion world person input order) ct)

/// Who is asked for what, and what they say. `world`: before the page; `actions`: the page's planned actions. Any doubt
/// (nobody to ask, a failed call, no clear answer) leaves the page as it was before #263.
let askWith (asker: Asker) (world: World) (pages: Page list) (input: string) (actions: PlannedAction list) ct =
    task {
        // Whom the players can see (#247): someone the arc made and no page has named cannot be asked.
        match Asked.offered (PlayersView.world pages world) actions with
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

            let ask =
                reading
                |> Option.bind (fun reading ->
                    people
                    |> List.tryFind (fun person -> Id.character person.Id = reading.Person)
                    |> Option.bind (fun person ->
                        let thing = if reading.Thing = AskedPrompts.noThing then None else Some(ItemId reading.Thing)

                        Asked.ofReading world (Promises.opened world) input person.Id reading.Way reading.Want thing))

            let! payer =
                match ask with
                | Some { Favour = Asked.Favour.Reward
                         Person = person } -> whoPays asker world input person ct
                | _ -> Task.FromResult []

            let payerCalls = payer |> List.map snd

            match ask with
            | None ->
                return
                    { nothing with
                        Reading = reading
                        Calls = [ readCall ] }
            | Some ask when Asked.verdict (payer |> List.map fst) = Some false ->
                return
                    { nothing with
                        Reading = reading
                        Answer = Some(Asked.priced ask.Person)
                        Calls = readCall :: payerCalls }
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
                    { Reading = reading
                      Ask = Some ask
                      Odds = odds
                      Said = said
                      Answer = Asked.answer ask said
                      Calls =
                        [ yield readCall
                          yield! payerCalls
                          yield! answered |> List.map snd
                          yield marker "personasked"
                          if not ask.Open then
                              yield marker "persontold"
                          yield marker count ] }
    }

/// `askWith` against the engine's model.
let ask (engine: Engine) = askWith (asker engine)
