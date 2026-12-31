/// Experience points: awards to the living party, fight and quest XP, and the level-ups they bring.
module RPGGen.Core.Xp

open FsToolkit.ErrorHandling
open RPGGen.Core.Harm

/// More hit points. Only a character who is up feels the new strength now; a downed one gains the maximum.
let private grown (more: int) (character: Character) =
    { character.Hp with
        Max = character.Hp.Max + more
        Current = character.Hp.Current + (if character.Life = Alive then more else 0) }

/// One Ability Score Improvement (#600): the hero after it, and its event. More Constitution counts for every level so far.
let private improve (character: Character) =
    let points = ClassFeatures.improvement character

    let stronger =
        { character with
            Abilities = points |> List.fold (fun scores ability -> Sheet.increase ability 1 scores) character.Abilities
            Improved = Some((character.Improved |> Option.defaultValue []) @ points) }

    let hp = grown (character.Level * (Sheet.hpPerLevel stronger - Sheet.hpPerLevel character)) character

    { stronger with Hp = hp }, AbilitiesImproved(character.Id, points, stronger.Abilities, hp)

/// `amount` XP for one character, and any level-ups it brings. Armour Class is `gained`'s.
let gain (character: Character) (amount: int) =
    let newLevel = min 20 (Srd.levelForXp (character.Xp + amount))

    let raised, levels =
        [ character.Level + 1 .. newLevel ]
        |> List.fold
            (fun (hero: Character, events) level ->
                let hero =
                    { hero with
                        Level = level
                        Hp = grown (Sheet.hpPerLevel hero) hero }

                let events = events @ [ LevelGained(hero.Id, level, hero.Hp) ]

                if Features.improvesAt hero.Class level then
                    let hero, improved = improve hero
                    hero, events @ [ improved ]
                else
                    hero, events)
            (character, [])

    [ XpGained(character.Id, amount)
      yield! levels

      if newLevel > character.Level then
          yield! Spellcasting.levelUp character newLevel
          yield! ClassFeatures.levelUp raised newLevel ]

/// These events of one hero's levels, and their Armour Class when the new scores change it.
let private withArmor (world: World) (who: CharacterId) (events: Event list) =
    let after = Evolve.fold world events
    let hero = after.Characters[who]
    let armorClass = Sheet.armorClass after hero

    if armorClass = hero.ArmorClass then events else events @ [ ArmorClassSet(who, armorClass) ]

/// `gain` for a hero of this world.
let gained (world: World) (character: Character) (amount: int) = gain character amount |> withArmor world character.Id

/// The improvements that a hero of an older story passed before the game had them (#600), given once.
let overdue (world: World) : Event list =
    livingHeroes world
    |> List.collect (fun hero ->
        let due = [ 1 .. hero.Level ] |> List.filter (Features.improvesAt hero.Class) |> List.length

        let had = (hero.Improved |> Option.defaultValue []).Length / 2

        let raised, events =
            [ had + 1 .. due ]
            |> List.fold
                (fun (hero, events) _ ->
                    let hero, improved = improve hero
                    hero, events @ [ improved ])
                (hero, [])

        if events.IsEmpty then
            []
        else
            events @ ClassFeatures.levelUp raised raised.Level |> withArmor world hero.Id)

/// `amount` XP for every living hero, and any level-ups it brings (an animal has no levels, #319).
let private grantXp (world: World) (amount: int) =
    livingHeroes world |> List.collect (fun character -> gained world character amount)

/// XP for every living party member, and any level-ups it brings.
let awardXp (world: World) (size: XpAward) = grantXp world (Srd.xpAward size (partyLevel world))

/// The SRD XP of a defeated foe, from its stat block (a NonPlayer with none recorded counts as a commoner;
/// anyone else, or an unknown id, is worth nothing).
let foeXp (world: World) (foe: CharacterId) =
    world.Characters.TryFind foe
    |> Option.filter (fun character -> character.Kind = NonPlayer)
    |> Option.map (fun character ->
        character.StatBlock |> Option.bind Srd.tryStatBlock |> Option.defaultValue Srd.commoner |> _.Xp)
    |> Option.defaultValue 0

