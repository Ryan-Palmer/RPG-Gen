// Offline, no model: how often a party loses to one foe, by the rules alone, with the sheets that `Creation` makes and the weapons,
// cantrips, spells and healing that those sheets have (docs/design/real-dangers.md section 18). No class feature that must be
// asked for (Rage, Second Wind, Channel Divinity), no flight and no second plan, so a player does better.
// `strength.fsx` gave its heroes `Attack(foe, None)`, which is a bare fist: its numbers are not to be used.
// Usage: dotnet fsi spikes/dangers-real/chance.fsx <seeds> <out.tsv> <levels> <blocks> <parties: classes by +, or solos, pairs or fours> [spent] [count] [fitted]
// `fitted`: each creature grown as the plan's danger is (`Menaces.grown`).
// A block may be several: tough*2, or grown: giant-crab^4^2 has four times the hit points and twice the damage dice. `spent`: with no slot left. `count`: also what each class did.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

let args = fsi.CommandLineArgs |> Array.tail
let seeds, out = int args[0], args[1]
let levels = args[2].Split ',' |> Array.map int |> Array.toList

let classes =
    [ "barbarian"; "bard"; "cleric"; "druid"; "fighter"; "monk"; "paladin"; "ranger"; "rogue"; "sorcerer"; "warlock"; "wizard" ]

let blocks =
    if args[3] = "all" then
        [ yield! [ "bandit-captain"; "tough"; "scout"; "bandit"; "cultist-fanatic"; "priest-acolyte"; "cultist" ]
          for kind in Creatures.kinds do
              if kind <> Creatures.Kind.Person then
                  yield! Creatures.ladder (Some kind) None

                  for creature in Creatures.within kind |> List.choose id do
                      yield! Creatures.ladder (Some kind) (Some creature) ]
        |> List.distinct
        |> List.sortBy (fun key -> (Srd.tryStatBlock key).Value.Xp, key)
    else
        args[3].Split ',' |> Array.toList

let isSpent, isCounted = Array.contains "spent" args, Array.contains "count" args
let isFitted = Array.contains "fitted" args

/// "wolf^4^2": its hit points four times, its damage dice twice.
let grownBy (text: string) =
    match text.Split '*' |> Array.head |> _.Split('^') with
    | [| key; hits; blows |] -> key, int hits, int blows
    | parts -> parts[0], 1, 1

/// "wolf*2" is two wolves.
let several (text: string) =
    let key, _, _ = grownBy text

    match text.Split '*' with
    | [| _; count |] -> key, int count
    | _ -> key, 1

let xpOf text =
    let key, count = several text
    let _, hits, blows = grownBy text
    count * hits * blows * (Srd.tryStatBlock key).Value.Xp

let grow world text (foe: Character) =
    let _, hits, blows = grownBy text

    if isFitted then Menaces.grown world foe else
    { foe with
        Hp = { foe.Hp with Current = hits * foe.Hp.Max; Max = hits * foe.Hp.Max }
        Attacks = foe.Attacks |> List.map (fun line -> { line with Damage = { line.Damage with Count = blows * line.Damage.Count } }) }

let parties =
    match args[4] with
    | "pairs" ->
        [ for first in classes do
              for second in classes do
                  if first < second then [ first; second ] ]
    | "solos" -> [ for one in classes -> [ one ] ]
    // The usual four, and those that lack a healer, a fighter or both.
    | "fours" ->
        [ [ "fighter"; "cleric"; "rogue"; "wizard" ]
          [ "barbarian"; "bard"; "monk"; "ranger" ]
          [ "druid"; "paladin"; "sorcerer"; "warlock" ]
          [ "bard"; "cleric"; "sorcerer"; "wizard" ]
          [ "fighter"; "ranger"; "rogue"; "rogue" ] ]
    | text -> [ for party in text.Split ',' -> party.Split '+' |> Array.toList ]

let hero number (key: string) : Setup.PcSpec =
    let kit = (Creation.kit key).Value
    let data = Srd.classes |> List.find (fun one -> one.Key = key)
    let scores = (Creation.suggested key).Value

    let best =
        [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ] |> List.sortByDescending (Sheet.score scores)

    { Name = $"{key} {number}"; Pronouns = Some Pronouns.They; Concept = key; Visual = "a hero"; Description = ""; Class = key
      Abilities = scores |> Creation.increase best[0] 2 |> Creation.increase best[1] 1
      Skills = data.SkillChoices |> Seq.truncate data.SkillCount |> List.ofSeq
      Expertise = []; Gear = kit.Gear; GoldGp = kit.GoldGp }

