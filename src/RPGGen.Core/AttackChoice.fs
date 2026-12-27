/// The attack question (#180, docs/design/attack-questions.md): after the exploration Interpreter, a party member's
/// attack is asked again as two choices from enums: whom (the people and creatures here, or NOBODY) and what with (the
/// attacker's own weapons, IMPROVISED or UNARMED). The Interpreter's own target enum has no "nobody". This module is the
/// pure half: what is offered, and how an answer becomes the attack. After a NOBODY, the blow question (#314,
/// docs/design/blow-at-thing.md) says whether the blow is meant for a thing, which is played, or for somebody. The calls
/// are in `SideQuestions.askAttack`.
module RPGGen.Core.AttackChoice

open System.Text.RegularExpressions
open FsToolkit.ErrorHandling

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

/// The question is asked for an attack by a party member who is in the world. Everything else is left as it is.
let asks (world: World) (action: PlannedAction) =
    action.Kind.IsAttack
    && List.contains action.Actor world.Party
    && world.Characters.ContainsKey action.Actor

/// A companion: a player character or a party member. The party never fights itself (`Mechanics.act`).
let private companion (world: World) (character: Character) =
    character.Kind = PlayerCharacter || List.contains character.Id world.Party

/// An attack on this target passes the exploration guards in `Mechanics.act`: here, alive, not the actor, not a
/// companion, and hostile or named in the intent.
let private lawful (world: World) (actor: Character) (intent: string) (target: Character) =
    target.Id <> actor.Id
    && target.Location = actor.Location
    && target.Life <> Dead
    && not (companion world target)
    && (target.Attitude = Hostile || Cues.namesSomeone target.Name (Id.character target.Id) intent)

/// The refusal for an attack aimed at nobody here. It says no attack is made: a bare reason was once told as done
/// (`Mechanics.featureRefusal`, #119).
let nobodyReason (intent: string) = $"no attack is made: nobody here is its target ({intent})"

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

/// A word of a name as it is, for many and for one: "Guard" and "Guards", "Watchers" and "Watcher" (#478). "Boss" is one already.
let private oneOrMany (word: string) =
    [ word
      word + "s"
      if word.EndsWith 's' && not (word.EndsWith "ss") then
          word[.. word.Length - 2] ]

/// Do the player's own words give this person's name (#477): the whole name in any case ("kaelen"), or one of its identifying
/// words written as the name writes it ("Tam" for Old Tam), for one or many ("the Watcher" for Watchers in the Dark, #478)?
/// Stricter than `Cues.namesSomeone`: "the boy" does not name Lost Boy, whom "defends the boy" would otherwise have
/// struck, nor "the nearest gull" the gang called The Gulls.
let private givesName (input: string) (target: Character) =
    let inWords options (words: string) = Regex.IsMatch(input, Cues.boundedPattern "A-Za-z0-9" words, options)
    let whole = Regex.Replace(target.Name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase)

    inWords RegexOptions.IgnoreCase whole
    || Cues.namingWords target.Name |> List.collect oneOrMany |> List.exists (inWords RegexOptions.None)

/// The act's words with this person's name, which every later guard reads.
let private withName (action: PlannedAction) (other: Character) =
    $"{action.Intent.TrimEnd().TrimEnd('.')} (at {other.Name})"

/// The answer applied to one action (`asks` must hold; any other action is returned as it is).
/// - A target offered: the attack is on them, unless code would refuse them (a companion, or someone not hostile and
///   not named) while the Interpreter's own target is lawful: then the Interpreter's stays. Code never turns a lawful
///   attack into a refused one on the question's word.
/// - The Interpreter's own target, whom only the player's words name (`givesName`), not its rewording of them: the attack is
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

        let isLawful = lawful world actor action.Intent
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
                chosen.Id = asked && givesName input chosen && lawful world actor (withName action chosen) chosen
                ->
                { attack chosen.Id with
                    Intent = withName action chosen }
            | Some chosen -> attack chosen.Id
            | None -> attack asked
    | _ -> action

