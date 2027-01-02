/// How each roll on a page was worked out (#666): the card on its badge. The numbers come from the rules' own named terms
/// (`Sheet`, `Checks`, `Harm`), worked out from the world before the page, and are held against what the log says was
/// rolled. A name is given only when it is sure: else the difference is "Other", or only the whole bonus is shown.
module RPGGen.Server.Workings

open RPGGen.Core

/// One line of the card: a number with its name, and for dice their sides and faces.
type PartView =
    { Name: string
      Value: int
      Sides: int option
      Faces: int list option }

type WorkingView =
    {
        /// What is added to the d20. Empty with a bonus to add: only the whole bonus is known.
        Bonus: PartView list
        /// The damage or healing: its dice and what is added to them. Their values add up to what was rolled.
        Amount: PartView list
        /// Why a number is not what the dice say, in plain words.
        Notes: string list
    }

/// What a page's rolls are read against.
type Context =
    {
        Before: World
        /// As the page ends: for who came into the story on it.
        After: World
        Events: Event list
        Actions: PlannedAction list
    }

/// A bonus that may have come within the page, and what it can come to.
type private Cause =
    { Called: string
      Least: int
      Most: int }

let private cause called least most =
    { Called = called
      Least = least
      Most = most }

/// A term whatever its value: an ability of nought is still what the roll is made with.
let private termOf (name: string) (value: int) : Sheet.Term = { Name = name; Value = value }

let private part (term: Sheet.Term) =
    { Name = term.Name
      Value = term.Value
      Sides = None
      Faces = None }

let private named (name: string) (value: int) = part (termOf name value)

/// The parts of a bonus that the log says was `logged`, from the terms the rules give now.
let private reconcile (causes: Cause list) (terms: Sheet.Term list) (logged: int) : PartView list =
    let parts = List.map part terms
    let difference = logged - Sheet.total terms

    // What is in the terms already is not what came on top of them.
    let candidates =
        causes |> List.filter (fun one -> not (terms |> List.exists (fun term -> term.Name = one.Called)))

    // With two that could have come, the difference may be both together: neither is sure.
    match difference, candidates with
    | 0, _ -> parts
    | _, [ one ] when difference >= one.Least && difference <= one.Most -> parts @ [ named one.Called difference ]
    // No die or rule here is worth more than this: the terms are then not what was rolled with.
    | _ when abs difference <= 4 -> parts @ [ named "Other" difference ]
    | _ -> []

/// As they were before the page; as the page ends for who was not there before.
let private find (context: Context) (id: CharacterId) =
    context.Before.Characters.TryFind id
    |> Option.orElseWith (fun () -> context.After.Characters.TryFind id)

/// Whether the spell was at work on them before the page or as it ends.
let private isUnder (context: Context) (spell: string) (id: CharacterId) =
    [ context.Before; context.After ]
    |> List.exists (fun world -> world.Characters.TryFind id |> Option.exists (Active.isUnder spell))

let private magicWeapon (context: Context) (who: CharacterId) =
    [ if isUnder context "magic-weapon" who then
          cause "Magic Weapon" 1 1 ]

/// What can have come to a check or save within the page.
let private checkCauses (context: Context) (who: CharacterId) (check: CheckKind) =
    let inspired =
        context.Events
        |> List.choose (function
            | FeatureEnded(one, Inspired(sides, _), "spent on a failed roll") when one = who -> Some sides
            | _ -> None)
        |> List.tryHead

    // Tactical Mind spends a Second Wind use, and heals nobody by it.
    let tactical =
        not check.IsSavingThrow
        && find context who
           |> Option.exists (fun character -> Sheet.hasFeature character Features.TacticalMind)
        && context.Events
           |> List.exists (function
               | ResourceSet(one, pool, _) -> one = who && pool = Features.Pools.secondWind
               | _ -> false)
        && not (
            context.Events
            |> List.exists (function
                | Healed(one, _, _) -> one = who
                | _ -> false)
        )

    [ if check.IsSavingThrow && isUnder context "bless" who then
          cause "Bless (1d4)" 1 4
      if not check.IsSavingThrow && isUnder context "guidance" who then
          cause "Guidance (1d4)" 1 4
      if check = SkillCheck Stealth && isUnder context "pass-without-trace" who then
          cause "Pass without Trace" 10 10
      match inspired with
      | Some sides -> cause $"Bardic Inspiration (1d{sides})" 1 sides
      | None -> ()
      if tactical then
          cause "Tactical Mind (1d10)" 1 10 ]