/// The party at this level, rested: every hit point and every slot.
let partyOf level (party: string list) =
    let opening = snd (Seq.head (Lands.openings |> Map.toSeq))
    let spec = { opening with Party = party |> List.mapi (fun index key -> hero (index + 1) key) }

    match Setup.opening spec with
    | Error problems -> failwith $"%A{problems}"
    | Ok events ->
        let start = Evolve.fold Evolve.empty events

        let grown =
            World.heroes start
            |> List.fold (fun world one -> Evolve.fold world (Xp.gained world one (max 0 (Srd.xpForLevel[level - 1] - one.Xp)))) start

        let rested (one: Character) =
            if one.Kind = PlayerCharacter then
                { one with
                    Hp = { one.Hp with Current = one.Hp.Max }
                    Resources = one.Resources |> Map.map (fun pool left -> { left with Current = if isSpent && Spellcasting.isSlotPool pool then 0 else left.Max }) }
            else
                one

        { grown with Characters = grown.Characters |> Map.map (fun _ one -> rested one) }

let mean (dice: Dice) = float dice.Count * float (dice.Sides + 1) / 2.0 + float dice.Bonus

let slot (hero: Character) (spell: Spells.SpellData) =
    spell.Level = 0
    || hero.Resources
       |> Map.exists (fun pool left ->
           left.Current > 0
           && (pool = Spellcasting.pactPool
               || Spellcasting.isSlotPool pool && int (pool.Substring(pool.LastIndexOf '-' + 1)) >= spell.Level))

/// What this hero does: raises a friend who is down, heals one below a third, or takes the act that should hurt the most.
let orderOf (world: World) (hero: Character) (foe: CharacterId) =
    let target = world.Characters[foe]
    let hits bonus = float (21 + bonus - target.ArmorClass) / 20.0 |> max 0.05 |> min 0.95

    let known =
        hero.Spells
        |> Option.defaultValue Set.empty
        |> Seq.choose Spells.tryFind
        |> Seq.filter (fun spell -> slot hero spell && (spell.CastingTime = Spells.Action || spell.CastingTime = Spells.BonusAction))
        |> Seq.toList

    // Nobody casts for ever what the foe does not feel.
    let felt (kind: DamageType) =
        let traits = target.StatBlock |> Option.bind Srd.tryStatBlock |> Option.map _.Traits |> Option.defaultValue []

        if List.contains (Srd.Immune kind) traits then 0.0
        elif List.contains (Srd.Resists kind) traits then 0.5
        else 1.0

    let act kind = { Actor = hero.Id; Intent = ""; Kind = kind }
    let friends = world.Party |> List.map (fun id -> world.Characters[id])

    let hurt =
        friends
        |> List.filter (fun one -> one.Life = Down || one.Life = Alive && 3 * one.Hp.Current < one.Hp.Max && one.Hp.Max - one.Hp.Current > 5)
        |> List.sortBy (fun one -> (if one.Life = Down then 0 else 1), one.Hp.Current)
        |> List.tryHead

    match hurt, known |> List.tryFind (fun spell -> spell.Effect.IsHealing) with
    | Some friend, Some spell -> act (Cast(SpellId spell.Key, [ friend.Id ]))
    | _ ->
        let weapon = AttackChoice.weaponInHand world hero |> Option.map _.Id
        let line = Sheet.attackWith world hero weapon
        let blow = hits line.ToHit * mean line.Damage * felt line.DamageType, Attack(foe, weapon)

        let casts =
            known
            |> List.choose (fun spell ->
                let grown = if spell.Level = 0 && hero.Level >= 5 then 2.0 else 1.0

                match spell.Effect with
                | Spells.SpellAttack attack -> Some(hits (Sheet.spellAttackBonus hero |> Option.defaultValue 0) * mean attack.Damage.Dice * float attack.Rays * grown * felt attack.Damage.Type)
                | Spells.ForcedSave { Damage = Some damage; Half = half } -> Some((if half then 0.75 else 0.5) * mean damage.Dice * grown * felt damage.Type)
                | Spells.AutoHit(damage, darts) -> Some(mean damage.Dice * float darts * felt damage.Type)
                | _ -> None
                |> Option.map (fun worth -> worth, Cast(SpellId spell.Key, [ foe ])))

        blow :: casts |> List.maxBy fst |> snd |> act

let foe number block =
    CreateCharacter
        { Name = [ "The Danger"; "Second Threat"; "Third Menace"; "Fourth Peril" ][number - 1]; Pronouns = None; Concept = "a danger"; Visual = "dark shapes"; Description = "dark shapes"
          StatBlock = Some block; Attitude = Hostile; Place = Place "here"; Carrying = [] }

let tally = System.Collections.Concurrent.ConcurrentDictionary<string, int>()

