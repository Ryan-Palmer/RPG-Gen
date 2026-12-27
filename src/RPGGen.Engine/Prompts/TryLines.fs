/// Code's own lines on a round page (#400, docs/design/won-tries.md): what a hero tried that was no blow, whether it
/// worked, and what is so now; and who fell, died, gave up or ran. The Resolver and the Narrator read the same words.
module RPGGen.Engine.TryLines

open System
open System.Text.RegularExpressions
open RPGGen.Core

/// A hero's check or contest on a round page, as rolled.
type Try =
    {
        Order: PlannedAction
        Rolled: CheckKind
        /// Whom it was rolled against.
        Against: CharacterId option
        IsWon: bool
        /// It was meant to stop a foe (a demand, a scare, a calming hand), by what it won: the check may be of any skill.
        IsDemand: bool
    }

/// The try of this turn, if it is a hero's own check or contest; a saving throw is none.
let ofTurn (world: World) (turn: RoundTurns.Told) =
    let order = turn.Orders |> List.tryFind (fun order -> order.Kind.IsCheck || order.Kind.IsContest)

    let rolled =
        turn.Rolls
        |> List.tryPick (function
            | Checked(_, SavingThrow _, _, _, _) -> None
            | Checked(who, kind, _, _, isWon) when who = turn.Who -> Some(kind, None, isWon)
            | Contested(who, _, foe, _, isWon) when who = turn.Who -> Some(AbilityCheck Strength, Some foe, isWon)
            | _ -> None)

    match order, rolled with
    | Some order, Some(kind, against, isWon) when List.contains turn.Who world.Party ->
        let kind =
            match order.Kind with
            | Contest(asked, _, _) -> asked
            | _ -> kind

        Some
            { Order = order
              Rolled = kind
              Against = against
              IsWon = isWon
              IsDemand = false }
    | _ -> None

/// The orders of this turn that would have done something to somebody, and that the rules refused because the hero had acted
/// already (#517). Other extras (a glance, a blade drawn) are harmless, and the page may tell them. None for a hero who fell
/// before their turn or who leaves, and not the played act written twice. As others leave, `Leaving.rank` may play a later
/// order than the first, so an act that has its dice is never told as undone.
let undone (turn: RoundTurns.Told) =
    let isRefused = turn.Rolls |> List.contains (Refused(turn.Who, CombatOrders.OneAction))

    let hasDice kind =
        turn.Rolls
        |> List.exists (fun roll ->
            match kind, roll with
            | Attack(target, _), Attacked(who, whom, _, _, _, _, _, _)
            | Contest(_, target, _), Contested(who, _, whom, _, _) -> who = turn.Who && whom = target
            | _ -> false)

    let isLost =
        turn.Rolls
        |> List.exists (function
            | Skipped _
            | DeathSave _ -> true
            | _ -> false)

    match turn.Orders |> List.filter (fun order -> not (ActionKinds.isBonusFeature order.Kind)) with
    | played :: extras when isRefused && not isLost && not (turn.Orders |> List.exists _.Kind.IsFlee) ->
        extras
        |> List.filter (fun order ->
            order.Intent <> played.Intent
            && not (hasDice order.Kind)
            && (match order.Kind with
                | Attack _ -> true
                | Contest(check, _, _) -> check <> SkillCheck Stealth
                | Cast _ -> Leaving.takesAction played
                | _ -> false))
    | _ -> []

/// The order without a blow that its words tell too, when that blow was refused: "stands up and strikes the figure with her
/// mace" is "stands up". The part after an "and" goes when a verb opens it and it shares a word with a refused blow.
let private withoutBlow (actor: string) (refused: PlannedAction list) (order: PlannedAction) =
    let told (text: string) =
        Cues.words text
        |> Set.filter (fun word -> word.Length > 3 && not ((Cues.words actor).Contains word))

    let blows = refused |> List.filter _.Kind.IsAttack |> List.map (_.Intent >> told) |> Set.unionMany

    let blow =
        Regex.Matches(order.Intent, @",? and (?:then )?(?!(?:the|a|an|his|her|their|its)\b)(?=[a-z])")
        |> Seq.tryFind (fun joint ->
            not (Set.intersect blows (told (order.Intent.Substring(joint.Index + joint.Length)))).IsEmpty)

    match blow with
    | Some joint when joint.Index > 0 ->
        { order with
            Intent = order.Intent.Substring(0, joint.Index) }
    | _ -> order