let private workingOf (bonus: PartView list) (amount: PartView list) (notes: string list) =
    match bonus, amount, notes with
    | [], [], [] -> None
    | _ ->
        Some
            { Bonus = bonus
              Amount = amount
              Notes = notes }

/// The note for a save that was lost although the total was enough: they could not move.
let private cannotSave (context: Context) (who: CharacterId) (check: CheckKind) (enough: bool) (success: bool) =
    [ if
          enough
          && not success
          && find context who |> Option.exists (fun character -> Checks.autoFail character check)
      then
          "They cannot move, so this fails whatever the die says." ]

/// The bonus of a check or save.
let private checkParts (context: Context) (who: CharacterId) (check: CheckKind) (roll: D20) =
    match find context who with
    | None -> []
    | Some character -> reconcile (checkCauses context who check) (Checks.rollTerms character check) roll.Modifier

/// A check or saving throw.
let check (context: Context) (who: CharacterId) (kind: CheckKind) (dc: int) (roll: D20) (success: bool) =
    workingOf (checkParts context who kind roll) [] (cannotSave context who kind (roll.Total >= dc) success)

/// Initiative, as its first roller made it: foes of one kind share the roll.
let initiative (context: Context) (who: CharacterId) (roll: D20) =
    workingOf (checkParts context who (AbilityCheck Dexterity) roll) [] [ "The highest total acts first." ]

/// A contest's actor. The page's actions say what they rolled; without that only the whole bonus is known.
let contest (context: Context) (who: CharacterId) (opponent: CharacterId) (roll: D20) (opposing: D20) =
    let parts =
        context.Actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | Contest(check, other, _) when action.Actor = who && other = opponent -> Some check
            | _ -> None)
        |> Option.map (fun check -> checkParts context who check roll)
        |> Option.defaultValue []

    let name = find context opponent |> Option.map _.Name |> Option.defaultValue (Id.character opponent)

    workingOf
        parts
        []
        [ $"{Strangers.heading name} rolled {opposing.Kept} on the die, {opposing.Total} in all. The higher total wins; a tie changes nothing." ]

let deathSave (context: Context) (who: CharacterId) (roll: D20) =
    let exhausted =
        find context who
        |> Option.map (fun character -> Sheet.term "Exhaustion" (Checks.exhaustionPenalty character))
        |> Option.defaultValue []

    workingOf
        (reconcile [] exhausted roll.Modifier)
        []
        [ "No ability is added. 10 or more is a success; a 20 on the die wakes them with 1 hit point; a 1 counts as two failures." ]

/// A line somebody attacked with: its terms and what harm it does.
type private Weapon =
    {
        Strike: Sheet.Strike
        /// The damage bonus that is the line's own, and no term's (a bare fist's 1).
        Own: int
    }

let private weaponOf (strike: Sheet.Strike) =
    { Strike = strike
      Own = strike.Line.Damage.Bonus - Sheet.total strike.Damage }

/// A spell that is cast with an attack roll, as the caster's line.
let private spellStrike (character: Character) (name: string) : Sheet.Strike option =
    Spells.spells
    |> List.tryPick (fun spell ->
        match spell.Effect with
        | Spells.SpellAttack attack when spell.Name = name -> Some attack
        | _ -> None)
    |> Option.bind (fun attack ->
        Option.map2
            (fun toHit (casting: Spells.ClassCasting) ->
                let bonus =
                    if attack.Damage.AddModifier then
                        [ termOf (string casting.Ability) (Sheet.modifier character casting.Ability) ]
                    else
                        []

                { Sheet.Strike.Line =
                    { Name = name
                      ToHit = Sheet.total toHit
                      Damage = attack.Damage.Dice |> Dice.plus (Sheet.total bonus)
                      DamageType = attack.Damage.Type
                      Ranged = not attack.Melee }
                  ToHit = toHit
                  Damage = bonus })
            (Sheet.spellAttackTerms character)
            (Sheet.casting character))

