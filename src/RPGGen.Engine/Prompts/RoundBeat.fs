/// The beat of a round page, written by code from the dice (#400, docs/design/round-pages.md): for each turn, in order,
/// what was tried, what came of it and whom it hurt, felled or killed. The Resolver and the Narrator read the same lines.
/// The page never holds them word for word: the Narrator retells them.
module RPGGen.Engine.RoundBeat

open System
open System.Text.RegularExpressions
open RPGGen.Core

/// The combatant whose turn it is, and the world as an act of it began and ended.
type private Scene =
    {
        Who: CharacterId
        Start: World
        Finish: World
        /// Whether the turn holds a blow, by this act or another.
        Strikes: bool
        /// Whether the act itself wounds, fells or kills somebody.
        Harms: bool
    }

let private ordinals = [ "first"; "second"; "third"; "fourth"; "fifth"; "sixth"; "seventh"; "eighth" ]

/// Someone's name; foes who share one are "the first Thug" and "the second Thug", always in the same order.
let private name (scene: Scene) id =
    let name = Slice.name scene.Finish id

    let alike =
        scene.Start.Combat
        |> Option.orElse scene.Finish.Combat
        |> Option.map _.Order
        |> Option.defaultValue []
        |> List.map _.Id
        |> List.filter (fun other -> Slice.name scene.Finish other = name)
        |> List.sort

    match alike |> List.tryFindIndex ((=) id) |> Option.bind (fun index -> List.tryItem index ordinals) with
    | Some ordinal when alike.Length > 1 -> $"the {ordinal} {name}"
    | _ -> name

/// A sentence: a capital first, and a full stop unless it has its own end.
let private sentence (words: string) =
    let words = words.Trim()

    if words = "" then
        ""
    else
        let ended = if ".!?\"”".Contains words[words.Length - 1] then words else words + "."
        string (Char.ToUpperInvariant ended[0]) + ended.Substring 1

let private isParty (world: World) id = world.Party |> List.contains id

/// Whether an order is only a bare act: "draw the bow", with no actor.
let private isBare (intent: string) = Regex.IsMatch(intent, @"^[a-z]+(?<!s|ly|ing|ed)\s")

/// What the order says, with its actor named, nobody out cold who is up (`Awake`), and no full stop.
let private tried (scene: Scene) (order: PlannedAction) =
    let actor = name scene order.Actor
    let intent = (Awake.told scene.Start order.Actor (order.Intent.Trim())).Trim().TrimEnd('.')

    if intent = "" || Cues.namesSomeone actor (Id.character order.Actor) intent then intent
    elif isBare intent then $"{actor} means to {intent}"
    elif Char.IsLower intent[0] then $"{actor} {intent}"
    else $"{actor}: {intent}"

/// The same after its result, where a bare act is no mere wish: "Bram succeeds at this: to shove the thug aside".
let private triedAfter (scene: Scene) (order: PlannedAction) =
    let words = tried scene order
    let means = $"{name scene order.Actor} means to "

    if isBare (order.Intent.Trim()) && words.StartsWith means then
        "to " + words.Substring means.Length
    else
        words

/// The same after a success, where a word for trying reads as a failure: "struggles to find her footing" is "manages to find
/// her footing", and "struggles to her feet" is "gets to her feet". Only the actor's own trying, not a foe's ("as it tries
/// to flee"). A failure keeps the word, and so do the order and the player's words: only this line changes.
let private achieved (scene: Scene) (order: PlannedAction) =
    let first = Regex.Escape((name scene order.Actor).Split(' ')[0])
    let trying = "(?:tries|attempts|struggles|strains|strives|seeks|fights|endeavou?rs)"
    let actorDoes = $@"(\b{first}|\b(?:he|she|they|and|then)|:|,)((?: \w+ly)?)"

    let replace (pattern: string) (into: string) (words: string) =
        Regex.Replace(words, pattern, into, RegexOptions.IgnoreCase)

    triedAfter scene order
    |> replace $@"{actorDoes} {trying} to (?=(?:his|her|their|its) feet\b)" "$1$2 gets to "
    |> replace $@"{actorDoes} {trying} to (?!(?:the|a|an|his|her|their|its)\b)" "$1$2 manages to "
    |> replace "^to (?:try|attempt|struggle|strain|strive|seek|fight) to " "to "

