/// A hero's magical attack that the player tells in plain words (docs/design/blast-again.md): "Sunniva blasts it again", from a hero who has
/// an attack cantrip. The power question (`PlainPowers`) sees the Interpreter's wording of the act, which may have added a sickle, and not what
/// the hero did before. So after its no, one closed question asks the player's own words, and code says which cantrip: the last one used.
/// A cantrip costs nothing, so no slot can go by it.
module RPGGen.Core.PlainBlasts

let words = [ "YES"; "NO" ]

/// The share of YES, in every order, that makes the act magic. Set on the seen lines: the honest ones stay under 0.15 and the magic ones over
/// 0.5, and a wrong one costs no slot.
let private magicThreshold = 0.5

/// The share that one cantrip must hold in every order to be taken before the one last used. Fixed before any run.
let private whichThreshold = 0.8

/// What the heroes did on the pages before this one.
type Before =
    {
        /// Each hero's last blow or harmful spell.
        Blows: Map<CharacterId, PlannedAction>
        /// Each hero's last attack cantrip.
        Cantrips: Map<CharacterId, string>
    }

    static member None =
        { Blows = Map.empty
          Cantrips = Map.empty }

/// A cantrip that attacks by itself: not one that lands with a weapon's blow.
let private isBlast (spell: Spells.SpellData) = spell.Level = 0 && Spells.harms spell && not spell.Effect.IsOnHit

let private spellOf (action: PlannedAction) =
    match action.Kind with
    | Cast(SpellId key, _) -> Spells.tryFind key
    | _ -> None

let before (pages: Page list) : Before =
    let acts = pages |> List.collect _.Actions

    let isBlow (action: PlannedAction) = action.Kind.IsAttack || spellOf action |> Option.exists Spells.harms

    { Blows = acts |> List.filter isBlow |> List.map (fun action -> action.Actor, action) |> Map.ofList
      Cantrips =
        acts
        |> List.choose (fun action ->
            spellOf action |> Option.filter isBlast |> Option.map (fun spell -> action.Actor, spell.Key))
        |> Map.ofList }

/// The attack cantrips that this hero knows, the one last used first.
let cantrips (before: Before) (hero: Character) =
    hero.Spells
    |> Option.defaultValue Set.empty
    |> Set.toList
    |> List.choose Spells.tryFind
    |> List.filter isBlast
    |> List.sortBy (fun spell -> before.Cantrips.TryFind hero.Id <> Some spell.Key, spell.Key)

/// What the hero did last, for the question: a spell by its name, or a blow with a weapon.
let lastTold (world: World) (before: Before) (hero: Character) =
    let at (target: CharacterId) =
        world.Characters.TryFind target
        |> Option.map (fun one -> $" at {one.Name}")
        |> Option.defaultValue ""

    before.Blows.TryFind hero.Id
    |> Option.map (fun action ->
        match action.Kind, spellOf action with
        | Cast(_, targets), Some spell ->
            let aimed = targets |> List.tryExactlyOne |> Option.map at |> Option.defaultValue ""
            $"cast the spell {spell.Name}{aimed}"
        | Attack(target, weapon), _ ->
            let weapon =
                weapon
                |> Option.bind world.Items.TryFind
                |> Option.map (fun item -> $" with the {item.Name}")
                |> Option.defaultValue ""

            $"struck{at target}{weapon}"
        | _ -> "struck")

/// The words tell of magic, by every order's odds. In doubt, and when an order has no odds, they do not.
let isMagic (odds: Map<string, float> option list) = Odds.allAtLeast magicThreshold words "YES" odds

/// The answers of the question what a refused act wants by its magic: a blow at one thing or creature, or another deed ("raises the dead").
let aimWords = [ "THING"; "OTHER" ]

/// It is a blow, by every order's odds.
let isBlow (odds: Map<string, float> option list) = Odds.allAtLeast magicThreshold aimWords "THING" odds

/// The answer words of the question which cantrip it is, one letter for each, and the word for "the words do not say".
let choices (offered: Spells.SpellData list) =
    List.zip (List.truncate offered.Length [ "A"; "B"; "C"; "D"; "E"; "F"; "G"; "H" ]) offered

/// The cantrip that the words tell by its look, in every order; else the first, which is the one last used.
let chosen (offered: Spells.SpellData list) (odds: Map<string, float> option list) =
    let lettered = choices offered

    Odds.verdict whichThreshold ((lettered |> List.map fst) @ [ AttackChoice.Open ]) odds
    |> Option.bind (fun word -> lettered |> List.tryFind (fst >> (=) word))
    |> Option.map snd
    |> Option.defaultValue offered.Head

/// The one foe here whom a refused act of a fight is for: the one it names, or the only one there is.
let private meantFoe (world: World) (action: PlannedAction) =
    let foes = World.present world |> List.filter (fun one -> one.Attitude = Hostile && one.Life = Alive)

    foes
    |> List.filter (fun foe -> Cues.namesSomeone foe.Name (Id.character foe.Id) action.Intent)
    |> List.tryExactlyOne
    |> Option.orElse (List.tryExactlyOne foes)

/// Asked about, after the power question's no: a blow, and in a fight an act that the Interpreter refused and that is for one foe.
let mayBe (world: World) (action: PlannedAction) =
    action.Kind.IsAttack
    || (action.Kind.IsImpossible && world.Combat.IsSome && (meantFoe world action).IsSome)

/// The act as this cantrip: on the one a blow was aimed at, or the foe whom a refused act of a fight is for, with every doubt of
/// `PlainPowers.settle`; an act that only magic could do (`Mundane.needsMagic`), on a thing.
let settle (world: World) (story: string) (input: string) (spell: Spells.SpellData) (action: PlannedAction) =
    let hero = world.Characters[action.Actor].Name

    let target =
        match action.Kind with
        | Attack(target, _) -> Some target
        | _ when world.Combat.IsSome -> meantFoe world action |> Option.map _.Id
        | _ -> None

    match target with
    | Some target ->
        // The Interpreter's wording may have a weapon in it, or a name that the player did not write.
        let plain =
            { action with
                Intent = $"{hero} attacks by magic" }

        match PlainPowers.settle world story input (PlainPowers.Spell spell) [ target ] plain with
        | made when made = plain -> action
        | made -> made
    | None -> PlainPowers.settle world story input (PlainPowers.Spell spell) [] action