/// Every line of this name that they may have attacked with.
let private strikes (context: Context) (world: World) (attacker: Character) (name: string) : Sheet.Strike list =
    let isGuided =
        context.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | Cast(SpellId "true-strike", _) -> action.Actor = attacker.Id
            | _ -> false)

    // True Strike (#405): the spellcasting ability stands for the weapon's own, and is the one to name.
    let guide = if isGuided then Sheet.casting attacker |> Option.map _.Ability else None

    let wielder =
        match guide with
        | Some ability -> Sheet.guided ability attacker
        | None -> attacker

    let relabelled (terms: Sheet.Term list) =
        match guide with
        | Some ability ->
            terms
            |> List.map (fun term ->
                if term.Name = string Strength || term.Name = string Dexterity then
                    { term with Name = string ability }
                else
                    term)
        | None -> terms

    let held =
        [ for item in World.itemsHeldBy attacker.Id world do
              for thrown in [ false; true ] do
                  Sheet.strikeWith thrown world wielder (Some item.Id) |> Sheet.enchanted (Some item.Id) attacker ]

    let weapons =
        Sheet.strikeWith false world wielder None :: held
        |> List.map (fun strike ->
            { strike with
                ToHit = relabelled strike.ToHit
                Damage = relabelled strike.Damage })

    let own =
        if guide.IsSome then
            []
        else
            List.map Sheet.statStrike attacker.Attacks @ Option.toList (spellStrike attacker name)

    weapons @ own |> List.filter (fun strike -> strike.Line.Name = name)

/// The one line the attack was made with, when that is sure: the only one of its name, or the only one whose bonus is
/// the one that was rolled.
let private usedLine (context: Context) (attacker: CharacterId) (name: string) (roll: D20) =
    [ context.Before; context.After ]
    |> List.tryPick (fun world ->
        world.Characters.TryFind attacker
        |> Option.bind (fun character ->
            let lines =
                strikes context world character name
                |> List.distinctBy (fun strike -> strike.ToHit, strike.Damage, strike.Line.DamageType)

            let exact =
                lines
                |> List.filter (fun strike ->
                    Sheet.total strike.ToHit + Checks.exhaustionPenalty character = roll.Modifier)

            match exact, lines with
            | [ one ], _
            | [], [ one ] -> Some(character, weaponOf one)
            | _ -> None))

/// The dice of each size in turn as lines, named for what throws them.
let private diceParts (own: string) (dice: RolledDice list) =
    dice
    |> List.choose (fun group ->
        if group.Faces.IsEmpty then
            None
        else
            Some
                { Name = group.From |> Option.defaultValue own
                  Value = List.sum group.Faces
                  Sides = Some group.Sides
                  Faces = Some group.Faces })

/// A hit's dice and what is added to them. `dice`: as logged, a bare fist's with no faces too.
let private blowParts
    (context: Context)
    (attacker: CharacterId)
    (name: string)
    (used: (Character * Weapon) option)
    (dice: RolledDice list)
    =
    let added =
        dice
        |> List.collect (fun group ->
            match group.From, used with
            | None, Some(character, weapon) ->
                let raging =
                    [ context.Before; context.After ]
                    |> List.choose (fun world -> world.Characters.TryFind attacker)
                    |> List.tryFind Sheet.raging

                let causes =
                    magicWeapon context attacker
                    @ [ match raging with
                        | Some barbarian ->
                            let more = Sheet.rageDamage barbarian Strength
                            cause "Rage" more more
                        | None -> () ]

                let own = if weapon.Own = 0 then [] else [ named name weapon.Own ]

                match reconcile causes weapon.Strike.Damage (group.Modifier - weapon.Own) with
                | [] when group.Modifier <> weapon.Own || not weapon.Strike.Damage.IsEmpty ->
                    [ named "Damage bonus" group.Modifier ]
                | parts -> own @ parts
            | _ when group.Modifier = 0 -> []
            | None, None -> [ named "Damage bonus" group.Modifier ]
            | Some from, _ -> [ named $"{from} bonus" group.Modifier ])

    diceParts name dice @ added

let private hurtBy (context: Context) (target: CharacterId) (damageType: DamageType) (rolled: int) (dealt: int) =
    [ context.Before; context.After ]
    |> List.choose (fun world -> world.Characters.TryFind target)
    |> List.tryPick (fun character ->
        let sways = Harm.sways character damageType
        let who = Strangers.heading character.Name
        let kind = (string damageType).ToLowerInvariant()

        if dealt > rolled && sways.Doubled then
            Some $"{who} is hurt twice as much by {kind} damage."
        elif dealt = 0 && sways.Immune then
            Some $"{who} takes no harm from {kind} damage."
        elif dealt < rolled then
            sways.Halved |> List.tryHead |> Option.map (fun why -> $"{who} {why}, so it does half.")
        else
            None)

