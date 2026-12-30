/// Whom a spell lands on (docs/design/magic-read.md). The Interpreter gives ids from a list, and gives too many, the caster,
/// a bystander for a spell on a thing, or nobody. What is refused here costs no slot.
module RPGGen.Core.SpellAim

/// Told spells that work on a thing or a place: a person in the answer is only who stands there.
let private onThings =
    set
        [ "light"
          "dancing-lights"
          "mage-hand"
          "mending"
          "minor-illusion"
          "prestidigitation"
          "thaumaturgy"
          "druidcraft"
          "elementalism"
          "fog-cloud"
          "goodberry" ]

/// Curses that the caster lays on a foe. They only change numbers, so `Spells.harms` does not know them.
let private curses = set [ "hex"; "hunters-mark" ]

let private ofTheMind = set [ Blinded; Charmed; Frightened; Incapacitated; Paralyzed; Unconscious ]

/// Works on a creature alone: with nobody to work on it does nothing. Fire burns a crate, and a web fills a passage.
let private needsCreature (spell: Spells.SpellData) =
    match spell.Effect with
    | Spells.ForcedSave { Damage = Some damage } -> damage.Type = Psychic
    | Spells.ForcedSave save -> save.OnFail |> List.exists ofTheMind.Contains
    | _ -> false

/// Never more than one creature, from any slot.
let private onOne (spell: Spells.SpellData) =
    match spell.Targets, spell.Effect with
    | _, Spells.SpellAttack attack -> attack.Rays = 1 && spell.Scaling <> Spells.ExtraRay
    | Spells.Creatures 1, (Spells.ForcedSave _ | Spells.Healing _) -> spell.Scaling <> Spells.ExtraTarget
    | _ -> false

/// "on herself", "heals himself": the caster, not "the man who cut himself".
let private onSelf =
    Cues.wholeWords [ @"(?:on|upon|to|heals?|mends?|cures?)\s+(?:herself|himself|themself|themselves|itself|myself)" ]

/// The words of a cast that say nothing of whom it is for.
let private ofCasting =
    set
        [ "a"
          "an"
          "the"
          "and"
          "cast"
          "casts"
          "casting"
          "uses"
          "spell"
          "heal"
          "heals"
          "healing"
          "on"
          "party"
          "everyone"
          "all" ]

let private named (person: Character) (intent: string) = Cues.namesSomeone person.Name (Id.character person.Id) intent

/// The act says that the spell is cast, and nothing of whom it is for.
let private isPlain (actor: Character) (intent: string) (spell: Spells.SpellData) =
    (Cues.words intent - Cues.words actor.Name - Cues.words spell.Name - ofCasting).IsEmpty

/// Whom healing is for when the answer names nobody: the caster ("on herself"), or, when the act says nothing of whom it is
/// for, those who are hurt, if the spell reaches them all. In doubt nobody, and the slot is kept.
let private inNeed (world: World) (actor: Character) (intent: string) (spell: Spells.SpellData) =
    let count =
        match spell.Targets with
        | Spells.Creatures count -> count
        | _ -> System.Int32.MaxValue

    let isHurt (person: Character) =
        person.Location = actor.Location && person.Life <> Dead && person.Hp.Current < person.Hp.Max

    let hurt = world.Party |> List.choose world.Characters.TryFind |> List.filter isHurt

    // "on Bram", with a name that is his alone.
    let isOn (person: Character) =
        Set.difference
            (Cues.namingWords person.Name |> List.ofSeq |> List.map _.ToLowerInvariant() |> Set.ofList)
            (Cues.words actor.Name)
        |> Set.exists (fun word -> (Cues.wholeWords [ $@"(?:on|upon|heals)\s+{word}(?!['’])" ]).IsMatch intent)

    let others = hurt |> List.filter (fun person -> person.Id <> actor.Id && isOn person)

    if onSelf.IsMatch intent then
        if isHurt actor then [ actor.Id ] else []
    elif others.Length = 1 && count = 1 then
        others |> List.map _.Id
    elif isPlain actor intent spell && hurt.Length <= count then
        hurt |> List.map _.Id
    else
        []

/// The foes the caster can see here.
let private foes (world: World) (actor: Character) =
    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Kind = NonPlayer
        && person.Location = actor.Location
        && person.Life = Alive
        && person.Attitude = Hostile
        && not (person.Tags.Contains "hidden"))
    |> List.ofSeq

/// The words of a spell that is thrown at whoever threatens the party.
let private atFoes = Cues.wholeWords [ "them"; "foes?"; "enem(?:y|ies)"; "attackers?" ]

/// The foes that a spell is for when the answer names none: those the act names, or all here when it speaks of the foes or says
/// nothing of whom it is for. "Hold Person on the merchant" is not for the wolf.
let private meant (world: World) (actor: Character) (intent: string) (spell: Spells.SpellData) =
    let here = foes world actor

    match here |> List.filter (fun foe -> named foe intent) with
    | [] when atFoes.IsMatch intent || isPlain actor intent spell -> here
    | some -> some
    |> List.map _.Id

let private nothingToAimAt: Result<CharacterId list, string> =
    Error "it needs somebody or something to aim at"

/// Told spells that take no notice of whom the answer names: the beast spoken with, the friends who walk unheard.
let private forWhoever = set [ "speak-with-animals"; "pass-without-trace" ]

/// Boons that lie on one creature.
let private onOneFriend = set [ "guidance"; "shield-of-faith"; "barkskin"; "mage-armor" ]