/// What each living party member earns for a fight (SRD 5.2.1): the stat-block XP of every foe defeated (Dead, Down,
/// Yielded or Fled), shared among the heroes who are not Dead, rounded down.
let fightXpEach (world: World) (defeated: CharacterId list) =
    let sharers = (livingHeroes world).Length

    if sharers = 0 then 0 else (defeated |> List.distinct |> List.sumBy (foeXp world)) / sharers

/// Code's XP for foes overcome, with any level-ups it brings (replaces the Resolver's `AwardXp` there). A foe already
/// paid for is left out, whether it yielded, fled or was calmed before (#360).
let awardFightXp (world: World) (defeated: CharacterId list) =
    let owed = defeated |> List.distinct |> List.filter (world.PaidFoes.Contains >> not)

    match fightXpEach world owed with
    | 0 -> []
    | amount -> grantXp world amount @ [ FoesPaid owed ]

/// The XP for a fight that ends, however it ends (#360): for every foe in the order that is Down, Dead, no longer
/// Hostile or tied up, and every foe that fled (#136). None for a foe still up and hostile.
let endOfFight (world: World) (fight: Combat) =
    let beaten =
        fight.Order
        |> List.filter (fun combatant ->
            combatant.Side = FoeSide
            && world.Characters.TryFind combatant.Id
               |> Option.exists (fun foe -> foe.Life <> Alive || foe.Attitude <> Hostile || World.isBound world foe))
        |> List.map _.Id

    awardFightXp world (beaten @ (fight.Fled |> Option.defaultValue []))

/// The XP a completed quest pays each living party member (#133): a High award for the party's level (SRD "XP Budget
/// per Character"), as the design's move 6 says.
let questXp (world: World) = awardXp world High

/// The XP for an act's turning point, as much as a job's and once (docs/design/real-dangers.md): when these events end the act at
/// its great moment, won or at a price (docs/design/deed-turns.md). Leaving pays nothing, nor does a fight lost to a foe who then went,
/// unless it was the third failed try; nor does a smaller event. A campaign file's pays as it happens, as that ends its act. `world`: before the events.
let turningPointXp (world: World) (events: Event list) =
    let isFilesTurn key =
        world.Arc
        |> Option.filter StoryArc.fromFile
        |> Option.bind (StoryArc.tryBeat key)
        |> Option.exists (fun beat -> beat.Turn && beat.Reached.IsNone)

    let isOfFile =
        events
        |> List.exists (function
            | BeatReached(key, _) -> isFilesTurn key
            | _ -> false)

    let met =
        events
        |> List.choose (function
            | MomentFaced(act, page, how) -> Some(act, page, how)
            | _ -> None)

    let hows = met |> List.map (fun (_, _, how) -> how)
    let isStoodIn = not met.IsEmpty && not (List.contains Faced.Left hows)

    let isLost =
        hows |> List.exists _.IsFought
        && hows
           |> List.forall (function
               | Faced.Fought(won, _)
               | Faced.Deed(_, _, _, won) -> not won
               | Faced.Left
               | Faced.NothingLeft -> false)

    // The act was open until now, so each page before this one was a failed try.
    let isLastTry =
        met
        |> List.exists (fun (act, _, _) ->
            let pages =
                world.Faced @ met
                |> List.filter (fun (other, _, _) -> other = act)
                |> List.distinctBy (fun (_, page, _) -> page)

            pages.Length >= StoryArc.tries)

    if isOfFile || (isStoodIn && (not isLost || isLastTry) && events |> List.exists _.IsActEnded) then
        awardXp world High
    else
        []

/// Spend Hit Dice one at a time (rolled, plus Con) while at least half a die's worth of HP is missing.