/// A sentence: a capital first, and a full stop unless it has its own end.
let private sentence (words: string) =
    let words = words.Trim()

    if words = "" then
        ""
    else
        let ended = if ".!?\"”".Contains words[words.Length - 1] then words else words + "."
        string (Char.ToUpperInvariant ended[0]) + ended.Substring 1

/// Whether an order is only a bare act: "draw the bow", with no actor.
let private isBare (intent: string) =
    Regex.IsMatch(
        intent,
        @"^(?:focus|swing|bring|cling|fling|sling|string|sing|wring|apply|rely|rally|reply|feed|heed|speed|shed|(?!(?:to|he|she|they|the)\b)[a-z]+(?<!(?<!s)s|ly|ing|ed))(?:\s|$)"
    )

/// What the order says, with its actor named and no full stop. A bare act keeps its "to": "to draw the bow".
let private tried (actor: string) (order: PlannedAction) =
    // "she tries to hide" is the actor's own.
    let intent =
        Regex.Replace(
            order.Intent.Trim().TrimEnd('.'),
            "^(?:he|she|they) (?=[a-z]+s\\b)",
            actor + " ",
            RegexOptions.IgnoreCase
        )

    // "draw Mira's dagger" does not say who draws it.
    let namesActor =
        Cues.namesSomeone
            actor
            (Id.character order.Actor)
            (Regex.Replace(intent, $"(?<!^){Regex.Escape actor}['’]s", ""))

    if intent = "" || namesActor then intent
    elif isBare intent then $"to {intent}"
    // "watching the wolf's movements"
    elif Regex.IsMatch(intent, @"^[a-z]+ing\b") then $"{actor} is {intent}"
    elif Char.IsLower intent[0] then $"{actor} {intent}"
    else $"{actor}: {intent}"

/// What was refused because the hero had acted already (`undone`), a sentence for each (#517).
let undoneLines (world: World) (turn: RoundTurns.Told) =
    let hero = Slice.name world turn.Who

    undone turn
    |> List.map (fun order ->
        match order.Kind with
        | Attack(target, _) -> $"{hero} strikes no blow at {Slice.name world target}: there is no time for both"
        | _ -> $"{hero} has no time left for this, and does not do it: {tried hero order}")

/// The same after a success, where a word for trying reads as a failure: "struggles to find her footing" is "manages to
/// find her footing", and "struggles to her feet" is "gets to her feet". Only the actor's own trying: at the start, or after
/// "and", "then" or a comma with no "as", "while" or "who" before it, where somebody else may be the one who tries. Also
/// whether a word was changed so.
let private achieved (actor: string) (order: PlannedAction) =
    let full, first = Regex.Escape actor, Regex.Escape(actor.Split(' ')[0])
    let trying = "(?:tries|attempts|struggles|scrambles|strains|strives|seeks|fights|endeavou?rs)"

    let alone =
        @"(?<=^(?:(?!\b(?:as|while|who|whom|whose|when|where|that|which|until|before|after|so|if)\b).)*)"

    let actorDoes = $@"((?:^(?:{full}|{first})\b|{alone}(?:\b(?:and|then)|:|,)))((?: \w+ly)?)"

    let replace (pattern: string) (into: string) (words: string) =
        Regex.Replace(words, pattern, into, RegexOptions.IgnoreCase)

    let said = tried actor order

    let words =
        said
        |> replace $@"{actorDoes} {trying} to (?=(?:his|her|their|its) feet\b)" "$1$2 gets to "
        |> replace $@"{actorDoes} {trying} to (?!(?:the|a|an|his|her|their|its)\b)" "$1$2 manages to "
        |> replace "^to (?:(?:try|attempt|struggle|strain|strive|seek|fight) to )?" $"{actor} manages to "

    words, words <> said || Regex.IsMatch(words, @"\b(?:manages to|succeeds)\b")

