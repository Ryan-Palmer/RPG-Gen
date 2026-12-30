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

/// Features that show when they are used. The rest look like a step or a blow, and a Second Wind like any pause for breath.
let private showing =
    set [ "rage"; "bardic-inspiration"; "lay-on-hands"; "divine-spark"; "turn-undead"; "divine-sense" ]

/// The spells this hero knows whose effect code plays, but for one held already and those that land with a weapon's blow
/// (`CastChoice.smites`). What only the story tells of (`Narrated`) is too easily taken for an ordinary act. A spent slot hides none: Core refuses the cast and says why, and the act is not taken for another spell.
let private spells (hero: Character) =
    hero.Spells
    |> Option.defaultValue Set.empty
    |> Set.toList
    |> List.choose Spells.tryFind
    |> List.filter (fun spell ->
        not spell.Effect.IsOnHit
        && not spell.Effect.IsNarrated
        && not (hero.Concentration |> Option.exists (fun held -> held.Spell = spell.Key)))

/// The showing features this hero can use now: one with no use left, or a rage already on (or in Heavy armour), would be
/// refused, and the honest roll lost.
let private features (world: World) (hero: Character) =
    let hasUse (entry: Features.Usable) =
        Features.poolName entry.Feature
        |> Option.forall (fun pool -> hero.Resources.TryFind pool |> Option.exists (fun uses -> uses.Current > 0))

    let canRage () =
        not (Sheet.raging hero)
        && Sheet.bodyArmor world hero |> Option.forall (fun armor -> armor.Category <> Srd.ArmorCategory.Heavy)

    Features.usable
    |> List.filter (fun entry ->
        showing.Contains entry.Key
        && Features.canUse hero.Class hero.Level entry
        && hasUse entry
        && (entry.Key <> "rage" || canRage ()))

let private heals power =
    match power with
    | Spell spell -> spell.Effect.IsHealing
    | Feature entry -> List.contains entry.Key [ "lay-on-hands"; "divine-spark" ]

let private harms power =
    match power with
    | Spell spell -> Spells.harms spell
    | Feature entry -> entry.Key = "divine-spark"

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
/// - Medicine: one that heals and that something is left to pay for, since a refused cast would lose the check;
/// - in a fight, any other check and an act with no roll: a feature that does no harm and heals nobody (a song, a fury).
///   Outside a fight such acts are most of play.
/// Empty for anything else, a hero who only stands on guard or has fallen included; when the words name a spell or a feature; and when
/// another act of the hero is one already, since the turn has one such act (`actions`: all the acts, as they are now).
let offered (world: World) (input: string) (actions: PlannedAction list) (action: PlannedAction) =
    let isSpent =
        actions
        |> List.exists (fun other -> other.Actor = action.Actor && (other.Kind.IsCast || other.Kind.IsUseFeature))

    match world.Characters.TryFind action.Actor with
    | Some hero when
        List.contains hero.Id world.Party
        && hero.Hp.Current > 0
        && not isSpent
        && not (isNamed input actions action)
        ->
        let powers = (spells hero |> List.map Spell) @ (features world hero |> List.map Feature)
        let isFight = world.Combat.IsSome

        let fits =
            match action.Kind with
            | Attack(_, weapon) when not (namesWeapon world input weapon) -> harms
            | Impossible _ -> fun _ -> true
            | Check(_, SkillCheck Medicine, _, _, _) ->
                fun power ->
                    heals power
                    && match power with
                       | Spell spell -> CastChoice.hasPay hero spell
                       | Feature _ -> true
            | Check(_, (SkillCheck _ | AbilityCheck _), _, _, _)
            | NoRoll _ when isFight -> fun power -> power.IsFeature && not (heals power || harms power)
            | _ -> fun _ -> false

        powers |> List.filter fits |> List.sortBy keyOf
    | _ -> []

/// The act as this power, used on these people. It stays as it was for the doubts of `CastChoice.settle`; and for a feature
/// that needs another creature and has not exactly one, helps somebody who is no friend, or inspires somebody who is inspired
/// already or hears nothing. Healing goes only to those who lack hit points (Lay on Hands to the Poisoned too): with nobody
/// like that among `targets`, the act stays.
let settle
    (world: World)
    (story: string)
    (input: string)
    (power: Power)
    (targets: CharacterId list)
    (action: PlannedAction)
    =
    let isHurt id =
        world.Characters.TryFind id
        |> Option.exists (fun person ->
            person.Hp.Current < person.Hp.Max
            || (keyOf power = "lay-on-hands" && person.Conditions.ContainsKey Poisoned))

    let targets = if heals power && not (harms power) then targets |> List.filter isHurt else targets

    match power with
    | Spell spell -> CastChoice.settle world story input spell targets action
    | Feature entry ->
        let hero = world.Characters[action.Actor]

        let used target =
            let aimed =
                target |> Option.map (fun id -> $" on {world.Characters[id].Name}") |> Option.defaultValue ""

            { action with
                Intent = $"{hero.Name} uses {entry.Name}{aimed}: {action.Intent}"
                Kind = UseFeature(FeatureId entry.Key, target) }

        let isFriend id =
            List.contains id world.Party
            || world.Characters.TryFind id |> Option.exists (fun person -> person.Attitude = Friendly)

        // A Divine Spark heals a friend and harms a foe.
        let isWasted id =
            match entry.Key with
            | "bardic-inspiration" ->
                let friend = world.Characters[id]
                Active.has (Inspired(0, hero.Id)) friend || friend.Conditions.ContainsKey Unconscious
            | "divine-spark" -> isFriend id && not (isHurt id)
            | _ -> false

        match entry.Aim, targets with
        | Features.Self, _ -> used None
        | _, [ target ] when isWasted target -> action
        | Features.Another, [ target ] when target <> action.Actor && (entry.Key = "divine-spark" || isFriend target) ->
            used (Some target)
        | Features.Anyone, [ target ] when isFriend target -> used (Some target)
        | _ -> action
