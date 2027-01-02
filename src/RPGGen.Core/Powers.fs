/// What a hero can do, in plain words for the reader (#595): their spells, slots, features and uses left, and what a
/// new level brought. The words are Core's own data (`Spells.told`, `Features.told`, `Ask.effectText`).
module RPGGen.Core.Powers

/// Uses left of a pool.
type Uses = { Left: int; Of: int }

type Power =
    { Name: string
      Told: string
      Uses: Uses option
      Back: string option } // when its uses come back

/// The spells of one level, and the slots of that level. A warlock's slots, all of one level, stand with the features.
type SpellLevel =
    { Title: string
      Slots: Power option
      Spells: Power list }

type Sheet =
    { Spells: SpellLevel list
      Features: Power list }

let private power name told =
    { Name = name
      Told = told
      Uses = None
      Back = None }

let private counted (pool: Resource) (power: Power) =
    { power with
        Uses = Some { Left = pool.Current; Of = pool.Max }
        Back = Some(Ask.comeBack pool.Recharge) }

let private spellLine (level: int) (spell: Spells.SpellData) =
    match Spells.told.TryFind spell.Key with
    | Some told when Spells.rituals.Contains spell.Key -> $"{told} Outside a fight it takes ten minutes and no slot."
    | Some told -> told
    | None ->
        let text = Ask.effectText (CastSpell.effectAt level spell)

        // "It is a ranged spell attack: ..." stands under the spell's name.
        if text.StartsWith "It is " then
            string (System.Char.ToUpperInvariant text[6]) + text.Substring 7
        else
            text

/// Said of what stands beside another act in a round of a fight.
let private bonusTold = "A bonus action: in a fight it leaves room for another act in the same round."

let private withBonus (isBonus: bool) (told: string) = if isBonus then $"{told} {bonusTold}" else told

/// Every way that this hero may use the feature is a Bonus Action: of Channel Divinity only some are.
let private isBonusFeature (character: Character) (feature: Features.Feature) =
    let ways =
        Features.usable
        |> List.filter (fun entry -> entry.Feature = feature && Features.canUse character.Class character.Level entry)

    not ways.IsEmpty && ways |> List.forall _.Timing.IsBonusAction

/// What a page did to the spells that lie on somebody, a line for each: a boon made ready for what comes next
/// (`Spellcasting.readied`), and one that is over, since nothing else says so. In a fight only what is over: a minute is ten rounds there.
/// `world`: for the names.
let lasting (world: World) (page: Page) : string list =
    let named (caster: CharacterId) (key: string) =
        match Spells.tryFind key, world.Characters.TryFind caster with
        | Some spell, Some caster -> Some(spell, $"{caster.Name}'s {spell.Name}")
        | _ -> None

    /// The spell that began (true) or ended, by whom.
    let change event =
        match event with
        | FeatureStarted(_, { Feature = Spelled(key, caster) })
        | ConcentrationStarted(caster, { Spell = key }) -> Some((caster, key), true)
        | FeatureEnded(_, Spelled(key, caster), _)
        | ConcentrationEnded(caster, key, _) -> Some((caster, key), false)
        | _ -> None

    page.Events
    |> List.choose change
    |> List.groupBy fst
    |> List.choose (fun ((caster, key), changes) ->
        let isOn = changes |> List.last |> snd

        named caster key
        |> Option.bind (fun (spell, name) ->
            if not isOn then
                Some $"{name} is over."
            elif page.Round.IsNone && spell.Duration = Spells.For(Spells.Minutes 1) && Spells.isBoon spell then
                Some $"{name} will hold for ten minutes, or through a fight that begins in them."
            else
                None))

let private known (character: Character) =
    character.Spells
    |> Option.defaultValue Set.empty
    |> Spells.castable
    |> Set.toList
    |> List.choose Spells.tryFind

/// Each pool of slots: its name in the resources, its spell level and what is left.
let private slots (character: Character) =
    [ for KeyValue(name, pool) in character.Resources do
          if name = Spellcasting.pactPool then
              name, Spellcasting.pactSlotLevel character.Level, pool
          elif Spellcasting.isSlotPool name then
              name, int (name.Substring(name.LastIndexOf '-' + 1)), pool ]

let private features (character: Character) =
    Ask.powersOf character
    |> List.map (fun (feature, name, told) ->
        let told = withBonus (isBonusFeature character feature) told

        match Features.poolName feature |> Option.bind character.Resources.TryFind with
        | Some pool when not (Features.unplayed feature) -> power name told |> counted pool
        | _ -> power name told)