/// The one a boon is for: a friend listed beside the caster, unless the words turn it on the caster.
let private boonFor (actor: CharacterId) (intent: string) (targets: CharacterId list) =
    match targets |> List.filter ((<>) actor) with
    | [] -> targets
    | _ when onSelf.IsMatch intent && List.contains actor targets -> [ actor ]
    | others -> others

/// Whom the spell is cast on, of those the answer names, or why it is not cast. Only clear words change the answer.
let aim
    (world: World)
    (actor: Character)
    (ally: Character -> bool)
    (intent: string)
    (spell: Spells.SpellData)
    (targets: CharacterId list)
    : Result<CharacterId list, string> =
    let found = List.choose world.Characters.TryFind
    let harms = Spells.harms spell
    let others = targets |> List.filter ((<>) actor.Id)

    match spell.Effect with
    // It goes with a blow, which has its own guards.
    | Spells.OnHit _ -> Ok targets
    | Spells.Narrated when spell.Targets = Spells.SelfOnly ->
        // "Misty Step to send Bram over the wall" is refused (`CastSpell`). Past the guard is where the caster goes.
        if not (forWhoever.Contains spell.Key) && found others |> List.exists ally then
            Ok targets
        else
            Ok []
    | Spells.Narrated when onThings.Contains spell.Key ->
        found targets |> List.filter (fun person -> person.Location = actor.Location) |> List.map _.Id |> Ok
    | Spells.Narrated when onOneFriend.Contains spell.Key ->
        let aimed = boonFor actor.Id intent targets
        let wearer = found aimed |> List.tryHead |> Option.defaultValue actor

        // SRD 5.2.1 Mage Armor: "a willing creature who isn't wearing armor".
        if spell.Key = "mage-armor" && (Sheet.bodyArmor world wearer).IsSome then
            Error $"{wearer.Name} wears armour, and it does nothing over armour"
        else
            Ok aimed
    | Spells.Narrated when curses.Contains spell.Key ->
        match found others |> List.tryFind ally with
        | Some companion -> Error $"{actor.Name} will not turn a spell on {companion.Name}, a companion"
        | None ->
            found others
            |> List.tryFind (fun person ->
                person.Attitude <> Hostile && person.Life <> Dead && not (named person intent))
            |> function
                | Some person -> Error $"there is no such foe here ({person.Name} is not hostile)"
                | None when others.IsEmpty ->
                    match meant world actor intent spell with
                    | [ one ] -> Ok [ one ]
                    | _ -> nothingToAimAt
                | None -> Ok others
    | Spells.Healing _ when targets.IsEmpty -> Ok(inNeed world actor intent spell)
    | _ when not harms -> Ok targets
    // The caster is where the spell comes from, not whom it is for.
    | _ when others.IsEmpty && not targets.IsEmpty ->
        match meant world actor intent spell with
        | [ one ] -> Ok [ one ]
        | _ :: _ as many when not (onOne spell) -> Ok many
        // A burst with no foe near clears a way.
        | [] when spell.Range = Spells.Self && (foes world actor).IsEmpty && not (needsCreature spell) -> Ok []
        | _ -> nothingToAimAt
    | _ when others.IsEmpty ->
        if needsCreature spell then Error $"{spell.Name} needs a creature here to work on" else Ok []
    | _ when onOne spell && others.Length > 1 ->
        let struck = foes world actor |> List.filter (fun foe -> List.contains foe.Id others)

        // The foe, not the one it is cast to save. With no foe among them it is refused: whom to leave out is the player's to say.
        struck
        |> List.tryFind (fun foe -> named foe intent)
        |> Option.orElse (List.tryHead struck)
        |> Option.map (fun foe -> [ foe.Id ])
        |> Option.defaultValue others
        |> Ok
    | _ -> Ok others

/// Charm Person angers nobody, so it is no blow that starts a fight.
let angers (spell: Spells.SpellData) =
    match spell.Effect with
    | Spells.ForcedSave { Damage = None; OnFail = [ Charmed ] } -> false
    | _ -> Spells.harms spell

/// Whether this cast helps the roll of this act: Guidance the checks of the one it is on, Pass without Trace who sneaks.
let private helps (cast: PlannedAction) (act: PlannedAction) =
    let skill =
        match act.Kind with
        | Check(_, kind, _, _, _)
        | Contest(kind, _, _) -> Some kind
        | _ -> None

    match cast.Kind, skill with
    | Cast(SpellId "guidance", targets), Some _ ->
        act.Actor = (boonFor cast.Actor cast.Intent targets |> List.tryHead |> Option.defaultValue cast.Actor)
    | Cast(SpellId "pass-without-trace", _), Some(SkillCheck Stealth) -> true
    | _ -> false

/// The page's acts, a boon before the first roll that it is cast for: "Bram climbs while Cass casts Guidance on him" may come
/// as the climb first. Not past another act of the caster's own,
/// but before their own roll that it is for.
let boonsFirst (world: World) (actions: PlannedAction list) =
    let place (acts: PlannedAction list) (act: PlannedAction) =
        match acts |> List.tryFindIndex (helps act) with
        | Some at when
            List.contains act.Actor world.Party
            && acts |> List.skip at |> List.forall (fun other -> other.Actor <> act.Actor || helps act other)
            ->
            List.insertAt at act acts
        | _ -> acts @ [ act ]

    actions |> List.fold place []