/// Whether the order's words name someone else here and not the one the dice were rolled against: the words are then not
/// told, for the line would say two things.
let private namesAnother (scene: Scene) (order: PlannedAction) (target: CharacterId) =
    let characters = scene.Start.Characters

    let isNamed (character: Character) = Cues.namesSomeone character.Name (Id.character character.Id) order.Intent

    match characters.TryFind target with
    | None -> false
    | Some opponent ->
        not (isNamed opponent)
        && characters.Values
           |> Seq.exists (fun other ->
               other.Location = opponent.Location
               && other.Id <> target
               && not (isParty scene.Start other.Id)
               && isNamed other)

/// "Hilde casts Bless on Bram": the order's words when they name the spell or the feature, else code's.
let private opening (scene: Scene) (order: PlannedAction) (verb: string) (thing: string) =
    if order.Intent.Contains(thing, StringComparison.OrdinalIgnoreCase) then
        tried scene order
    else
        $"{name scene order.Actor} {verb} {thing}"

/// Whom a spell that lands with a weapon's hit is aimed at (#405): its act is told as an attack.
let private (|Swing|_|) (kind: ActionKind) =
    match kind with
    | Attack(target, _)
    | Cast(SpellId(Spells.Carried _), target :: _) -> Some target
    | _ -> None

let private isBreath (order: PlannedAction option) = order |> Option.exists _.Kind.IsBreathe

/// An act that opens with its spell or feature, before what it did; None for any other act.
let private openingOf (scene: Scene) (order: PlannedAction option) =
    // Code has found another foe for an act aimed at one who had fallen: the player's words name the wrong one.
    let isElsewhere targets =
        targets
        |> List.exists (fun target ->
            scene.Start.Characters.TryFind target
            |> Option.exists (fun character -> character.Attitude = Hostile && character.Life <> Alive))

    let opening order verb thing targets =
        if isElsewhere targets then
            $"{name scene order.Actor} {verb} {thing}"
        else
            opening scene order verb thing

    match order |> Option.map (fun order -> order, order.Kind) with
    | Some(_, Swing _) -> None
    | Some(order, Cast(spell, targets)) ->
        let thing = Spells.tryFind (Id.spell spell) |> Option.map _.Name |> Option.defaultValue (Id.spell spell)

        Some(opening order "casts" thing targets)
    // Its result is told for each hero it catches (#407).
    | Some(_, Breathe breath) ->
        Some $"{name scene scene.Who} breathes its {breath} over everyone who stands against it"
    | Some(order, UseFeature(feature, target)) ->
        let thing =
            Features.tryUsable (Id.feature feature)
            |> Option.map _.Name
            |> Option.defaultValue (Id.feature feature)

        Some(opening order "uses" thing (Option.toList target))
    | _ -> None

/// What an order that rolled nothing did. An Attack order that rolled nothing is code's dodge (a foe with nobody to
/// fight), so it keeps on guard like a Dodge.
let private unrolled (scene: Scene) (order: PlannedAction option) =
    let who = name scene scene.Who

    let onGuard =
        if scene.Strikes then $"{who} keeps on guard" else $"{who} keeps on guard and does not attack"

    match order with
    | None -> [ onGuard ]
    | Some order ->
        match order.Kind with
        | Cast _
        | UseFeature _ -> []
        | Dodge _
        | Breathe _
        | Attack _ -> [ onGuard ]
        | Flee _ -> [ $"{who} heads for the way out" ]
        | Yield _ -> [ $"{who} gives up and stops fighting" ]
        | _ -> [ tried scene order ]

let private withWeapon (weapon: string) =
    weapon.Replace("Unarmed Strike", "bare hands", StringComparison.OrdinalIgnoreCase)

/// The weapon of an attack, and the spell that did not go with it ("Longsword (Divine Smite not spent)", #405).
let private weaponAndUnspent (weapon: string) =
    let found = Regex.Match(weapon, @"^(.+) \((.+) not spent\)$")

    if found.Success then
        withWeapon found.Groups[1].Value, Some found.Groups[2].Value
    else
        withWeapon weapon, None

