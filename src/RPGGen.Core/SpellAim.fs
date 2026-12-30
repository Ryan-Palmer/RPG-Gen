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

let private ofTheMind = set [ Charmed; Frightened; Incapacitated; Paralyzed; Unconscious ]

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

let private self =
    Cues.wholeWords [ "herself"; "himself"; "themself"; "themselves"; "itself"; "myself" ]

/// The words of a cast that say nothing of whom it is for.
let private ofCasting =
    set [ "a"; "the"; "and"; "cast"; "casts"; "casting"; "uses"; "spell"; "heal"; "heals"; "healing" ]

let private named (person: Character) (intent: string) = Cues.namesSomeone person.Name (Id.character person.Id) intent

/// Whom healing is for when the answer names nobody: the one the act names, the caster ("on herself"), or, when the act names
/// nobody at all, the one who is hurt. In doubt nobody.
let private inNeed (world: World) (actor: Character) (intent: string) (spell: Spells.SpellData) =
    let count =
        match spell.Targets with
        | Spells.Creatures count -> count
        | _ -> System.Int32.MaxValue

    let isHere (person: Character) = person.Location = actor.Location && person.Life <> Dead

    let others =
        world.Characters.Values
        |> Seq.filter (fun person -> person.Id <> actor.Id && named person intent)
        |> List.ofSeq

    let hurt =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun person -> isHere person && person.Hp.Current < person.Hp.Max)

    let isPlain = (Cues.words intent - Cues.words actor.Name - Cues.words spell.Name - ofCasting).IsEmpty

    match others with
    | _ :: _ when List.forall isHere others && others.Length <= count -> others |> List.map _.Id
    | _ :: _ -> []
    | [] when self.IsMatch intent -> [ actor.Id ]
    | [] when isPlain && hurt.Length <= count -> hurt |> List.map _.Id
    | [] -> []

/// The foes the caster can see here.
let private foes (world: World) (actor: Character) =
    world.Characters.Values
    |> Seq.filter (fun person ->
        person.Kind = NonPlayer
        && person.Location = actor.Location
        && person.Life = Alive
        && person.Attitude = Hostile
        && not (person.Tags.Contains "hidden"))
    |> Seq.map _.Id
    |> List.ofSeq

let private nothingToAimAt: Result<CharacterId list, string> =
    Error "it needs somebody or something to aim at"

/// Whom the spell is cast on, of those the answer names, or why it is not cast.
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

    match spell.Effect with
    // It goes with a blow, which has its own guards.
    | Spells.OnHit _ -> Ok targets
    | Spells.Narrated when spell.Targets = Spells.SelfOnly -> Ok []
    | Spells.Narrated when onThings.Contains spell.Key ->
        found targets |> List.filter (fun person -> person.Location = actor.Location) |> List.map _.Id |> Ok
    | Spells.Narrated when spell.Key = "mage-armor" ->
        let wearer = found targets |> List.tryHead |> Option.defaultValue actor

        // SRD 5.2.1: "a willing creature who isn't wearing armor".
        if (Sheet.bodyArmor world wearer).IsSome then
            Error $"{wearer.Name} wears armour, and it does nothing over armour"
        else
            Ok targets
    | Spells.Narrated when curses.Contains spell.Key ->
        let others = targets |> List.filter ((<>) actor.Id)

        match found others |> List.tryFind ally with
        | Some companion -> Error $"{actor.Name} will not turn a spell on {companion.Name}, a companion"
        | None ->
            found others
            |> List.tryFind (fun person ->
                person.Attitude <> Hostile && person.Life <> Dead && not (named person intent))
            |> function
                | Some person -> Error $"there is no such foe here ({person.Name} is not hostile)"
                | None when others.IsEmpty && not targets.IsEmpty ->
                    match foes world actor with
                    | [ one ] -> Ok [ one ]
                    | _ -> nothingToAimAt
                | None -> Ok others
    | Spells.Healing _ when targets.IsEmpty -> Ok(inNeed world actor intent spell)
    | _ ->
        // The caster is where the spell comes from, not whom it is for. Not when the words turn it on them.
        let isSource = harms && List.contains actor.Id targets && not (self.IsMatch intent)

        let others = if isSource then targets |> List.filter ((<>) actor.Id) else targets

        let aimed =
            match others, foes world actor with
            | [], [ one ] when isSource -> [ one ]
            | [], many when isSource && not (onOne spell) -> many
            | _ -> others

        if isSource && aimed.IsEmpty && spell.Range <> Spells.Self then
            nothingToAimAt
        elif aimed.IsEmpty && needsCreature spell then
            Error $"{spell.Name} needs a creature here to work on"
        // Healing for two is refused: whom to leave out is the player's to say.
        elif harms && onOne spell then
            Ok(List.truncate 1 aimed)
        else
            Ok aimed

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
        act.Actor = (targets |> List.tryHead |> Option.defaultValue cast.Actor)
    | Cast(SpellId "pass-without-trace", _), Some(SkillCheck Stealth) -> true
    | _ -> false

/// The page's acts, a boon before the first roll that it is cast for: "Bram climbs while Cass casts Guidance on him" may come
/// as the climb first. Not past another act of the caster's own.
let boonsFirst (world: World) (actions: PlannedAction list) =
    let place (acts: PlannedAction list) (act: PlannedAction) =
        match acts |> List.tryFindIndex (helps act) with
        | Some at when
            List.contains act.Actor world.Party
            && acts |> List.skip at |> List.forall (fun other -> other.Actor <> act.Actor)
            ->
            List.insertAt at act acts
        | _ -> acts @ [ act ]

    actions |> List.fold place []
