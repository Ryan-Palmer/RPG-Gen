/// Whom a blow is at when the log finds nobody (docs/design/real-monsters.md, section 6): one closed question about the page
/// before, in two orders. Core/WhomBlow.fs says when it is asked and what an answer does.
module RPGGen.Engine.WhomStep

open FSharp.Control
open RPGGen.Core
open RPGGen.Engine.Shared

/// The namer's reply: words copied from the page.
type ToldName = { Name: string; Pronouns: Pronouns }

type Outcome =
    {
        /// Stored first among the page's events: the foe comes in, or is made.
        Events: Event list
        Actions: PlannedAction list
        Calls: Llm.CallRecord list
        /// What the question said, whatever came of it.
        Said: WhomBlow.Whom option
    }

/// The acts as they are, and no question.
let unasked (actions: PlannedAction list) : Outcome =
    { Events = []
      Actions = actions
      Calls = []
      Said = None }

/// The new creature that the page tells of, as an op with its stat block; None when no name can be copied from the page.
let private newOne (engine: Engine) tier (world: World) page input whom blows ct =
    task {
        let! reply, nameCall =
            tryJson<ToldName>
                engine.WhomNamer
                "ToldName"
                (Schema.forType<ToldName> Schema.Ids.Empty)
                (WhomPrompts.namerUser page input blows)
                ct

        match
            reply
            |> Result.toOption
            |> Option.bind (fun told ->
                WhomBlow.nameFrom world page input told.Name |> Option.map (fun name -> name, told.Pronouns))
        with
        | None -> return None, nameCall :: markers "whomfailed" (if reply.IsError then 1 else 0)
        | Some(name, pronouns) ->
            let spec = WhomBlow.made whom name (WhomBlow.lookFrom page name) pronouns

            // A person has a person's block already.
            if whom.IsNewPerson then
                return Some(CreateCharacter spec), [ nameCall ]
            else
                let ask agent rule question answers = askOdds engine agent rule question answers ct
                let! creature, calls = CreatureStep.creature ask spec.Name spec.Concept spec.Visual

                return
                    [ CreateCharacter spec ] |> Creatures.settle tier world (fun _ -> creature) |> List.tryHead,
                    nameCall :: calls
    }

/// The blows that a rule had refused, with what the player's words strike with: the attack question's own answer went with the
/// refusal, and so did a smite's spell. `world`: with the foe in it. Another target than the foe is not heard.
/// The smite is kept only when it changes no act but a refused one, and the foe is still struck.
let private rearmed
    engine
    (isStruck: PlannedAction list -> bool)
    (world: World)
    (input: string)
    (before: PlannedAction list)
    blows
    (struck: PlannedAction list)
    ct
    =
    task {
        let! answers =
            struck
            |> List.indexed
            |> TaskSeq.ofList
            |> TaskSeq.mapAsync (fun (index, action) ->
                task {
                    match action.Kind with
                    | Attack(foe, _) when Set.contains index blows ->
                        let isCasting =
                            struck |> List.exists (fun other -> other.Actor = action.Actor && other.Kind.IsCast)

                        // "Casts Burning Hands at the robbers" can be read as a blow, and the cast question was asked when
                        // nobody was there for the spell. No story: the foe who is meant has just come.
                        let! cast, castCalls =
                            if isCasting then
                                System.Threading.Tasks.Task.FromResult([ action ], [])
                            else
                                SideQuestions.askCasts engine world "" input [ action ] [ action ] ct

                        match cast with
                        | [ { Kind = Cast(_, targets) } as cast ] when List.contains foe targets ->
                            return cast, castCalls
                        | _ ->
                            let! asked, calls = SideQuestions.askAttack engine world input action ct

                            return
                                (match asked.Kind with
                                 | Attack(target, weapon) when target = foe ->
                                     { action with
                                         Kind = Attack(foe, weapon) }
                                 | _ -> action),
                                castCalls @ calls
                    | _ -> return action, []
                })
            |> TaskSeq.toListAsync

        let armed = List.map fst answers
        let smitten = CastChoice.smites world input armed

        let isOnlyRefused =
            smitten.Length = before.Length
            && List.zip3 before armed smitten
               |> List.forall (fun (was, plain, now) -> was.Kind.IsImpossible || plain = now)

        return
            [ if isOnlyRefused then
                  smitten
              armed ]
            |> List.tryFind isStruck
            |> Option.defaultValue struck,
            List.collect snd answers
    }