/// Whether these events wound, fell or kill somebody.
let private isHarm (events: Event list) =
    events
    |> List.exists (function
        | Damaged(_, amount, _, _, _) -> amount > 0
        | LifeChanged(_, life) -> life <> Alive
        | _ -> false)

/// After an act that failed. An act that hurts somebody says so itself.
let private noBlow (scene: Scene) =
    if scene.Harms then [] else [ "No blow is struck in this, and nobody is wounded by it" ]

/// After an act that worked. `noBlow` there was told as a miss: the act then failed on the page.
let private isDone (scene: Scene) = if scene.Harms then "It is done" else "It is done, and it wounds nobody"

/// What a hero does whose order says that they are out cold, while they are up.
let private awake (scene: Scene) who = $"{name scene who} is awake, and does nothing this time"

/// One die of an act in words. `first`: the first die of its act, which tells what was tried.
let private rolled (scene: Scene) (order: PlannedAction option) (first: bool) (alone: bool) (result: RollResult) =
    let name = name scene

    match result with
    | Attacked(attacker, target, weapon, _, _, hit, critical, _) ->
        // A party member's own words are told while the blow goes where they meant it; code may have found another foe.
        let meant =
            order
            |> Option.filter (fun order ->
                first
                && isParty scene.Finish order.Actor
                && (match order.Kind with
                    | Swing aimed ->
                        aimed = target
                        && not (namesAnother scene order target)
                        && not (Awake.isFalseOf scene.Start order.Actor order.Intent)
                    | _ -> false))

        let weapon, unspent = weaponAndUnspent weapon
        let withWeapon = $"with {weapon}"

        [ match meant with
          | Some order ->
              tried scene order

              if critical then $"The attack {withWeapon} hits {name target}, and it is a fierce blow"
              elif hit then $"The attack {withWeapon} hits {name target}"
              else $"The attack {withWeapon} misses {name target}"
          | None ->
              if critical then $"{name attacker} lands a fierce blow on {name target} {withWeapon}"
              elif hit then $"{name attacker} attacks {name target} {withWeapon} and hits"
              else $"{name attacker} attacks {name target} {withWeapon} and misses"

          match unspent with
          | Some spell -> $"The magic of {spell} is not used"
          | None -> () ]
    | Checked(who, SavingThrow _, _, _, held) when who <> scene.Who && isBreath order ->
        // Half of a breath still hurts, so nobody "resists" it (#407).
        [ if held then $"{name who} takes half the force of it" else $"{name who} takes the full force of it" ]
    | Checked(who, SavingThrow _, _, _, held) when who <> scene.Who ->
        [ if held then $"{name who} resists it" else $"{name who} does not resist it" ]
    | Checked(_, _, _, _, works) ->
        // The result comes before the act: an act told as a fact and then "It fails" was read as done.
        [ match order with
          | Some order when first ->
              if works then
                  $"{name order.Actor} succeeds at this: {achieved scene order}"
                  isDone scene
              else
                  $"{name order.Actor} tries this and fails, so it does not come about: {triedAfter scene order}"
                  yield! noBlow scene
          | _ -> if works then "It works" else "It fails" ]
    | Contested(actor, _, opponent, _, actorWins) ->
        [ match order with
          | Some order when first && not (namesAnother scene order opponent) ->
              if actorWins then
                  $"{name actor} succeeds at this, and {name opponent} cannot stop it: {achieved scene order}"
              else
                  $"{name actor} tries this, but {name opponent} holds out, so it does not come about and nothing changes: {triedAfter scene order}"
          | _ ->
              if actorWins then
                  $"{name actor} gets the better of {name opponent}"
              else
                  $"{name actor} tries to get the better of {name opponent} and fails, and nothing changes"

          if actorWins then isDone scene else yield! noBlow scene ]
    | Unrolled _ -> unrolled scene order
    // The reason is the whole of it: "Bram stays, so the party does not leave" (#397).
    | Refused(_, reason) when Leaving.tellsWhoStayed reason -> [ reason ]
    | Refused(who, reason) when Awake.isFalseOf scene.Start who reason -> [ awake scene who ]
    | Refused(who, reason) when Awake.isFalseReason scene.Start who reason ->
        let what = order |> Option.map (tried scene) |> Option.defaultValue (name who)
        [ $"{what}: this does not happen" ]
    | Refused(who, reason) ->
        let what = order |> Option.map (tried scene) |> Option.defaultValue (name who)

        [ if Refusals.isNoTime reason then
              $"{what}: there is no time for that, and it does not happen"
          else
              $"{what}: this does not happen, because {Refusals.clause scene.Finish.Characters[who] reason}"
          if alone then
              $"{name who} does nothing else" ]
    | Closed(who, toward, _) -> [ $"{name who} moves in on {name toward}, and there is no time for a blow yet" ]
    | Skipped(who, _) -> [ $"{name who} finds no foe left standing" ]
    | DeathSave _
    | Initiative _ -> []

