/// Experience points: awards to the living party, fight and quest XP, and the level-ups they bring.
module RPGGen.Core.Xp

open FsToolkit.ErrorHandling
open RPGGen.Core.Harm

/// `amount` XP for one character, and any level-ups it brings.
let gain (character: Character) (amount: int) =
    let newLevel = min 20 (Srd.levelForXp (character.Xp + amount))
    let perLevel = Sheet.hpPerLevel character

    // Only a character who is up feels the new strength now; a downed one gains the maximum.
    let grow (hp: Hp) =
        { hp with
            Max = hp.Max + perLevel
            Current = (if character.Life = Alive then hp.Current + perLevel else hp.Current) }

    [ XpGained(character.Id, amount)

      yield!
          [ character.Level + 1 .. newLevel ]
          |> List.scan (fun (_, hp) level -> level, grow hp) (character.Level, character.Hp)
          |> List.tail
          |> List.map (fun (level, hp) -> LevelGained(character.Id, level, hp))

      if newLevel > character.Level then
          yield! Spellcasting.levelUp character newLevel
          yield! ClassFeatures.levelUp character newLevel ]

/// `amount` XP for every living party member, and any level-ups it brings.
let private grantXp (world: World) (amount: int) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun character -> character.Life <> Dead)
    |> List.collect (fun character -> gain character amount)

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
/// Yielded or Fled), shared among the party members who are not Dead, rounded down.
let fightXpEach (world: World) (defeated: CharacterId list) =
    let sharers =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun character -> character.Life <> Dead)
        |> List.length

    if sharers = 0 then 0 else (defeated |> List.distinct |> List.sumBy (foeXp world)) / sharers

/// Code's XP for foes overcome, with any level-ups it brings (replaces the Resolver's `AwardXp` there). A foe already
/// paid for is left out, whether it yielded, fled or was calmed before (#360).
let awardFightXp (world: World) (defeated: CharacterId list) =
    let owed = defeated |> List.distinct |> List.filter (world.PaidFoes.Contains >> not)

    match fightXpEach world owed with
    | 0 -> []
    | amount -> grantXp world amount @ [ FoesPaid owed ]

/// The XP for a fight that ends, however it ends (#360): for every foe in the order that is Down, Dead or no longer
/// Hostile, and every foe that fled (#136). None for a foe still up and hostile.
let endOfFight (world: World) (fight: Combat) =
    let beaten =
        fight.Order
        |> List.filter (fun combatant ->
            combatant.Side = FoeSide
            && world.Characters.TryFind combatant.Id
               |> Option.exists (fun foe -> foe.Life <> Alive || foe.Attitude <> Hostile))
        |> List.map _.Id

    awardFightXp world (beaten @ (fight.Fled |> Option.defaultValue []))

/// The XP a completed quest pays each living party member (#133): a High award for the party's level (SRD "XP Budget
/// per Character"), as the design's move 6 says.
let questXp (world: World) = awardXp world High

/// Spend Hit Dice one at a time (rolled, plus Con) while at least half a die's worth of HP is missing.