let sheet (character: Character) : Sheet =
    let slots = slots character
    let spells = known character

    let own, pact = slots |> List.partition (fun (name, _, _) -> name <> Spellcasting.pactPool)

    let levels =
        (spells |> List.map _.Level) @ (own |> List.map (fun (_, level, _) -> level))
        |> List.distinct
        |> List.sort

    { Spells =
        [ for level in levels do
              { Title = if level = 0 then "Cantrips" else $"{Ask.ordinal level} level"
                Slots =
                  own
                  |> List.tryFind (fun (_, slotLevel, _) -> slotLevel = level)
                  |> Option.map (fun (_, _, pool) -> power "slots" "" |> counted pool)
                Spells =
                  spells
                  |> List.filter (fun spell -> spell.Level = level)
                  |> List.sortBy _.Name
                  |> List.map (fun spell ->
                      let isBonus = isBonusCast (Cast(SpellId spell.Key, []))
                      power spell.Name (spellLine character.Level spell |> withBonus isBonus)) } ]
      Features =
        [ yield! features character
          for _, level, pool in pact do
              power "Pact Slots" $"Each casts one spell, as strong as the {Ask.ordinal level} level."
              |> counted pool
          // An animal has no class and no rests of its own to tell of.
          if character.Class.IsSome then
              { power "Hit Dice" $"Each heals 1d{character.HitDie} and the Constitution modifier on a short rest." with
                  Uses =
                      Some
                          { Left = character.HitDice.Current
                            Of = character.HitDice.Max }
                  Back = Some(Ask.comeBack OnLongRest) } ] }

let private learned (before: Character) (after: Character) =
    let had = before.Spells |> Option.defaultValue Set.empty

    known after
    |> List.filter (fun spell -> not (had.Contains spell.Key))
    |> List.sortBy (fun spell -> spell.Level, spell.Name)
    |> List.map _.Name

/// The scores raised between two states.
let private raised (before: Character) (after: Character) =
    (after.Improved |> Option.defaultValue [])
    |> List.skip (before.Improved |> Option.defaultValue []).Length

/// What new levels brought, for the storyteller: a raised score and new spells, with no numbers.
let growth (before: Character) (after: Character) : string list =
    let better ability =
        match ability with
        | Strength -> "stronger of arm"
        | Dexterity -> "quicker and surer of hand"
        | Constitution -> "tougher"
        | Intelligence -> "sharper of mind"
        | Wisdom -> "wiser and more watchful"
        | Charisma -> "a stronger presence"

    [ yield! raised before after |> List.distinct |> List.map better
      match learned before after with
      | [] -> ()
      | [ spell ] -> $"now knows the spell {spell}"
      | spells -> $"now knows the spells {Names.joinAnd spells}" ]

/// Somebody took up a class as they joined the party (#582): their stat block is gone for good, so the page says what they
/// fight as now. `name`: what the players call them.
let tookUp (name: string) (before: Character option) (after: Character) : string option =
    match before |> Option.bind _.Class, after.Class |> Option.bind Srd.tryClass with
    | None, Some taken when after.Joined.IsSome ->
        Some $"{name} fights as a {taken.Name.ToLowerInvariant()} of level {after.Level} now."
    | _ -> None

/// What the levels gained between two states of a hero brought, in a line for the page; None when none was gained.
let brought (before: Character) (after: Character) : string option =
    let points = raised before after

    if after.Level <= before.Level && points.IsEmpty then
        None
    else
        let key = after.Class |> Option.defaultValue ""

        let fresh =
            Features.gained
            |> List.filter (fun (owner, from, feature) ->
                owner = key && from > before.Level && from <= after.Level && not (Features.unplayed feature))
            |> List.map (fun (_, _, feature) -> fst (Features.told key after.Level feature))

        // More uses of what they had, or bigger dice.
        let more =
            features after
            |> List.collect (fun now ->
                match features before |> List.tryFind (fun power -> power.Name = now.Name) with
                | None -> []
                | Some had ->
                    [ match had.Uses, now.Uses with
                      | Some had, Some uses when uses.Of > had.Of -> $"{now.Name} up to {uses.Of}"
                      | _ -> ()
                      if had.Told <> now.Told then
                          $"a stronger {now.Name}" ])

        let strongerCantrips =
            known before
            |> List.exists (fun spell -> spell.Level = 0 && spellLine before.Level spell <> spellLine after.Level spell)

        let newSlots =
            let had = slots before |> List.map (fun (name, level, pool) -> name, (level, pool.Max)) |> Map.ofList

            slots after
            |> List.choose (fun (name, level, pool) ->
                let oldLevel, old = had.TryFind name |> Option.defaultValue (level, 0)
                let kind = $"{Ask.ordinal level}-level spell slot"

                if oldLevel < level then Some $"spell slots of the {Ask.ordinal level} level"
                elif pool.Max = old + 1 then Some $"one more {kind}"
                elif pool.Max > old then Some $"{pool.Max - old} more {kind}s"
                else None)

        let gains =
            [ for ability, count in points |> List.countBy id do
                  $"+{count} {ability}"
              match after.Hp.Max - before.Hp.Max with
              | more when more > 0 -> $"{more} more hit points"
              | _ -> ()
              match Rules.proficiencyBonus after.Level - Rules.proficiencyBonus before.Level with
              | 0 -> ()
              | surer -> $"+{surer} to all they are trained in"
              yield! fresh
              yield! more
              if strongerCantrips then
                  "stronger cantrips"
              yield! newSlots
              match learned before after with
              | [] -> ()
              | [ spell ] -> $"the spell {spell}"
              | spells -> $"""the spells {String.concat ", " spells}""" ]

        // An older story's hero is given what they missed on a later page (#600).
        let reached = if after.Level > before.Level then "reaches" else "has grown at"

        Some $"""{after.Name} {reached} level {after.Level}: {String.concat "; " gains}."""
