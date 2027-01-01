/// A spell or a class feature that the player tells by its look and not by its name (#588): "Fenn throws a bolt of fire at
/// Dirk", "Lisk strikes up a marching song to put heart into Torva". The Interpreter is offered spells and features only when
/// the words name them, so such an act comes back as a blow with the staff, a check or a refusal. Which acts the power
/// question is asked about, which powers it offers, and what its answer makes of the act. The call is in
/// `SideQuestions.askPowers`. A wrong answer costs a slot and an honest act, so any doubt leaves the act as it was.
module RPGGen.Core.PlainPowers

type Power =
    | Spell of Spells.SpellData
    | Feature of Features.Usable

/// The answer for an act that is none of the hero's powers.
[<Literal>]
let NoPower = "NONE"

let keyOf power =
    match power with
    | Spell spell -> spell.Key
    | Feature entry -> entry.Key

/// The features that are asked about. A Rage was one, and "Lisk drums to fire Torva up" then spent Torva's; a Divine Spark
/// burns or heals by whom it is aimed at, not by what was meant; the rest look like a step, a blow or a shout.
let private showing = set [ "bardic-inspiration"; "lay-on-hands" ]

/// The spells this hero knows whose effect code plays, but for one held already and those that land with a weapon's blow
/// (`CastChoice.smites`). What only the story tells of is too easily taken for an ordinary act: only one that `isNamed`.
let private spellsOf (isNamed: Spells.SpellData -> bool) (hero: Character) =
    hero.Spells
    |> Option.defaultValue Set.empty
    |> Set.toList
    |> List.choose Spells.tryFind
    |> List.filter (fun spell ->
        not spell.Effect.IsOnHit
        && (not spell.Effect.IsNarrated || Spells.played.Contains spell.Key || isNamed spell)
        && not (hero.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)))

let private spells = spellsOf (fun _ -> false)

let private isSpent (actions: PlannedAction list) (actor: CharacterId) =
    actions
    |> List.exists (fun other -> other.Actor = actor && (other.Kind.IsCast || other.Kind.IsUseFeature))

/// The spells of this act's hero, for an act that only magic could do (`Mundane.needsMagic`): then it is one of them, or refused. A
/// cantrip that the story tells costs nothing; any other told spell only when the player's words name it. None when another act of
/// the hero (`actions`) is a power already.
let ofMagic (world: World) (input: string) (actions: PlannedAction list) (action: PlannedAction) =
    let named = Spellcasting.namedSpells (Cues.outsideQuotes input)

    match world.Characters.TryFind action.Actor with
    | Some hero when List.contains hero.Id world.Party && not (isSpent actions hero.Id) ->
        hero
        |> spellsOf (fun spell -> spell.Level = 0 || named.Contains spell.Key)
        |> List.map Spell
        |> List.sortBy keyOf
    | _ -> []

let private features (hero: Character) =
    Features.usable
    |> List.filter (fun entry -> showing.Contains entry.Key && Features.canUse hero.Class hero.Level entry)

let private heals power =
    match power with
    | Spell spell -> spell.Effect.IsHealing
    | Feature entry -> entry.Key = "lay-on-hands"

let private harms power =
    match power with
    | Spell spell -> Spells.harms spell
    | Feature _ -> false

/// The player's words name the weapon of this attack, or a part of its name ("staff" for a Quarterstaff).
let private namesWeapon (world: World) (input: string) (weapon: ItemId option) =
    weapon
    |> Option.bind world.Items.TryFind
    |> Option.exists (fun item ->
        item.Kind.IsWeapon
        && Cues.words input
           |> Set.exists (fun word ->
               word.Length > 2 && Cues.words item.Name |> Set.exists (fun own -> own = word || own.EndsWith word)))