let private lifeIn (world: World) id = world.Characters.TryFind id |> Option.map _.Life

/// Whether a condition's coming or going is told with who fell or rose, not as a fact of its own.
let private bodily (condition: Condition) = condition = Prone || condition = Unconscious

/// A condition in story words, as it comes and as it goes.
let private conditionWords (condition: Condition) =
    match condition with
    | Grappled -> "is held fast", "is no longer held"
    | Restrained -> "is caught and can hardly move", "is free again"
    | Incapacitated -> "can do nothing", "can act again"
    | other ->
        let word = (string other).ToLowerInvariant()
        $"is {word}", $"is no longer {word}"

/// Who gave up, or ran, by an act's events.
let private leavers (events: Event list) =
    events
    |> List.choose (function
        | CombatantLeft(who, _) -> Some who
        | _ -> None)

/// What a wound did beside the hurt itself, from its reason (`Harm.hurt`, `Harm.fortitude`).
let private woundNote (reasons: string list) =
    if reasons |> List.exists _.Contains("double harm") then ", for it does double harm"
    elif reasons |> List.exists _.Contains("half harm") then ", though it does only half harm"
    else ""

/// What an act did to one person: hurt, felled, killed, woken, out of danger.
let private fate (scene: Scene) (events: Event list) (who: CharacterId) =
    let name = name scene who

    let wounds =
        events
        |> List.choose (function
            | Damaged(struck, amount, _, reason, hp) when struck = who -> Some(amount, reason, hp)
            | _ -> None)

    let reasons = wounds |> List.map (fun (_, reason, _) -> reason)

    let stable =
        events
        |> List.exists (function
            | DeathSaveRolled(saved, tally) -> saved = who && tally.Successes >= 3
            | _ -> false)

    match lifeIn scene.Start who, lifeIn scene.Finish who with
    | Some Dead, _ -> []
    | Some Alive, Some Dead -> [ $"{name} is killed" ]
    | _, Some Dead -> [ $"{name} dies"; $"{name} does not move or breathe again" ]
    | Some Alive, Some Down -> [ $"{name} collapses, unconscious" ]
    | Some Down, Some Alive -> [ $"{name} comes round, awake again" ]
    | Some Down, _ when not wounds.IsEmpty -> [ $"{name}, already unconscious, is struck again and is closer to death" ]
    | Some Down, _ when stable -> [ $"{name} is out of danger, but still unconscious" ]
    | Some Alive, _ when not wounds.IsEmpty ->
        let _, _, hp = List.last wounds

        if wounds |> List.forall (fun (amount, _, _) -> amount = 0) then
            [ $"It does {name} no harm at all" ]
        elif reasons |> List.exists _.Contains("should have felled") then
            [ $"The blow should have felled {name}, but {name} is still up, badly hurt" ]
        elif hp.Current * 2 < hp.Max then
            [ $"{name} is badly hurt{woundNote reasons}" ]
        else
            [ $"{name} is hurt{woundNote reasons}" ]
    | _ -> []