/// One fight: whether the party fell, whether a hero died, the refused orders.
let play difficulty (start: World) seed =
    let storySeed = Rng.scenarioSeed "chance" seed
    let foes = Encounter.foesAt start start.PartyLocation |> List.map _.Id
    let begun, _ = Combat.ambushWith (Some difficulty) storySeed 1 start [ StartFight(foes, false, "they come") ]

    let done' = System.Collections.Generic.List<string>()

    let rec go round (world: World) last refused =
        let combat = world.Combat.Value

        let orders =
            match CombatOrders.targets world combat PartySide |> List.tryHead with
            | Some foe -> [ for id in CombatOrders.actors world combat PartySide -> orderOf world world.Characters[id] foe ]
            | None -> []

        if isCounted then
            for order in orders do
                let what = match order.Kind with Cast(spell, _) -> Id.spell spell | Attack(_, Some weapon) -> $"strikes with {Id.item weapon}" | Attack _ -> "BARE FIST" | _ -> "other"
                done'.Add $"{world.Characters[order.Actor].Class.Value}: {what}"

        let played = (Combat.playRoundWith (Some difficulty) storySeed (round + 1) world [] last orders).Value
        let refused = refused @ (played.Outcome.Rolls |> List.choose (function Refused(who, reason) when List.contains who world.Party -> Some reason | _ -> None))
        let after = Evolve.fold world played.Outcome.Events
        let closing = Combat.close after
        let closed = Evolve.fold after closing

        match played.Outcome.Events @ closing |> List.tryPick (function FightEnded ending -> Some ending | _ -> None) with
        | None when round < 30 -> go (round + 1) closed played.Orders refused
        | ending ->
            if isCounted then (if ending.IsNone then done'.Add "NO END in 30 rounds" else done'.Add $"ended: {ending.Value}")
            for one in done' do tally.AddOrUpdate(one, 1, fun _ had -> had + 1) |> ignore
            ending = Some FightEnd.PartyFell, closed.Party |> List.exists (fun id -> closed.Characters[id].Life = Dead), refused

    go 1 (Evolve.fold start begun) [] []

let difficulties = [ StoryDifficulty.Normal; StoryDifficulty.Hard; StoryDifficulty.Gentle ]
let clock = System.Diagnostics.Stopwatch.StartNew()

let jobs =
    [| for level in levels do
           for party in parties do
               let world = partyOf level party
               for block in blocks do
                   // The party's Low budget is the upper bound (`Menaces.limit`). What is far below it is left out of "all".
                   let xp, budget = xpOf block, Encounter.budget Low world

                   if xp <= budget && (args[3] <> "all" || 5 * xp >= 2 * budget) then
                       level, party, world, block |]

/// Not every core: other work runs on this machine.
let measure (level, party, world, block) =
    let key, count = several block

    let met =
        [ 1..count ]
        |> List.fold
            (fun world number ->
                let met, _, refused = Decide.applyOps (Decide.unchecked (Rng.seeded 7UL)) world [ foe number key ]
                if (Encounter.foesAt met met.PartyLocation).Length <> number then failwith $"%A{refused}"
                met)
            world
        |> fun met ->
            { met with Characters = met.Characters |> Map.map (fun _ one -> if one.Kind = NonPlayer && one.Attitude = Hostile then grow met block one else one) }
    let fights = [ for difficulty in difficulties -> [ for seed in 1..seeds -> play difficulty met seed ] ]
    let share test (fights: (bool * bool * string list) list) = 100 * (fights |> List.filter test |> List.length) / seeds
    let refused = fights |> List.concat |> List.collect (fun (_, _, refused) -> refused) |> List.countBy id
    level, String.concat "+" party, block, fights |> List.map (share (fun (fell, _, _) -> fell)), fights |> List.map (share (fun (_, dead, _) -> dead)), refused

let rows =
    let found = Array.zeroCreate jobs.Length
    let options = System.Threading.Tasks.ParallelOptions(MaxDegreeOfParallelism = 12)
    System.Threading.Tasks.Parallel.For(0, jobs.Length, options, (fun index -> found[index] <- measure jobs[index])) |> ignore
    found

File.WriteAllLines(
    out,
    [ yield "level\tparty\tblock\txp\tnormal\thard\tgentle\tdead normal\tdead hard\tdead gentle"
      for level, party, block, fell, dead, _ in rows do
          yield String.concat "\t" ([ string level; party; block; string (xpOf block) ] @ (fell @ dead |> List.map string)) ])

let fights = jobs.Length * 3 * seeds
printfn $"{fights} fights in {clock.Elapsed.TotalSeconds:F0} s"
for reason, count in rows |> Array.toList |> List.collect (fun (_, _, _, _, _, refused) -> refused) |> List.groupBy fst |> List.map (fun (reason, all) -> reason, List.sumBy snd all) |> List.sortByDescending snd |> List.truncate 8 do
    printfn $"refused {count}: {reason}"

for KeyValue(what, count) in tally |> Seq.sortBy (fun pair -> pair.Key.Split(':')[0], -pair.Value) do
    printfn $"{count,7}  {what}"
