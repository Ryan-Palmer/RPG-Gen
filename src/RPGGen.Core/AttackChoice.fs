/// The attack question (#180, docs/design/attack-questions.md): after the exploration Interpreter, a party member's
/// attack is asked again as two choices from enums: whom (the people and creatures here, or NOBODY) and what with (the
/// attacker's own weapons, IMPROVISED or UNARMED). The Interpreter's own target enum has no "nobody". This module is the
/// pure half: what is offered, and how an answer becomes the attack. After a NOBODY, the blow question (#314,
/// docs/design/blow-at-thing.md) says whether the blow is meant for a thing, which is played, or for somebody. The calls
/// are in `SideQuestions.askAttack`.
module RPGGen.Core.AttackChoice

open System
open System.Text.RegularExpressions

/// The target answer for an attack at no one listed: scenery, a thing, the dark.
[<Literal>]
let Nobody = "NOBODY"

/// The weapon answer for fists, feet or a head-butt (an Unarmed Strike, SRD 5.2.1).
[<Literal>]
let Unarmed = "UNARMED"

/// The weapon answer for an object that is not a weapon: a stone, a chair, a bottle (SRD 5.2.1 "Improvised Weapons").
[<Literal>]
let Improvised = "IMPROVISED"

/// The people and creatures the question offers: everyone at the actor's place who is not dead or hidden, except the
/// actor, sorted by id. Companions stay in, so "Mira stabs Bram" can still be answered as asked and refused by code.
/// The cast question (#333) offers them too, and the actor.
let offeredTargets (world: World) (actor: Character) =
    world.Characters.Values
    |> Seq.filter (fun other ->
        other.Id <> actor.Id
        && other.Location = actor.Location
        && other.Life <> Dead
        && not (other.Tags.Contains "hidden"))
    |> Seq.sortBy (fun other -> Id.character other.Id)
    |> Seq.toList

/// The weapons the question offers: the actor's own held weapon items that are not destroyed, sorted by id.
let offeredWeapons (world: World) (actor: Character) =
    world.Items.Values
    |> Seq.filter (fun item ->
        item.Holder = HeldBy actor.Id && item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))
    |> Seq.sortBy (fun item -> Id.item item.Id)
    |> Seq.toList

/// The weapon a hero strikes with when nobody says which: one in hand, else one they carry. An animal bites, whatever it carries,
/// and a Monk's fists are better than a weapon that is not a Monk's (#582).
let weaponInHand (world: World) (actor: Character) =
    let isUsed (weapon: Item) =
        match weapon.Kind with
        | Weapon key when Sheet.martialArts world actor -> Srd.tryWeapon key |> Option.exists Sheet.monkWeapon
        | _ -> not (World.isAnimal actor)

    let weapons = offeredWeapons world actor |> List.filter isUsed

    weapons
    |> List.tryFind (fun weapon -> actor.Equipped.Contains weapon.Id)
    |> Option.orElse (List.tryHead weapons)

/// The question is asked for an attack by a party member who is in the world. Everything else is left as it is.
let asks (world: World) (action: PlannedAction) =
    action.Kind.IsAttack
    && List.contains action.Actor world.Party
    && world.Characters.ContainsKey action.Actor

/// A companion: a player character or a party member. The party never fights itself (`Mechanics.act`).
let private companion (world: World) (character: Character) =
    character.Kind = PlayerCharacter || List.contains character.Id world.Party

/// An attack on this target passes the exploration guards in `Mechanics.act`: here, alive, not the actor, not a
/// companion, and hostile or named in the intent. Somebody beaten or tied up must be meant by the player's own words
/// (`input`): the intent names whoever is here.
let private lawful (world: World) (input: string) (actor: Character) (intent: string) (target: Character) =
    target.Id <> actor.Id
    && not (RightTarget.isUnsaid world input intent target)
    && target.Location = actor.Location
    && target.Life <> Dead
    && not (companion world target)
    && (target.Attitude = Hostile || Cues.namesSomeone target.Name (Id.character target.Id) intent)

/// The refusal for an attack aimed at nobody here. It says no attack is made: a bare reason was once told as done
/// (`Mechanics.featureRefusal`, #119).
let nobodyReason (intent: string) = $"no attack is made: {Cues.nobodyMeant intent}"

/// Is this a reason of `nobodyReason`'s?
let isNobodyReason (reason: string) = reason.StartsWith "no attack is made"