/// What an act's events did, in words: those who fell or were hurt first, then everything else that is news.
let private consequences (scene: Scene) (events: Event list) =
    let name = name scene
    let gone = leavers events

    let touched =
        events
        |> List.choose (function
            | Damaged(who, _, _, _, _)
            | LifeChanged(who, _)
            | DeathSaveRolled(who, _) -> Some who
            | _ -> None)
        |> List.distinct

    let standing who = lifeIn scene.Finish who = Some Alive

    // The events that are told in words of their own, or are not news.
    let others =
        events
        |> List.filter (function
            | Damaged _
            | LifeChanged _
            | DeathSaveRolled _
            | ZoneChanged _
            | CombatantLeft _
            | AttitudeChanged _
            | FightBegan _
            | EdgeWon _
            | RoundBegan _ -> false
            | ConditionAdded _
            | ConditionRemoved _ -> false
            | ExhaustionSet _
            | LevelGained _ -> false
            | CharacterMoved(who, _) -> not (List.contains who gone)
            | _ -> true)

    [ yield! touched |> List.collect (fate scene events)
      for event in events do
          match event with
          | ConditionAdded(who, Prone, _) when standing who -> $"{name who} is knocked to the ground"
          | ConditionAdded(who, condition, _) when not (bodily condition) ->
              $"{name who} {fst (conditionWords condition)}"
          | ConditionRemoved(who, condition) when not (bodily condition) ->
              $"{name who} {snd (conditionWords condition)}"
          | AttitudeChanged(who, Hostile) -> $"{name who} turns on the party"
          | AttitudeChanged(who, _)
          | CombatantLeft(who, LeftHow.Yielded) ->
              $"{name who} gives up"
              $"{name who} stays there, but fights no more and is no longer a danger"
          | CombatantLeft(who, LeftHow.Fled) -> $"{name who} runs from the fight and is gone"
          | ExhaustionSet(who, _) -> $"{name who} is worn out"
          // What a clever act won (#398): it helps later blows, so none is told as struck now.
          | EdgeWon edge ->
              match edge.Kind with
              | EdgeKind.Open -> $"{name edge.On} is left open to the party's next blows"
              | EdgeKind.Hindered -> $"{name edge.On} is hampered, and will strike badly after this"
              | EdgeKind.Unbalanced -> $"{name edge.On} is thrown off, and the next blow from there will go badly"
              | EdgeKind.Hidden -> $"{name edge.On} is out of the foes' sight"
              | EdgeKind.Steeled -> $"{name edge.On} refuses to give up"
          | LevelGained(who, _, _) -> $"{name who} grows stronger"
          | _ -> ()
      yield! Slice.facts scene.Start scene.Finish others ]

/// Who got up before the act (`Mechanics.standUp`).
let private rising (scene: Scene) (events: Event list) =
    events
    |> List.tryHead
    |> Option.bind (function
        | ConditionRemoved(who, Prone) -> Some $"{name scene who} gets up from the ground"
        | _ -> None)
    |> Option.toList

/// A turn that was lost, or spent between life and death. `fell`: they were up as the round began.
let private lost (scene: Scene) (fell: bool) (act: RoundAct) =
    let who = name scene scene.Who
    let ofParty = isParty scene.Finish scene.Who

    act.Rolls
    |> List.collect (function
        | DeathSave _
        | Skipped(_, ("stable" | "dead" | "down")) when fell && ofParty ->
            [ $"{who} fell before their turn came, and does nothing in it" ]
        | DeathSave(_, _, tally) when tally <> DeathSaves.none && tally.Successes < 3 && not (DeathSaves.isDead tally) ->
            [ $"{who} lies unconscious but still breathing, between life and death" ]
        | Skipped(_, "stable") -> [ $"{who} is out of danger, but unconscious" ]
        | Skipped(_, "dead") when ofParty -> [ $"{who} is dead, and does not move or breathe" ]
        | Skipped(_, "down") -> [ $"{who} lies unconscious" ]
        | Skipped(_, "yielded") -> [ $"{who} has given up and takes no part" ]
        | Skipped(_, "the party yields") -> [ $"{who} stops fighting, for the party has given up" ]
        | Skipped(_, ("dead" | "gone" | "no order")) -> []
        | Skipped(_, "cannot act") -> [ $"{who} cannot act, and loses the turn" ]
        | Skipped(_, condition) -> [ $"{who} is {condition}, and loses the turn" ]
        | Refused(_, reason) ->
            // The order of someone who was down as the round began is no try (#115).
            Refusals.noTimeFor reason
            |> Option.map (fun spell -> $"{who} has no time for {spell} as well")
            |> Option.toList
        | _ -> [])