/// Whether a try was one of words: a demand, a plea or a lie. The act then tells what somebody else is to do ("orders the
/// wolf to surrender"), so "and succeeds" would say that they did.
let private isTalk (made: Try) =
    match made.Rolled with
    | SkillCheck(Intimidation | Persuasion | Deception)
    | AbilityCheck Charisma -> true
    | _ -> false

/// How a foe stands, as somebody who watches it can tell.
let private health (foe: Character) =
    if foe.Hp.Current >= foe.Hp.Max then "unhurt so far"
    elif foe.Hp.Current * 2 >= foe.Hp.Max then "hurt, but still strong"
    else "badly hurt"

/// What is so now, from the gain that the question gave.
let gained (world: World) (actor: CharacterId) (gain: WonTries.Gain) =
    let name = Slice.name world
    let hero = name actor

    match gain with
    | WonTries.Sees foe ->
        let how = world.Characters.TryFind foe |> Option.map health |> Option.defaultValue "still there"

        $"{hero} has a clear view of {name foe}, who is {how}"
    | WonTries.Breath -> $"{hero} has breath and a steady hand again"
    | WonTries.Bound one when one = actor -> $"{hero}'s wound is bound and no longer bleeds"
    | WonTries.Bound one -> $"{hero} has bound {name one}'s wound, and it no longer bleeds"
    | WonTries.Footing -> $"{hero} is up, with firm ground underfoot"
    | WonTries.Beside friend -> $"{hero} and {name friend} are side by side now"
    | WonTries.InHand thing -> $"{hero} has the {world.Items[thing] |> Cues.ownName |> _.Trim()} in hand"

/// Whether this edge is on this one now, whoever won it.
let private hasEdge (world: World) (who: CharacterId) kind =
    world.Combat
    |> Option.bind _.Edges
    |> Option.defaultValue []
    |> List.exists (fun edge -> edge.On = who && edge.Kind = kind)

/// What a won try did by its turn's own events: an edge, a hold, a knock-down, a hero freed or out of danger. None when
/// the dice gave nothing, and the question is asked.
let private byTheDice (world: World) (events: Event list) (answer: RulingAnswer option) (made: Try) =
    let name = Slice.name world
    let actor = made.Order.Actor

    let refused foe =
        events
        |> List.exists (function
            | EdgeWon { On = on; Kind = EdgeKind.Steeled } -> on = foe
            | _ -> false)
        || hasEdge world foe EdgeKind.Steeled

    events
    |> List.choose (function
        | EdgeWon edge when edge.By = actor ->
            match edge.Kind with
            | EdgeKind.Open -> Some $"{name edge.On} is left open to the party's blows"
            | EdgeKind.Hindered -> Some $"{name edge.On} is hampered, and will strike badly"
            | EdgeKind.Unbalanced when refused edge.On ->
                Some $"{name edge.On} does not give up, but is shaken, and the next blow from there will go badly"
            | EdgeKind.Unbalanced -> Some $"{name edge.On} is shaken, and the next blow from there will go badly"
            | EdgeKind.Hidden -> Some $"{name actor} is out of the foes' sight"
            | EdgeKind.Steeled -> None
        // The answer tells it from a monk's Patient Defense beside another try.
        | FeatureStarted(who, { Feature = Dodging }) when
            who = actor
            && (match answer with
                | Some(EdgeAnswer(_, Clear)) -> true
                | _ -> false)
            ->
            Some $"{name actor} is on guard now, and hard to hit"
        | ConditionAdded(foe, (Grappled | Restrained), _) when made.Against = Some foe ->
            Some $"{name actor} has hold of {name foe}"
        | ConditionAdded(foe, Prone, _) when made.Against = Some foe -> Some $"{name foe} is down on the ground"
        | ConditionRemoved(who, (Grappled | Restrained)) when who = actor -> Some $"{name actor} is free again"
        | DeathSaveRolled(who, tally) when
            made.Rolled = SkillCheck Medicine && who <> actor && tally = DeathSaves.stable
            ->
            Some $"{name who} is out of danger, but still unconscious"
        | _ -> None)
    |> List.distinct
    |> function
        | [] -> None
        | found -> Some(Names.joinAnd found)