/// The player's words say something of how or with what somebody strikes, so the weapon may be one that is put away.
let private saysHow =
    Regex(
        @"\b(stab|slash|slic|cut|thrust|pierc|skewer|impal|shoot|shot|loos|volley|arrow|bolt|throw|threw|hurl|toss|fling|draw|drew|pull|unsheath|switch|swap|blade|kni(fe|ves)|sword|dagger|bow|axe|hammer|mace|spear|staff|club|steel|weapon|other hand|off.?hand)\w*",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// A blow whose weapon nobody named is made with the one in the hero's hand, not with another that the model took from their pack:
/// the player may have put that one away on the Party page (#652).
let private withInHand (world: World) (input: string) (actor: Character) (action: PlannedAction) =
    match action.Kind with
    | Attack(target, Some taken) when not (actor.Equipped.Contains taken || saysHow.IsMatch input) ->
        let weapons = offeredWeapons world actor

        match weaponInHand world actor, weapons |> List.tryFind (fun weapon -> weapon.Id = taken) with
        | Some held, Some other when
            actor.Equipped.Contains held.Id && not (weapons |> List.exists (Cues.namesThing input))
            ->
            { action with
                Intent =
                    // The Interpreter's sentence tells of the other weapon, and the Narrator reads it.
                    match world.Characters.TryFind target with
                    | Some foe when Cues.namesThing action.Intent other ->
                        $"{actor.Name} attacks {foe.Name} with the {held.Name}."
                    | _ -> action.Intent
                Kind = Attack(target, Some held.Id) }
        | _ -> action
    | _ -> action

/// The weapon answer as the attack's weapon. A held weapon offered is used; UNARMED is none. IMPROVISED keeps the
/// Interpreter's item when the actor holds it and it is not a weapon (`Sheet.attackWith` improvises with it: 1d4, no
/// proficiency); otherwise it is none, an Unarmed Strike, because a stone picked up is no item (its numbers then differ
/// from the SRD's: 1 + Strength with proficiency, not 1d4 + Strength without). Any other answer keeps the Interpreter's.
let private weaponOf (world: World) (actor: Character) (asked: ItemId option) (answer: string) =
    if answer = Unarmed then
        None
    elif answer = Improvised then
        asked
        |> Option.filter (fun id ->
            world.Items.TryFind id
            |> Option.exists (fun item -> item.Holder = HeldBy actor.Id && not item.Kind.IsWeapon))
    else
        match offeredWeapons world actor |> List.tryFind (fun item -> Id.item item.Id = answer) with
        | Some item -> Some item.Id
        | None -> asked

/// The foe who gave up that this blow may be meant for (#588): the Interpreter aims at somebody whom the party has beaten
/// (`PaidFoes`) and who is no friend since, the attack question names them too or says NOBODY, and code would refuse the blow
/// because no words name them ("Hilde kills him anyway"). They are asked about by name (`yieldedWords`).
let yieldedTarget (world: World) (input: string) (action: PlannedAction) (answer: string) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(target, _), Some actor when asks world action && (answer = Nobody || answer = Id.character target) ->
        world.Characters.TryFind target
        |> Option.filter (fun other ->
            RightTarget.isSpent world other
            && not (lawful world input actor action.Intent other)
            && lawful world input actor (RightTarget.withName action other) other
            && not (RightTarget.givesName input other))
    | _ -> None

/// The answers of the question whether a blow is meant for that foe.
let yieldedWords = [ "YES"; "NO" ]

/// The blow is meant for them: YES holds the blow question's share in both orders. In doubt nobody is struck.
let isAtYielded (odds: Map<string, float> option list) = Odds.allAtLeast 0.8 yieldedWords "YES" odds

/// The blow with that foe's name in it, which `settle` and every later guard read.
let atYielded (action: PlannedAction) (foe: Character) =
    { action with
        Intent = RightTarget.withName action foe }

/// The answer applied to one action (`asks` must hold; any other action is returned as it is).
/// - A target offered: the attack is on them, unless code would refuse them (a companion, or someone not hostile and
///   not named) while the Interpreter's own target is lawful: then the Interpreter's stays. Code never turns a lawful
///   attack into a refused one on the question's word.
/// - The Interpreter's own target, whom only the player's words name (`RightTarget.givesName`), not its rewording of them: the attack is
///   on them, and the intent is given their name, which every later guard reads (#477). A name alone moves no attack to
///   somebody else: the words may name them for another reason, such as to protect them (#526).
/// - NOBODY: when the Interpreter's target is here and alive but code would refuse them (the attacker, a companion, or
///   someone not hostile and not named), the id enum forced it: the act is refused with a true reason (Impossible,
///   `nobodyReason`), and the blow question is asked next (`settleBlow`). Otherwise the Interpreter's target stays, and
///   code's guards decide (someone elsewhere or dead is refused; a lawful target is struck).
/// - Any other answer keeps the Interpreter's target.
/// The weapon answer is applied in every case that stays an attack (`weaponOf`).
let settle (world: World) (input: string) (action: PlannedAction) (target: string) (weapon: string) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(asked, held), Some actor when asks world action ->
        let attack targetId =
            { action with
                Kind = Attack(targetId, weaponOf world actor held weapon) }
            |> withInHand world input actor

        let isLawful = lawful world input actor action.Intent
        let interpreters = world.Characters.TryFind asked

        if target = Nobody then
            match interpreters with
            | Some other when other.Location = actor.Location && other.Life <> Dead && not (isLawful other) ->
                { action with
                    Kind = Impossible(nobodyReason action.Intent) }
            | _ -> attack asked
        else
            match offeredTargets world actor |> List.tryFind (fun other -> Id.character other.Id = target) with
            | Some chosen when isLawful chosen -> attack chosen.Id
            | Some _ when interpreters |> Option.exists isLawful -> attack asked
            | Some chosen when
                chosen.Id = asked
                && RightTarget.givesName input chosen
                && lawful world input actor (RightTarget.withName action chosen) chosen
                ->
                { attack chosen.Id with
                    Intent = RightTarget.withName action chosen }
            // The question offers only those here, so it picks the prisoner when the blow is at somebody who is away.
            | Some chosen when RightTarget.isUnsaid world input action.Intent chosen ->
                if chosen.Id = asked then
                    { action with
                        Kind = Impossible(nobodyReason action.Intent) }
                else
                    attack asked
            | Some chosen -> attack chosen.Id
            | None -> attack asked
    | _ -> action

/// A party member's attack at a creature that only the encounter budget made Indifferent (`calmed`, `Encounter.calmed`, #529)
/// is given its name, so that it lands as on a hostile one. Applied after the attack question: a NOBODY stays refused.
/// Any other action, and an attack that code would refuse for another reason, is returned as it is.
let atCalmed (calmed: Set<CharacterId>) (world: World) (action: PlannedAction) =
    // The player's words are not needed: nobody has beaten or tied up a calmed creature.
    let input = ""

    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(target, _), Some actor when asks world action && calmed.Contains target ->
        match world.Characters.TryFind target with
        | Some other when
            not (lawful world input actor action.Intent other)
            && lawful world input actor (RightTarget.withName action other) other
            ->
            { action with
                Intent = RightTarget.withName action other }
        | _ -> action
    // A spell at it, too: else the page's creature is looked for, and made a second time (`WhomBlow`).
    | Cast(spell, targets), Some actor when
        RightTarget.harms spell
        && List.contains actor.Id world.Party
        && not targets.IsEmpty
        && targets |> List.forall calmed.Contains
        ->
        targets
        |> List.choose world.Characters.TryFind
        |> List.filter (fun other ->
            not (lawful world input actor action.Intent other)
            && lawful world input actor (RightTarget.withName action other) other)
        |> List.fold
            (fun act other ->
                { act with
                    Intent = RightTarget.withName act other })
            action
    | _ -> action

/// The blow question's answers (#314): what a blow with no target in the list is meant for.
[<Literal>]
let AtThing = "THING"

[<Literal>]
let AtSomeone = "SOMEONE"

let blowWords = [ AtThing; AtSomeone ]

/// The share an answer must hold in every order to count. Fixed before any run (docs/design/blow-at-thing.md).
let blowThreshold = 0.8

/// The reason on a check that a blow at a thing became, so a reader can tell it from the Interpreter's own.
[<Literal>]
let ThingReason = "striking a thing"

/// A blow at a thing as a check: Dexterity with a ranged weapon, Strength with any other, at Easy, because an attack
/// roll would add the proficiency bonus that a check leaves out (chosen in #262). The target question and the roll check
/// follow, as for any check: a door keeps its DC, and an ordinary blow needs no roll.
let private atThing (world: World) (actor: Character) (action: PlannedAction) (weapon: ItemId option) =
    let ability = if (Sheet.attackWith world actor weapon).Ranged then Dexterity else Strength

    { action with
        Kind = Check(ThingReason, AbilityCheck ability, Easy, Normal, None) }

/// The blow question's odds applied after a NOBODY. `action` is the Interpreter's attack, `weapon` the attack question's
/// answer and `settled` what `settle` made of them.
/// - Refused: it stays refused when every order says SOMEONE, or when the odds could not be read. Otherwise the act is
///   played: a false refusal of an honest player costs more than a miss.
/// - The Interpreter's own target kept: played only when every order says THING, so doubt never takes an attack away.
let settleBlow
    (world: World)
    (action: PlannedAction)
    (weapon: string)
    (settled: PlannedAction)
    (odds: Map<string, float> option list)
    =
    let clear answer = Odds.allAtLeast blowThreshold blowWords answer odds
    let answered = Odds.sharesInEveryOrder blowWords odds |> Option.isSome

    let isPlayed = if settled.Kind.IsImpossible then answered && not (clear AtSomeone) else clear AtThing

    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(_, held), Some actor when isPlayed -> atThing world actor action (weaponOf world actor held weapon)
    | _ -> settled

// ---------- The fist question (#543, docs/design/fist-for-weapon.md) ----------
// Asked on two paths, and in doubt the attack stays as it is:
// - after the attack question answers UNARMED against a weapon that the Interpreter wrote and the hero holds: it can only give
//   that weapon back;
// - in a later round, of an order to strike with a thing (#558, docs/design/fight-lines.md): only when BODY is clear is the
//   attack question asked, and only when that says UNARMED too is the blow made with the body.

/// The fist question's answers: the words tell of a blow with the hero's own body, or leave open what it is made with.
[<Literal>]
let Body = "BODY"

[<Literal>]
let Open = "OPEN"

let fistWords = [ Body; Open ]

/// The share that an answer must hold in every order to change a blow. Fixed before any run.
let fistThreshold = 0.8

/// The higher share that takes a weapon out of a later round's order (#558, by the tuning lines: "hammer Nan" was 0.70).
let bodyThreshold = 0.9

/// The fist question says `answer`, by every order's odds. In doubt, and when an order has no odds, it does not.
let fistIs (answer: string) (odds: Map<string, float> option list) =
    Odds.allAtLeast (if answer = Body then bodyThreshold else fistThreshold) fistWords answer odds

/// One order of the question for the whole line leaves a blow with the body possible, so each hero is asked. It only saves
/// calls: the hero's own question decides.
let mayBeBody (odds: Map<string, float> option) = Odds.allAtLeast 0.5 fistWords Body [ odds ]

/// The hero whom "I" is in these words: the one who says their name ("I, Hilde"), or else the only one with an order whom the
/// words do not name. None when that is not clear.
let private speaker (world: World) (voice: string) (actions: PlannedAction list) =
    let actors =
        actions |> List.map _.Actor |> List.distinct |> List.filter (fun id -> List.contains id world.Party)

    let isNamedIn text id =
        world.Characters.TryFind id
        |> Option.exists (fun hero -> Cues.namesSomeone hero.Name (Id.character id) text)

    let introduced =
        actors
        |> List.filter (fun id -> Cues.introductions voice |> List.exists (fun words -> isNamedIn words id))

    match introduced, actors |> List.filter (isNamedIn voice >> not) with
    | [ hero ], _
    | [], [ hero ] -> Some hero
    | _ -> None

/// The acts that a question about a hero's own body may be asked of, of those `isAsked` picks. With an "I", only the speaker's:
/// the question takes "I" for the hero it asks about. Not a hero's with another blow, nor beside a Flurry, whose fists are its
/// own: the words do not say which blow the body makes. `voice`: the player's words outside quotes.
let private bodily isAsked (world: World) (voice: string) (actions: PlannedAction list) : PlannedAction list =
    let isBlow (action: PlannedAction) =
        match action.Kind with
        | Attack _
        | UseFeature(FeatureId "flurry-of-blows", _) -> true
        | _ -> false

    let speaks =
        if Cues.firstPerson.IsMatch voice then
            let speaker = speaker world voice actions
            fun actor -> Some actor = speaker
        else
            fun _ -> true

    actions
    |> List.filter (fun action ->
        let blows = actions |> List.filter (fun other -> other.Actor = action.Actor && isBlow other)

        isAsked action && speaks action.Actor && blows.Length = (if isBlow action then 1 else 0))

/// The orders of a later round to strike with a thing that the player's words may make with the body (#558).
let mayBeBare (world: World) =
    bodily
        (fun action ->
            match action.Kind with
            | Attack(_, Some _) -> asks world action
            | _ -> false)
        world

/// Words that take hold of somebody.
let private holds =
    Cues.wholeWords [ @"grappl\w+|wrestl\w+|pins?|pinning|restrain\w*|holds? (?:him|her|them|it)" ]

/// The contests that the player's words may make a plain blow (#613, docs/design/fight-lines.md): "I kick him in the shin"
/// is often read as Athletics against him, which does no harm. Not when the act takes hold of him
/// too, for a hold must not kill. Only against somebody hostile, for a blow at anybody else may be sport or a jest, and would start a fight. Not a threat, a trick or a theft, though a slap goes with it; not a held hero's,
/// who breaks free by it; and not one of two, which may not be the kick.
let mayBeKick (world: World) (voice: string) (actions: PlannedAction list) =
    let isOnly (action: PlannedAction) =
        (actions |> List.filter (fun other -> other.Actor = action.Actor && other.Kind.IsContest)).Length = 1

    bodily
        (fun action ->
            match action.Kind, world.Characters.TryFind action.Actor with
            | Contest((OfStrength | SkillCheck Acrobatics | AbilityCheck Dexterity), opponent, _), Some hero ->
                isOnly action
                && not (holds.IsMatch action.Intent)
                && List.contains hero.Id world.Party
                && not (List.contains opponent world.Party)
                && not (Sheet.held hero)
                && world.Characters.TryFind opponent
                   |> Option.exists (fun foe ->
                       foe.Life = Alive && foe.Attitude = Hostile && foe.Location = hero.Location)
            | _ -> false)
        world
        voice
        actions

/// The kick question's answers: a plain blow with the body, or any other act.
let kickWords = [ Body; "OTHER" ]

/// The share that makes a contest a plain blow, in every order. By the tuning lines: 51 of 62 blows are above it, and 1 of
/// 60 trips, shoves, holds and friendly touches.
let kickThreshold = 0.6

/// A plain blow, by every order's odds. In doubt, and when an order has no odds, the contest stands.
let isKick (odds: Map<string, float> option list) = Odds.allAtLeast kickThreshold kickWords Body odds

/// The weapon that an UNARMED answer would take from the Interpreter's attack: one the hero holds.
let weaponTaken (world: World) (action: PlannedAction) (answer: string) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(_, Some held), Some actor when answer = Unarmed ->
        offeredWeapons world actor |> List.tryFind (fun item -> item.Id = held)
    | _ -> None

// ---------- The strike question (#317, docs/design/ready-question.md) ----------
// Asked of a party member's attack outside a fight before the attack question: the Interpreter often writes an attack for a
// hero who only gets ready, or who does another deed. It can only take an attack away.

/// The strike question's answers: a blow now, or none.
[<Literal>]
let Strike = "STRIKE"

[<Literal>]
let NoStrike = "NOT"

let strikeWords = [ Strike; NoStrike ]

/// The share of NOT, in every order, that takes the attack away. Fixed before any run.
let noBlowThreshold = 0.9

/// No blow is struck, by every order's odds. In doubt, and when an order has no odds, the attack stays.
let noBlow (odds: Map<string, float> option list) = Odds.allAtLeast noBlowThreshold strikeWords NoStrike odds

/// The reason on what an attack with no blow became.
[<Literal>]
let NoBlowReason = "no blow is struck"

/// The strike question's odds applied to an attack: with no blow it needs no roll. The intent says so, because the
/// Interpreter's often says "to strike" and the Narrator reads it.
let settleStrike (action: PlannedAction) (odds: Map<string, float> option list) =
    if action.Kind.IsAttack && noBlow odds then
        { action with
            Intent = $"{action.Intent.TrimEnd().TrimEnd('.')} ({NoBlowReason})"
            Kind = NoRoll NoBlowReason }
    else
        action

/// The hero's own weapons, the one in hand first: the sort keeps the order of the rest.
let private ownFirst (world: World) (actor: Character) =
    offeredWeapons world actor |> List.sortBy (fun one -> not (actor.Equipped.Contains one.Id))

/// The hero's own weapon in place of one from a shop: for near or for far as that one is, if they have such, and first the one in hand.
let private inPlaceOf (world: World) (actor: Character) (snatched: Srd.WeaponData) =
    ownFirst world actor
    |> List.sortBy (fun own -> (Sheet.attackWith world actor (Some own.Id)).Ranged <> snatched.Ranged)
    |> List.tryHead
    |> Option.map _.Id

/// The weapon that these words name and a shop beside this hero sells. Its goods are no items until somebody buys them.
let private shopWeapon (world: World) (actor: Character) (words: string) =
    [ for keeper, shop in Map.toList world.Shops do
          if world.Characters.TryFind keeper |> Option.exists (fun one -> one.Location = actor.Location) then
              for name, count in Map.toList shop.Stock do
                  if
                      count > 0 && Regex.IsMatch(words, Cues.boundedPattern "A-Za-z0-9" name, RegexOptions.IgnoreCase)
                  then
                      yield!
                          Srd.weapons
                          |> List.filter (fun weapon -> weapon.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ]
    |> List.tryHead

/// A round's attack with a thing that its hero does not hold (#518, docs/design/wrong-weapon.md). The orders call picks
/// the weapon from every item in sight, and at times takes the foe's own, or a crate for "a heavy stone". Code settles
/// it from the order's words and what the hero holds:
/// - the thing is the hero's own weapon that they laid down here (#535): as it is, for the blow picks it up;
/// - the words name a weapon of the hero's own: that one (of several, the one in hand first);
/// - the thing is another of a weapon that the hero holds (the foe's Shortsword): the hero's own;
/// - the order's words name the thing, or the player's do and it is no companion's, and somebody else holds it: as it is,
///   and the rules refuse it;
/// - the order's words name a weapon that a shop here sells ("snatches a longsword from the cart", #607): no item yet, and
///   the shop keeps it, so the hero strikes with their own;
/// - else the blow is made with something that is no item of theirs (teeth, fists, a stone, a branch): an Unarmed
///   Strike, as `weaponOf` has it outside a fight.
/// An attack with a weapon that the hero has put away is made with the one in hand, when the player's words say nothing of it
/// (`withInHand`). Every other order, and an attack with a thing the hero holds, is returned as it is.
let ownWeapon (world: World) (input: string) (action: PlannedAction) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(target, None), Some actor when asks world action ->
        match shopWeapon world actor action.Intent with
        | Some snatched ->
            { action with
                Kind = Attack(target, inPlaceOf world actor snatched) }
        | None -> action
    | Attack(target, Some thing), Some actor when asks world action ->
        let item = world.Items.TryFind thing
        let isHolder one = item |> Option.exists (fun item -> item.Holder = HeldBy one)
        let isLaidDown = world.Lying.TryFind thing |> Option.exists (fun left -> left.Owner = actor.Id)

        // Told to slash with a longsword from the cart, Pip was given his own longbow (#607).
        let ofItsKind =
            shopWeapon world actor action.Intent
            |> Option.filter (fun _ -> not (item |> Option.exists (Cues.namesThing action.Intent)))
            |> Option.bind (fun snatched ->
                let isOfKind weapon = (Sheet.attackWith world actor (Some weapon)).Ranged = snatched.Ranged

                if isOfKind thing then None else inPlaceOf world actor snatched |> Option.filter isOfKind)

        if isHolder actor.Id && ofItsKind.IsSome then
            { action with
                Kind = Attack(target, ofItsKind) }
        elif isLaidDown then
            action
        elif isHolder actor.Id then
            withInHand world input actor action
        else
            let own = ownFirst world actor

            let named = own |> List.tryFind (Cues.namesThing action.Intent)
            let alike = own |> List.tryFind (fun one -> item |> Option.exists (fun item -> item.Kind = one.Kind))

            // The player's line tells of the others' blows too: "Bram swings his longsword while Mira punches the wolf".
            let isSomebodys =
                match item with
                | Some({ Holder = HeldBy holder } as item) ->
                    Cues.namesThing action.Intent item
                    || (not (List.contains holder world.Party) && Cues.namesThing input item)
                | _ -> false

            match named |> Option.orElse alike with
            | Some weapon ->
                { action with
                    Kind = Attack(target, Some weapon.Id) }
            | None when isSomebodys -> action
            | None ->
                { action with
                    Kind = Attack(target, shopWeapon world actor action.Intent |> Option.bind (inPlaceOf world actor)) }
    | _ -> action