/// Whether an order is only a note that its actor is out cold, while they are up.
let private isSleep (scene: Scene) (order: PlannedAction) =
    match order.Kind with
    | Check _
    | Contest _
    | NoRoll _
    | Impossible _ -> Awake.isFalseOf scene.Start order.Actor order.Intent
    | _ -> false

/// One act in words: how it opens, its dice, and what it did. `alone`: nothing else was done on the turn.
let private act (scene: Scene) (fell: bool) (alone: bool) (act: RoundAct) =
    let words =
        match act.Order with
        | None -> lost scene fell act
        | Some order when isSleep scene order -> if alone then [ awake scene order.Actor ] else []
        | Some _ ->
            // A breath from far off is not breathed yet: the turn only comes nearer.
            let isUndone =
                act.Rolls
                |> List.exists (fun roll ->
                    roll.IsRefused || roll.IsSkipped || (isBreath act.Order && (roll.IsClosed || roll.IsUnrolled)))

            rising scene act.Events
            @ (if isUndone then [] else openingOf scene act.Order |> Option.toList)
            @ (act.Rolls
               |> List.mapi (fun index roll -> rolled scene act.Order (index = 0) alone roll)
               |> List.concat)

    words @ consequences scene act.Events

let private joined (words: string list) = words |> List.map sentence |> List.filter ((<>) "") |> String.concat " "

/// One turn as a line, with the world after it; an empty line when there is nothing to tell. `begun`: the world as the
/// round began.
let private turnLine (begun: World) (world: World) (turn: RoundTurn) =
    let fell = lifeIn begun turn.Who = Some Alive && lifeIn world turn.Who <> Some Alive
    let orders = turn.Acts |> List.filter _.Order.IsSome
    let strikes = turn.Acts |> List.exists (fun act -> act.Rolls |> List.exists _.IsAttacked)

    let words, finish =
        turn.Acts
        |> List.mapFold
            (fun world played ->
                let finish = Evolve.fold world played.Events

                let scene =
                    { Who = turn.Who
                      Start = world
                      Finish = finish
                      Strikes = strikes
                      Harms = isHarm played.Events }

                act scene fell (orders.Length = 1) played, finish)
            world

    joined (List.concat words), finish

/// How the fight starts, on round 1.
let private openingLine (before: World) (begun: World) (events: Event list) =
    if events |> List.exists _.IsFightBegan then
        let scene =
            { Who = CharacterId ""
              Start = before
              Finish = begun
              Strikes = false
              Harms = false }

        [ joined ("The fight begins" :: consequences scene events) ]
    else
        []

/// The party's leaving (#397): who gets away on their feet, who is carried, and whether any foe struck as they went.
let private leaving (scene: Scene) (ending: RoundAct) =
    if ending.Events |> List.exists _.IsPartyMoved then
        let names ids = ids |> List.map (name scene) |> Names.joinAnd

        let away, carried =
            scene.Finish.Party
            |> List.partition (fun id -> scene.Finish.Characters.TryFind id |> Option.exists Sheet.canAct)

        let verb = if away.Length = 1 then "gets" else "get"
        let carrying = if carried.IsEmpty then "" else $", carrying {names carried}"

        [ if not away.IsEmpty then
              $"{names away} {verb} away from the fight{carrying}"
          if not (ending.Rolls |> List.exists _.IsAttacked) then
              "No foe strikes at them as they go" ]
    else
        []

/// What came after the last turn: blows as the party leaves, who wavers, who breaks, and the end of a fight that the
/// party fled or yielded.
let private endingLine (world: World) (ending: RoundAct) =
    let scene =
        { Who = CharacterId ""
          Start = world
          Finish = Evolve.fold world ending.Events
          Strikes = false
          Harms = false }

    let broke =
        ending.Events
        |> List.choose (function
            | AttitudeChanged(who, _)
            | CombatantLeft(who, _) -> Some who
            | _ -> None)

    let words =
        ending.Rolls
        |> List.collect (function
            | Checked(who, SavingThrow _, _, _, _) when List.contains who broke -> []
            | Checked(who, SavingThrow _, _, _, _) -> [ $"{name scene who} wavers, but fights on" ]
            | Attacked _ as attack -> rolled scene None false false attack
            | Refused(who, _) -> [ $"{name scene who} takes no part in the fight" ]
            | _ -> [])

    // A won fight that code finishes (#401, `FoeAi.overcome`): no dice are shown for it.
    let finished =
        ending.Events
        |> List.exists (function
            | Damaged(_, _, _, reason, _) -> reason = FoeAi.lastBlows
            | _ -> false)

    [ joined (
          words
          @ [ if finished then
                  "The heroes' last blows end the fight" ]
          @ consequences scene ending.Events
          @ leaving scene ending
      ) ]