/// The player's words name a spell or a feature for this act: then the Interpreter was offered it by name, and the cast
/// question and Core's refusals have the say. When other heroes act too, only a name that the act's own words hold as well
/// counts. A name in the act's words alone is the Interpreter's rewording ("to inspire her companion"), and names nothing; nor does a plain word (
/// "darts of light", `Spellcasting.plainWordSpells`).
let private isNamed (input: string) (actions: PlannedAction list) (action: PlannedAction) =
    let isAlone = actions |> List.forall (fun other -> other.Actor = action.Actor)

    let named (inText: string -> Set<string>) =
        let byPlayer = inText input
        not (if isAlone then byPlayer else Set.intersect byPlayer (inText action.Intent)).IsEmpty

    let spells (text: string) = Spellcasting.namedSpells (Cues.outsideQuotes text) - Spellcasting.plainWordSpells

    named spells || named ClassFeatures.namedFeatures

/// The powers that this act of a party member could be, sorted by key:
/// - an attack: one that harms, unless the words name its weapon;
/// - a refusal: any (Core then judges whether it can be done, and says why not);
/// - Medicine: one that heals;
/// - in a fight, any other check: Bardic Inspiration. Not an act with no roll, which is most often talk.
/// Empty for anything else, a hero who only stands on guard or has fallen included; when the words name a spell or a feature; and when
/// another act of the hero is one already, since the turn has one such act (`actions`: all the acts, as they are now).
let offered (world: World) (input: string) (actions: PlannedAction list) (action: PlannedAction) =
    match world.Characters.TryFind action.Actor with
    | Some hero when
        List.contains hero.Id world.Party
        && hero.Hp.Current > 0
        && not (isSpent actions hero.Id)
        && not (isNamed input actions action)
        ->
        let powers = (spells hero |> List.map Spell) @ (features hero |> List.map Feature)
        let isFight = world.Combat.IsSome

        let fits =
            match action.Kind with
            | Attack(_, weapon) when not (namesWeapon world input weapon) -> harms
            | Impossible _ -> fun _ -> true
            | Check(_, SkillCheck Medicine, _, _, _) -> heals
            | Check(_, (SkillCheck _ | AbilityCheck _), _, _, _) when isFight ->
                fun power -> power.IsFeature && not (heals power)
            | _ -> fun _ -> false

        powers |> List.filter fits |> List.sortBy keyOf
    | _ -> []

/// The act as this power, used on these people: healing only on those who lack hit points, a feature only on one friend. It
/// stays as it was for the doubts of `CastChoice.settle`, and when Core would refuse the power (`Mechanics.isUsable`: too many
/// people, nothing left to pay with, inspired already): the honest roll or blow is worth more. Only an act that the
/// Interpreter refused becomes such a power all the same, and Core then says why not.
let settle
    (world: World)
    (story: string)
    (input: string)
    (power: Power)
    (targets: CharacterId list)
    (action: PlannedAction)
    =
    // Nobody burns themself beside the foe: "hurls fire at Dirk" came back with the wizard as well.
    let targets =
        match targets |> List.filter ((<>) action.Actor) with
        | others when harms power && not others.IsEmpty -> others
        | _ -> targets

    let people = targets |> List.choose world.Characters.TryFind
    let hurt = people |> List.filter (fun person -> person.Hp.Current < person.Hp.Max)

    let isFriend (person: Character) = List.contains person.Id world.Party || person.Attitude = Friendly

    let made =
        match power, (if heals power then hurt else people) with
        | Spell spell, people -> CastChoice.settle world story input spell (people |> List.map _.Id) action
        | Feature entry, [ friend ] when isFriend friend ->
            { action with
                Intent = $"{world.Characters[action.Actor].Name} uses {entry.Name} on {friend.Name}: {action.Intent}"
                Kind = UseFeature(FeatureId entry.Key, Some friend.Id) }
        | Feature _, _ -> action

    if action.Kind.IsImpossible || Mechanics.isUsable world made then made else action

/// The check that the power was read from stays beside it: Bardic Inspiration is a Bonus Action, and the song may still sway
/// a foe. Without it code would give the hero last round's blow again, which nobody ordered.
let keepsCheck (action: PlannedAction) (made: PlannedAction) =
    match action.Kind, made.Kind with
    | Check(_, check, _, _, _), UseFeature _ -> check <> SkillCheck Medicine
    | _ -> false