// ---------- The described question (#478, docs/design/described-targets.md) ----------
// Asked where code would refuse the attack question's answer: somebody here who is not hostile, and whom neither the player
// nor the Interpreter names. The player may only describe them ("the nearest dockworker").

/// The one whom this settled attack would be refused for, though they may be who the player describes: here, alive, no
/// companion, not hostile and not named.
let described (world: World) (settled: PlannedAction) =
    match settled.Kind, world.Characters.TryFind settled.Actor with
    | Attack(target, _), Some actor when asks world settled ->
        world.Characters.TryFind target
        |> Option.filter (fun other ->
            not (lawful world actor settled.Intent other) && lawful world actor (withName settled other) other)
    | _ -> None

/// Everybody here who is no companion: whom the described question lists. It answers with a number of one figure
/// (`AnswerWords`), so a longer list is not asked about.
let describedPeople (world: World) (hero: Character) =
    let people = offeredTargets world hero |> List.filter (companion world >> not)
    if people.Length > 9 then [] else people

/// The answer for a blow at nobody listed, and the one for words that fit two of them alike.
[<Literal>]
let NoneOfThem = "NONE"

[<Literal>]
let Unclear = "UNCLEAR"

/// The answers for people in this order: a number for each, then the two others.
let describedWords (people: Character list) =
    (people |> List.mapi (fun index _ -> string (index + 1))) @ [ NoneOfThem; Unclear ]

/// The share of one person, in every order, that lets the blow through. Fixed before any run.
let describedThreshold = 0.9

/// This person's share in one order's odds, whose numbers stand for `people`; None without odds.
let describedShare (people: Character list) (who: CharacterId) (odds: Map<string, float> option) =
    option {
        let! index = people |> List.tryFindIndex (fun one -> one.Id = who)
        let! orders = Odds.sharesInEveryOrder (describedWords people) [ odds ]
        return orders.Head(string (index + 1))
    }

/// The player means this person, by every order's share. In doubt, and when an order has no odds, the blow is refused as before.
let isDescribed (shares: float option list) =
    not shares.IsEmpty
    && shares |> List.forall (Option.exists (fun share -> share >= describedThreshold))

/// The described question's shares applied: the attack is given the person's name, as when the player's line has it (#477).
let settleDescribed (settled: PlannedAction) (who: Character) (shares: float option list) =
    if isDescribed shares then
        { settled with
            Intent = withName settled who }
    else
        settled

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

/// A round's attack with a thing that its hero does not hold (#518, docs/design/wrong-weapon.md). The orders call picks
/// the weapon from every item in sight, and at times takes the foe's own, or a crate for "a heavy stone". Code settles
/// it from the order's words and what the hero holds:
/// - the words name a weapon of the hero's own: that one (of several, the one in hand first);
/// - the thing is another of a weapon that the hero holds (the foe's Shortsword): the hero's own;
/// - the order's words name the thing, or the player's do and it is no companion's, and somebody else holds it: as it is,
///   and the rules refuse it;
/// - else the blow is made with something that is no item of theirs (teeth, fists, a stone, a branch): an Unarmed
///   Strike, as `weaponOf` has it outside a fight.
/// Every other order, and an attack with a thing the hero holds, is returned as it is.
let ownWeapon (world: World) (input: string) (action: PlannedAction) =
    match action.Kind, world.Characters.TryFind action.Actor with
    | Attack(target, Some thing), Some actor when asks world action ->
        let item = world.Items.TryFind thing
        let isHolder one = item |> Option.exists (fun item -> item.Holder = HeldBy one)

        if isHolder actor.Id then
            action
        else
            // The one in hand first: the sort keeps the order of the rest.
            let own = offeredWeapons world actor |> List.sortBy (fun one -> not (actor.Equipped.Contains one.Id))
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
                    Kind = Attack(target, None) }
    | _ -> action