/// One of these ways to say a thing, by the round and the words, so that the same try again does not sound the same.
let private oneOf (world: World) (ways: string list) (words: string) =
    let round = world.Combat |> Option.map _.Round |> Option.defaultValue 0
    ways[(words.Length + round) % ways.Length]

/// What did not come about when the try was lost. `answer`: what it aimed at, by the questions asked before the dice. A
/// foe who has fallen or stopped fighting by then is not said to fight on: the skill tells it. Nor is what an earlier act
/// won said to be gone: a foe left open before is still open. `events`: the turn's own.
let private missed (world: World) (events: Event list) (answer: RulingAnswer option) (made: Try) =
    let name = Slice.name world
    let hero = name made.Order.Actor
    let oneOf ways = oneOf world ways made.Order.Intent

    let fights id =
        world.Characters.TryFind id
        |> Option.exists (fun foe -> foe.Life = Alive && foe.Attitude = Hostile && Sheet.canAct foe)

    let answer =
        answer
        |> Option.filter (function
            | EdgeAnswer(foe, _) -> fights foe
            | _ -> true)

    let against = made.Against |> Option.filter fights

    let has condition id =
        world.Characters.TryFind id |> Option.exists (fun one -> one.Conditions.ContainsKey condition)

    let isSoAlready =
        match answer, against with
        | Some(EdgeAnswer(foe, Opening)), _ -> hasEdge world foe EdgeKind.Open
        | Some(EdgeAnswer(foe, Hinder)), _ -> hasEdge world foe EdgeKind.Hindered
        | Some(ContestAnswer Grapple), Some foe -> has Grappled foe || has Restrained foe
        | Some(ContestAnswer ShoveDown), Some foe -> has Prone foe
        | _ -> made.Rolled = SkillCheck Stealth && hasEdge world made.Order.Actor EdgeKind.Hidden

    let hasStoodUp =
        events
        |> List.exists (function
            | ConditionRemoved(who, Prone) -> who = made.Order.Actor
            | _ -> false)

    match answer, against, made.Rolled with
    | _ when world.Characters.TryFind made.Order.Actor |> Option.exists Sheet.held -> $"{hero} is still held"
    | _ when isSoAlready -> "it changes nothing"
    | Some(EdgeAnswer(foe, Opening)), _, _ ->
        oneOf
            [ $"{name foe} is not fooled, and keeps up its guard"
              $"{name foe} gives the party no opening"
              $"it does not throw {name foe} off for a moment" ]
    | Some(EdgeAnswer(foe, Hinder)), _, _ ->
        oneOf
            [ $"{name foe} is not hampered, and fights on as before"
              $"{name foe} is as free to strike as before"
              $"it does not slow {name foe} at all" ]
    | Some(EdgeAnswer(foe, GiveUp)), _, _ ->
        oneOf
            [ $"{name foe} does not give in, and fights on"
              $"{name foe} will not hear of it"
              $"it does not move {name foe} to stop" ]
    | Some(ContestAnswer Grapple), Some foe, _ -> $"{name foe} is not held"
    | Some(ContestAnswer ShoveDown), Some foe, _ -> $"{name foe} is still standing"
    | Some(ContestAnswer PushAway), Some foe, _ -> $"{name foe} does not move"
    | _, _, SkillCheck Stealth -> $"{hero} is still in plain sight"
    | _, Some foe, _ ->
        oneOf [ $"{name foe} holds out against it"; $"{name foe} gives no ground"; $"{name foe} shrugs it off" ]
    | _, _, SkillCheck(Perception | Insight | Investigation | Arcana | History | Nature | Religion | Survival) ->
        oneOf
            [ $"{hero} learns nothing from it"
              $"{hero} makes out nothing new"
              $"it leaves {hero} none the wiser" ]
    | _, _, SkillCheck Medicine ->
        oneOf [ "it does no good"; "the hurt is no better for it"; $"{hero}'s hands cannot do it in time" ]
    | _, _, SkillCheck(Athletics | Acrobatics) when hasStoodUp -> $"{hero} is up, but no more than that"
    | _, _, SkillCheck(Athletics | Acrobatics) ->
        oneOf
            [ $"{hero} is no better placed than before"
              $"{hero} does not get that far"
              $"{hero} cannot do it in time" ]
    | _ -> oneOf [ "nothing comes of it"; $"{hero} cannot do it in time"; "it changes nothing" ]