/// Why the harm done is not what was rolled, as far as it is known.
let private whyTaken
    (context: Context)
    (target: CharacterId)
    (isFirst: bool)
    (damageType: DamageType)
    (rolled: int)
    (dealt: int)
    =
    if dealt = rolled then
        []
    else
        // A Reaction is one a round, and so goes with the first hit.
        let reaction =
            context.Events
            |> List.tryPick (function
                | FeatureStarted(one, held) when one = target && isFirst && dealt < rolled ->
                    match held.Feature with
                    | HalvedBlow -> Some "Uncanny Dodge halved the damage."
                    | TurnedBlow -> Some "Deflect Attacks turned some of it aside."
                    | _ -> None
                | _ -> None)

        Option.toList reaction @ Option.toList (hurtBy context target damageType rolled dealt)

/// An attack roll, and a hit's damage. `dice`: as the log has them; none in an old story. `isFirst`: the page's first hit
/// on this target.
let attack
    (context: Context)
    (attacker: CharacterId)
    (target: CharacterId)
    (name: string)
    (roll: D20)
    (hit: bool)
    (critical: bool)
    (damage: int)
    (dice: RolledDice list option)
    (isFirst: bool)
    =
    let used = usedLine context attacker name roll

    let bonus =
        match used with
        | None -> []
        | Some(character, weapon) ->
            let causes =
                magicWeapon context attacker
                @ [ if isUnder context "bless" attacker then
                        cause "Bless (1d4)" 1 4 ]

            let terms = weapon.Strike.ToHit @ Sheet.term "Exhaustion" (Checks.exhaustionPenalty character)

            reconcile causes terms roll.Modifier

    let amount =
        match dice with
        | Some dice when hit -> blowParts context attacker name used dice
        | _ -> []

    let notes =
        [ if roll.Kept = 20 then
              "A 20 on the die always hits, and is a critical: its damage dice are doubled."
          elif roll.Kept = 1 then
              "A 1 on the die always misses."
          elif critical then
              "A hit from close by on a helpless target is a critical: its damage dice are doubled."
          match used with
          | Some(_, weapon) when not amount.IsEmpty ->
              let rolled = amount |> List.sumBy _.Value
              yield! whyTaken context target isFirst weapon.Strike.Line.DamageType (max 0 rolled) damage
          | _ -> () ]

    workingOf bonus amount notes

/// Damage that no attack roll stands for: a spell's darts, one roll against many, a hazard or a fall.
let harm (name: string) (dice: RolledDice list) =
    let added =
        dice
        |> List.collect (fun group ->
            if group.Modifier = 0 then
                []
            // Magic Missile's darts: one more for each.
            elif name = "Magic Missile" && group.Modifier = group.Faces.Length then
                [ named "1 more for each dart" group.Modifier ]
            else
                [ named "Other" group.Modifier ])

    workingOf [] (diceParts name dice @ added) []

/// Healing by dice, and what came back of it. `healer`'s action on the page says what the dice were.
let healing
    (context: Context)
    (healer: CharacterId)
    (patient: CharacterId)
    (regained: int)
    (dice: (int * int list * int) option)
    =
    let spell =
        context.Actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | Cast(SpellId key, targets) when action.Actor = healer && List.contains patient targets ->
                Spells.tryFind key
                |> Option.bind (fun spell ->
                    match spell.Effect with
                    | Spells.Healing(_, addModifier) -> Some(spell.Name, addModifier)
                    | _ -> None)
            | _ -> None)

    let character = find context healer

    let amount, notes =
        match dice with
        | None -> [], []
        | Some(sides, faces, modifier) ->
            // Second Wind is a d10 and the Fighter's level.
            let isSecondWind =
                spell.IsNone
                && healer = patient
                && sides = 10
                && faces.Length = 1
                && character
                   |> Option.exists (fun one -> one.Level = modifier && Sheet.hasFeature one Features.SecondWind)

            let source =
                match spell with
                | Some(name, _) -> name
                | None when isSecondWind -> "Second Wind"
                | None -> "Healing"

            let terms =
                match spell, character with
                | Some(_, true), Some caster ->
                    Sheet.casting caster
                    |> Option.map (fun casting ->
                        [ termOf (string casting.Ability) (Sheet.modifier caster casting.Ability) ])
                    |> Option.defaultValue []
                | None, Some fighter when isSecondWind -> [ termOf "Fighter level" fighter.Level ]
                | _ -> []

            let added =
                match reconcile [] terms modifier with
                | [] when modifier <> 0 -> [ named "Other" modifier ]
                | parts -> parts

            let total = List.sum faces + modifier

            diceParts
                source
                [ { Sides = sides
                    Faces = faces
                    Modifier = 0
                    From = None } ]
            @ added,
            [ if regained < total then
                  "Nobody goes past their full hit points." ]

    workingOf [] amount notes