/// The page's acts, with each blow that found nobody at a foe whom only the page has, made now. A foe near by whom the answer
/// names stays where the log has them: on the blind lines a guess in the dark fetched them (docs/design/real-monsters.md). In any doubt the acts are as they were.
/// Markers: "whomasked", "whomnew" for one that is made, "whomfailed" when an answer's odds could not be read.
let settle
    (engine: Engine)
    (storySeed: uint64)
    (tier: XpAward)
    (pages: Page list)
    (world: World)
    (input: string)
    (answer: PlannedAction list)
    (actions: PlannedAction list)
    ct
    =
    task {
        let seen = PlayersView.world pages world

        match WhomBlow.missed world answer actions, List.tryLast pages with
        | [], _
        | _, None -> return unasked actions
        | _ when WhomBlow.hidesSomebody world seen -> return unasked actions
        | missed, Some page ->
            let known = WhomBlow.known pages seen
            let blows = List.map snd missed
            let options = WhomBlow.options known (WhomBlow.bystanders seen)

            let put order =
                task {
                    let! odds, call =
                        askOdds
                            engine
                            "whomcheck"
                            WhomPrompts.rule
                            (WhomPrompts.question seen known page.Narration input blows order)
                            (Creatures.letters order.Length)
                            ct

                    return (order, odds), call
                }

            let! answers = [ options; List.rev options ] |> untilShort (WhomBlow.verdict >> Option.isSome) put
            let answered = answers |> List.map fst

            let calls =
                (answers |> List.map snd)
                @ [ marker "whomasked" ]
                @ markers "whomfailed" (if WhomBlow.isUnread answered then 1 else 0)

            let said = WhomBlow.verdict answered

            let! brought, newCalls =
                match said with
                | Some(WhomBlow.NewPerson | WhomBlow.NewCreature as whom) ->
                    task {
                        let! op, newCalls = newOne engine tier world page.Narration input whom blows ct

                        return
                            op |> Option.bind (WhomBlow.bringNew storySeed pages.Length tier pages world missed actions),
                            newCalls
                    }
                | _ -> System.Threading.Tasks.Task.FromResult(None, [])

            match brought with
            | None ->
                return
                    { unasked actions with
                        Calls = calls @ newCalls
                        Said = said }
            | Some(events, struck) ->
                let! struck, weaponCalls =
                    let after = Evolve.fold world events

                    /// The foe who has just been made is still struck.
                    let isStruck acts =
                        Combat.partyAttacks storySeed pages.Length after acts
                        |> List.exists (fun (id, _) -> not (world.Characters.ContainsKey id))

                    rearmed engine isStruck after input actions (missed |> List.map fst |> Set.ofList) struck ct

                return
                    { Events = events
                      Actions = struck
                      Calls = calls @ newCalls @ weaponCalls @ [ marker "whomnew" ]
                      Said = said }
    }

/// The acts of a page that is played again with the foe whom its own answer made (`WhomBlow.late`), each blow at them with the
/// cast and the weapon asked about again. `world`: with the foe in it.
/// Marker: "latefoe".
let strikeLate engine storySeed page (world: World) (input: string) before (late: WhomBlow.Late) ct =
    task {
        let isStruck acts =
            Combat.partyAttacks storySeed page world acts |> List.exists (fun (id, _) -> id = late.Foe.Id)

        let! armed, calls = rearmed engine isStruck world input before late.At late.Struck ct

        return
            { Events = late.Events
              Actions = armed
              Calls = calls @ [ marker "latefoe" ]
              Said = None }
    }