/// The round's beat, one line for each turn, in turn order, with the fight's start before them and the round's end after.
/// `before`: the world as the page began.
let lines (before: World) (outcome: RoundOutcome) =
    let begun = Evolve.fold before outcome.Opening
    let turns, finish = outcome.Turns |> List.mapFold (turnLine begun) begun

    openingLine before begun outcome.Opening @ turns @ endingLine finish outcome.Ending
    |> List.filter ((<>) "")

/// What one combatant did in the round: the line of their turn, if it has one.
let lineOf (before: World) (outcome: RoundOutcome) (who: CharacterId) =
    let begun = Evolve.fold before outcome.Opening
    let turns, _ = outcome.Turns |> List.mapFold (turnLine begun) begun

    List.zip outcome.Turns turns
    |> List.filter (fun (turn, line) -> turn.Who = who && line <> "")
    |> List.map snd

let private listed (lines: string list) = lines |> List.map (fun line -> "- " + line) |> String.concat "\n"

/// The Resolver's request on a round page: the beat is written, so the Resolver writes only what the dice do not cover.
let resolveUser (slice: string) (round: int) (lines: string list) =
    $"{slice}\nROUND {round} OF A FIGHT. What happened, in turn order:\n{listed lines}\n\nThis is the beat and it is the whole round, so write no Beat. The code has already applied all of it: write no Damage for anyone in the fight and no AwardXp, for the code awards the fight's XP when it is won. Ops are only for what the lines leave open: a condition from a won shove or grapple, a dropped or taken weapon, a foe who runs. The Summary tells the round's chief result and the Shot shows one moment of it, both true to the lines."

/// The Narrator's request on a round page (docs/design/round-pages.md section 2). `facts`: what the lines do not hold, from the
/// Resolver's ops and the fight's end.
let narrateUser (slice: string) (round: int) (lines: string list) (facts: string list) (worn: string) =
    let after = if facts.IsEmpty then "" else $"\n\nAND AFTER IT:\n{listed facts}"

    $"{slice}\nROUND {round} OF A FIGHT. What happened, in turn order:\n{listed lines}{after}\n\nTell it in this order and in your own words, never in the words of these lines. Each result above must be plain to the reader: who was hit and who was missed, what worked and what did not, what could not be done at all, who fell, died, gave up or ran. Nothing else happened: nobody else struck, was hurt or did anything that matters.{worn}"

/// The one call for a page that leaves a loss out: a sentence or two to follow it.
let missingUser (narration: string) (missing: string list) =
    $"THE PAGE SO FAR:\n{narration}\n\nIt does not say this, and the reader must know it:\n{listed missing}\n\nWrite one or two short sentences that follow the page's last sentence and say it plainly, in the same voice and tense. Write only those sentences."

/// The one call for a page that tells a blow nobody rolled: its sentence, told again. `did`: that person's own line.
let mendUser (narration: string) (sentence: string) (who: string) (did: string list) =
    let truth = if did.IsEmpty then [ $"{who} does nothing in this round." ] else did

    $"THE PAGE, which is finished and stays as it is:\n{narration}\n\nONE SENTENCE of it is wrong and is replaced:\n{listed [ sentence ]}\n\nIt is wrong because {who} struck no blow in this round. This is what {who} did, and it is all:\n{listed truth}\n\nDo not write the page again. Write one new sentence for that place, about as long as the old one, in the same voice and tense, which tells what {who} did. No weapon of {who}'s is swung, thrust or shot in it, not even at empty air, and nobody dodges or parries {who}. If the old sentence also tells of a wound, a fall, a death or somebody else's blow, the new one still tells it. Use your own words, never the words of the lines above, and no speech. Your whole answer is that one sentence, with one full stop."