/// What code can say of a try before the question: its result, or that the question is to be asked (None). `world` and
/// `events`: as the turn ended, and its own.
let known (world: World) (events: Event list) (answer: RulingAnswer option) (made: Try) =
    if made.IsWon then byTheDice world events answer made else Some(missed world events answer made)

/// The try without the blow that was refused beside it (#517).
let withoutRefused (world: World) (turn: RoundTurns.Told) (made: Try) =
    { made with
        Order = withoutBlow (Slice.name world turn.Who) (undone turn) made.Order }

/// The turn's line: the try with `result` (empty when nothing is known of what it gave), then whatever else the turn's dice did (`others`, in the storyteller's words).
/// A lost try's result comes first: an act told as a fact, with "and fails" after it, was told as done.
let line (world: World) (made: Try) (result: string) (others: string list) =
    let hero = Slice.name world made.Order.Actor
    let oneOf ways = oneOf world ways made.Order.Intent

    let told =
        if made.Order.Intent.Trim().TrimEnd('.') = "" then
            [ (if made.IsWon then $"{hero} manages it" else $"{hero} does not manage it"); result ]
        elif made.IsWon && (isTalk made || made.IsDemand) then
            let words = tried hero made.Order

            let words =
                Regex.Replace(
                    words,
                    "^to (?:(?:try|attempt|struggle|strain|strive|seek|fight) (?:to|and) )?",
                    $"{hero} tries to "
                )
            // An act without words ("waves a torch to drive the wolf off") is not convincing: what it won follows.
            [ (if isTalk made then words + ", and is convincing" else words); result ]
        elif made.IsWon then
            let words, isPlain = achieved hero made.Order

            [ if isPlain then words else words + oneOf [ ", and succeeds"; ", and it works" ]
              result ]
        else
            let failing =
                oneOf
                    [ $"{hero} tries this and fails"
                      $"{hero} does not manage this"
                      $"{hero} tries, but it does not work" ]

            [ $"{failing}: {tried hero made.Order}"; result ]

    told @ others |> List.map sentence |> List.filter ((<>) "") |> String.concat " "

/// One sentence for each fighter who fell, died, gave up or ran on the page, in the fight's order. A hero's death has a
/// sentence of its own (`Deaths.toldAfter`). `events`: the whole page's.
let losses (before: World) (after: World) (fight: Combat) (events: Event list) =
    let nameOf id = Slice.name after id
    let namesakes id = fight.Order |> List.filter (fun one -> nameOf one.Id = nameOf id)
    let life (world: World) id = world.Characters.TryFind id |> Option.map _.Life

    let lost (one: Combatant) =
        let left =
            events
            |> List.tryPick (function
                | CombatantLeft(who, how) when who = one.Id -> Some how
                | _ -> None)

        let attitude (world: World) = world.Characters.TryFind one.Id |> Option.map _.Attitude

        /// A foe who yields is only no longer Hostile. One who was no foe before the fight ends as it began.
        let gaveUp =
            one.Side = FoeSide
            && attitude after <> Some Hostile
            && (attitude after <> attitude before || events |> List.contains (AttitudeChanged(one.Id, Hostile)))

        match left, life before one.Id, life after one.Id with
        | None, _, Some Alive when gaveUp -> Some "has given up and fights no more"
        | Some LeftHow.Yielded, _, Some Alive -> Some "has given up and fights no more"
        | Some LeftHow.Fled, _, Some Alive -> Some "has run from the fight and is gone"
        | _, was, Some Dead when one.Side = FoeSide && was <> Some Dead -> Some "is dead"
        | _, was, Some Down when was <> Some Down && was <> Some Dead -> Some "has fallen, and lies unconscious"
        | _ -> None

    fight.Order
    |> List.choose (fun one -> lost one |> Option.map (fun what -> one.Id, what))
    |> List.mapFold
        (fun told (id, what) ->
            let name = nameOf id

            let called =
                match (namesakes id).Length > 1, List.contains name told with
                | false, _ -> name
                | true, false -> $"one {name}"
                | true, true -> $"another {name}"

            sentence $"{called} {what}", name :: told)
        []
    |> fst
