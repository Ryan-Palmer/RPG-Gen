/// Many whole fights as they are after some evenings (docs/design/many-fights.md): two to four heroes of levels 3 to 5, often with
/// a companion and an animal, against several foes, with orders of every kind and dice of their own. After each round: what
/// must always hold. The dice are the same on every run.
module RPGGen.Core.Tests.ManyFightsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

// ---------- the party and the foes ----------

let private oneOf (rng: Rng) (choices: 'a list) = choices[rng.Next choices.Length - 1]
let private chance (rng: Rng) percent = rng.Next 100 <= percent

/// `count` different ones.
let private someOf (rng: Rng) count (choices: 'a list) =
    choices
    |> List.map (fun choice -> rng.Next 1_000_000, choice)
    |> List.sortBy fst
    |> List.truncate count
    |> List.map snd

let private hero name (classData: Srd.ClassData) : Setup.PcSpec =
    let kit = (Creation.kit classData.Key).Value

    { mira with
        Name = name
        Class = classData.Key
        Abilities = (Creation.suggested classData.Key).Value
        Skills = classData.SkillChoices |> List.truncate classData.SkillCount
        Expertise = classData.SkillChoices |> List.truncate (Creation.expertiseCount classData.Key)
        Gear = kit.Gear
        GoldGp = 20 }

let private cave = LocationId "ledge-cave"
let private odo = CharacterId "odo"
let private rusk = CharacterId "rusk"
let private bound = CharacterId "bound-man"

let private potion holder : Op =
    CreateItem
        { Name = "Potion of Healing"
          Description = "a red draught"
          Category = ItemCategory.Gear
          SrdKey = Some "potion-of-healing"
          Worth = None
          Destination = Destination(Id.character holder)
          Quantity = 1 }

let private partyOf (rng: Rng) =
    let count = 1 + rng.Next 3
    let classes = Srd.classes |> someOf rng count
    let members = List.map2 hero ([ "Una"; "Bram"; "Cora"; "Kell" ] |> List.truncate count) classes
    let events = Expect.wantOk (Setup.opening { opening with Party = members }) "a valid party"

    let built, _ =
        apply
            (Evolve.fold Evolve.empty events)
            [ CreateLocation
                  { Name = "Ledge Cave"
                    Description = "a dry cave"
                    Visual = "dark cave mouth"
                    ConnectTo = Some(Place "here")
                    WayThere = "up the slick rock"
                    WayBack = "down to the beach"
                    PartyEntersNow = false }
              npc "Odo" None
              npc "Rusk" None
              npc "Bound Man" (Some "bandit") ]

    let level = 2 + rng.Next 3

    let raised =
        World.heroes built
        |> List.fold
            (fun world one -> Evolve.fold world (Xp.gained world one (Srd.xpForLevel[level - 1] - one.Xp)))
            (Evolve.fold built [ AttitudeChanged(bound, Hostile); TagSet(Character bound, "tied-up") ])

    // Spells that guard are late in the lists of `Spells.picks`: some casters know them already.
    let taught =
        World.heroes raised
        |> List.fold
            (fun world one ->
                let more =
                    [ "invisibility"; "sanctuary"; "haste"; "magic-weapon" ]
                    |> List.choose Spells.tryFind
                    |> List.filter (fun spell ->
                        List.contains one.Class.Value spell.Classes
                        && one.Resources.ContainsKey(Spellcasting.slotPool (max 1 spell.Level))
                        && chance rng 60)
                    |> List.map _.Key

                match one.Spells with
                | Some known when not more.IsEmpty ->
                    Evolve.fold world [ SpellsSet(one.Id, Set.union known (Set.ofList more)) ]
                | _ -> world)
            raised

    let joining =
        [ if chance rng 60 then
              JoinParty(odo, (oneOf rng Srd.classes).Key)
          // The party is at most five.
          if count < 4 && chance rng 60 then
              JoinParty(rusk, "mastiff") ]

    let joined, _ = apply taught joining

    joined.Party
    |> List.filter (fun id -> id <> rusk && chance rng 50)
    |> List.map potion
    |> apply joined
    |> fst

let private foeKinds =
    let party = [ "commoner"; "noble"; "cat"; "mule"; "riding-horse"; "raven"; "hawk"; "goat"; "mastiff" ]

    Srd.statBlocks
    |> List.filter (fun block -> block.Xp > 0 && block.Xp <= 1800 && not (List.contains block.Key party))

let private foeNames =
    [ "Grash"; "Velk"; "Morrow"; "Tarn"; "Skiv"; "Dreg"; "Holt"; "Pyke"; "Ulm"; "Brack" ]

/// Two to five foes, of a danger from low to more than high.
let private withFoes (rng: Rng) (fight: int) (world: World) =
    let budget =
        World.heroes world
        |> List.sumBy (fun hero -> let _, _, high = Srd.xpBudget[hero.Level - 1] in high)
        |> fun high -> high * (20 + rng.Next 80) / 100

    let room = min 5 (8 - world.Party.Length)

    let kinds =
        [ 1..room ]
        |> List.fold
            (fun (kinds: Srd.StatBlock list) _ ->
                let left = budget - (kinds |> List.sumBy _.Xp)

                match foeKinds |> List.filter (fun block -> block.Xp <= left) with
                | [] -> kinds
                // Often another of the last kind.
                | _ when not kinds.IsEmpty && kinds.Head.Xp <= left && chance rng 40 -> kinds.Head :: kinds
                | affordable ->
                    // Not the weakest every time.
                    oneOf rng (affordable |> someOf rng 3 |> List.sortByDescending _.Xp |> List.truncate 2) :: kinds)
            []

    let names = foeNames |> List.skip (5 * (fight - 1))

    let made, _ = apply world (kinds |> List.mapi (fun index block -> npc names[index] (Some block.Key)))
    let ids = kinds |> List.mapi (fun index _ -> CharacterId(names[index].ToLowerInvariant()))
    Evolve.fold made (ids |> List.map (fun id -> AttitudeChanged(id, Hostile))), ids

// ---------- the orders ----------

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

/// What a hero does this round, as the Interpreter would write it, and the answer of the side question about it.
let private plan (rng: Rng) (world: World) (foes: CharacterId list) (id: CharacterId) =
    let who = world.Characters[id]
    let name id = world.Characters[id].Name
    let foe = oneOf rng foes
    let friend = oneOf rng world.Party
    let held = World.itemsHeldBy id world
    let weapons = held |> List.filter _.Kind.IsWeapon

    let blow () =
        match weapons with
        | [] -> act id $"{who.Name} strikes {name foe}" (Attack(foe, None))
        | _ when chance rng 10 -> act id $"{who.Name} punches {name foe}" (Attack(foe, None))
        | _ ->
            let weapon = oneOf rng weapons
            let verb = if chance rng 10 then "throws" else "strikes with"
            act id $"{who.Name} {verb} the {weapon.Name} at {name foe}" (Attack(foe, Some weapon.Id))

    let cast () =
        match who.Spells |> Option.map Set.toList |> Option.defaultValue [] |> List.choose Spells.tryFind with
        | [] -> blow ()
        | known ->
            // The spells with a slot more often than the cantrips, and all of them sometimes.
            let spell =
                match known |> List.filter (fun spell -> spell.Level > 0) with
                | _ :: _ as levelled when chance rng 70 -> oneOf rng levelled
                | _ -> oneOf rng known

            let targets =
                match spell.Targets with
                | _ when chance rng 4 -> [ foe; friend ]
                | Spells.SelfOnly -> []
                | Spells.Area when Spells.harms spell -> foes |> someOf rng (rng.Next foes.Length)
                | Spells.Creatures count when Spells.harms spell -> foes |> someOf rng (min count 3)
                | _ when Spells.harms spell -> [ foe ]
                | _ -> [ friend ]

            act id $"{who.Name} casts {spell.Name}" (Cast(SpellId spell.Key, targets))

    let powers = Features.usable |> List.filter (fun entry -> Features.canUse who.Class who.Level entry)

    let answered intent kind edge = [ act id intent kind ], [ (id, intent), edge ]
    let plain orders : PlannedAction list * ((CharacterId * string) * RulingAnswer) list = orders, []

    let dying = world.Party |> List.filter (fun one -> world.Characters[one].Life = Down)
    let isAnimal = World.isAnimal who

    match rng.Next 100 with
    | _ when isAnimal && chance rng 70 -> plain []
    | _ when isAnimal -> plain [ act id $"{who.Name} bites {name foe}" (Attack(foe, None)) ]
    // A friend is down: tend them, or go on.
    | dice when not dying.IsEmpty && dice <= 25 ->
        plain
            [ act id $"{who.Name} tends {name dying.Head}" (Check("first aid", SkillCheck Medicine, Easy, Normal, None)) ]
    | dice when dice <= 25 -> plain [ blow () ]
    | dice when dice <= 50 -> plain [ cast () ]
    | dice when dice <= 66 && not powers.IsEmpty ->
        let entry = oneOf rng powers

        let target =
            match entry.Aim with
            | Features.Self -> None
            | Features.Foe -> Some foe
            | _ -> Some(if chance rng 50 then foe else friend)

        let power = act id $"{who.Name} uses {entry.Name}" (UseFeature(FeatureId entry.Key, target))
        let second = if chance rng 50 then [ blow () ] else [ cast () ]

        plain (
            if entry.Timing = Features.FullAction && chance rng 80 then [ power ]
            elif chance rng 85 then power :: second
            else [ power ]
        )
    | dice when dice <= 70 ->
        answered
            $"{who.Name} shoves {name foe} down"
            (Contest(SkillCheck Athletics, foe, SkillCheck Athletics))
            (ContestAnswer(oneOf rng [ ShoveDown; Grapple; PushAway; NoHold ]))
    | dice when dice <= 75 ->
        plain [ act id $"{who.Name} hides" (Contest(SkillCheck Stealth, foe, SkillCheck Perception)) ]
    | dice when dice <= 83 ->
        answered
            $"{who.Name} throws sand and shouts at {name foe}"
            (Check("a trick", SkillCheck(oneOf rng [ Intimidation; Deception; Acrobatics ]), Easy, Normal, None))
            (EdgeAnswer(foe, oneOf rng [ Opening; Hinder; GiveUp; Clear; NoEdge ]))
    | dice when dice <= 87 -> plain [ act id $"{who.Name} dodges" (Dodge "keeps back") ]
    | dice when dice <= 91 -> plain [ act id $"{who.Name} begs them to stop" (NoRoll "talk") ]
    // Two acts at once: the second is refused.
    | dice when dice <= 94 -> plain [ blow (); blow () ]
    | _ -> plain []

/// The same as a typed line of commands: `una: /attack foe-10; bram: /dodge`.
let private typed (rng: Rng) (world: World) (foes: CharacterId list) (able: CharacterId list) =
    let one id =
        let foe = Id.character (oneOf rng foes)
        let weapons = World.itemsHeldBy id world |> List.filter _.Kind.IsWeapon

        let command =
            match rng.Next 10 with
            | 1 -> "/dodge"
            | 2 -> "/check stealth"
            | 3 -> $"/say {foe} \"Stand back!\""
            | 4 when not weapons.IsEmpty -> $"/spare {foe}"
            | _ when not weapons.IsEmpty -> $"/attack {foe} with {Id.item (oneOf rng weapons).Id}"
            | _ -> $"/attack {foe}"

        $"{world.Characters[id].Name}: {command}"

    able
    |> List.filter (fun id -> not (World.isAnimal world.Characters[id]))
    |> List.map one
    |> String.concat "; "

/// Who drinks a potion this round, or pours it into a fallen friend: the page's own ops, as the Resolver gives them.
let private potions (rng: Rng) (world: World) (able: CharacterId list) : Op list =
    [ for id in able do
          match World.itemsHeldBy id world |> List.tryFind (fun item -> item.Name = "Potion of Healing") with
          | Some potion when chance rng 15 ->
              let fallen = world.Party |> List.tryFind (fun one -> world.Characters[one].Life = Down)
              Heal(fallen |> Option.defaultValue id, "a Potion of Healing", Light)
              DestroyItem(potion.Id, "drunk")
          | _ -> () ]

// ---------- what must always hold ----------

let private isSlot (pool: string) = pool.StartsWith "spell-slots" || pool.StartsWith "pact"

/// The wounds, healing, uses and deaths of a page, event by event.
let private eventFaults (before: World) (events: Event list) =
    events
    |> List.fold
        (fun (world: World, faults) event ->
            let who id = world.Characters[id]

            let found =
                match event with
                | Damaged(id, amount, _, _, hp) ->
                    let was = (who id).Hp
                    let lost = was.Current + was.Temp - hp.Current - hp.Temp

                    [ if (who id).Life = Dead then
                          $"{Id.character id} is dead and is hurt"
                      if lost > amount || (lost < min amount (was.Current + was.Temp) && hp.Current <> 1) then
                          $"{Id.character id} takes {amount} and goes from {was} to {hp}" ]
                | Healed(id, amount, hp) ->
                    [ if (who id).Life = Dead then
                          $"{Id.character id} is dead and is healed"
                      if hp.Current - (who id).Hp.Current <> amount || amount < 0 then
                          $"{Id.character id} is healed {amount} from {(who id).Hp} to {hp}" ]
                | ConditionAdded(id, condition, _) when (who id).Life = Dead ->
                    [ $"{Id.character id} is dead and is {condition}" ]
                | ConcentrationStarted(id, held) when (who id).Concentration.IsSome ->
                    [ $"{Id.character id} holds a second spell, {held.Spell}" ]
                | ResourceSet(id, pool, left) ->
                    let was = (who id).Resources[pool].Current

                    [ if isSlot pool && left <> was - 1 then
                          $"{Id.character id}'s {pool} go from {was} to {left}" ]
                | _ -> []

            Evolve.evolve world event, faults @ found)
        (before, [])
    |> snd

/// Each turn of the round: everybody has one, in order; nobody acts who cannot; the act is one, and is paid for. Whoever was
/// given an order and could act does one of the acts they were told.
let private turnFaults (given: PlannedAction list) (play: RoundPlay) =
    let order = play.Fight.Order |> List.map _.Id

    [ if List.map fst play.Outcome.Turns <> order then
          $"the turns are {List.map fst play.Outcome.Turns}, the order is {order}"

      for id, rolls in play.Outcome.Turns do
          let name = Id.character id
          let taken = play.Outcome.Taken[id]
          let who = taken.Began.Characters[id]
          let own = play.Orders |> List.filter (fun order -> order.Actor = id)

          let blows =
              rolls
              |> List.filter (function
                  | Attacked(attacker, _, _, _, _, _, _, _) -> attacker = id
                  | _ -> false)
              |> List.length

          let hasActed =
              blows > 0
              || rolls
                 |> List.exists (function
                     | Checked(actor, (SkillCheck _ | AbilityCheck _), _, _, _)
                     | Contested(actor, _, _, _, _)
                     | Closed(actor, _, _)
                     | Unrolled actor -> actor = id
                     | _ -> false)

          if rolls.IsEmpty then
              $"{name} has no turn"

          if not (Sheet.canAct who) && hasActed then
              $"{name} acts while {who.Life} with {Map.toList who.Conditions}"

          if Sheet.canAct who && rolls |> List.forall (fun roll -> roll = Skipped(id, "no order")) then
              $"{name} could act and has no order"

          let told = given |> List.filter (fun order -> order.Actor = id)

          if
              not told.IsEmpty
              && Sheet.canAct who
              && not (told |> List.exists (fun order -> List.contains order own))
          then
              $"{name} is told {told |> List.map _.Kind} and does {own |> List.map _.Kind}"

          let has key =
              own
              |> List.exists (fun order -> usableOf order.Kind |> Option.exists (fun entry -> entry.Key = key))

          let casts = own |> List.exists (fun order -> order.Kind.IsCast)

          if who.Class.IsSome && not casts then
              let quick = if Active.isUnder "haste" who then 1 else 0
              let each = if Sheet.hasFeature who Features.ExtraAttack then 2 else 1
              let actions = if has "action-surge" then 2 else 1

              let hands =
                  if has "flurry-of-blows" then 2
                  elif Sheet.hasFeature who Features.MartialArts then 1
                  else 0

              if blows > each * actions + quick + hands then
                  $"{name} strikes {blows} times"

          // Whoever strikes or casts is seen, and has no ward.
          let ends = (Evolve.fold taken.Began taken.Events).Characters[id]
          let laid key = own |> List.exists (fun order -> order.Kind = Cast(SpellId key, [ id ]))

          if blows > 0 || taken.Events |> List.exists _.IsConcentrationStarted then
              if Active.isUnder "sanctuary" ends && not (laid "sanctuary") then
                  $"{name} acts and is still warded"

              if ends.Conditions.ContainsKey Invisible && not (own |> List.exists (fun order -> order.Kind.IsCast)) then
                  $"{name} acts and is still unseen"

          let spent =
              taken.Events
              |> List.filter (function
                  | ResourceSet(caster, pool, _) -> caster = id && isSlot pool
                  | _ -> false)
              |> List.length

          let isRefused = rolls |> List.exists _.IsRefused

          match own |> List.filter (fun order -> order.Kind.IsCast) with
          | [] when spent > 0 -> $"{name} casts nothing and a slot is gone"
          | [ { Kind = Cast(SpellId key, _) } ] when Sheet.canAct who && not isRefused ->
              let spell = (Spells.tryFind key).Value
              let isFree = (Mechanics.freeUse who key).IsSome

              if spell.Level > 0 && not spell.Effect.IsOnHit && not isFree && hasActed |> not && spent <> 1 then
                  if not (rolls |> List.exists _.IsSkipped) then
                      $"{name} casts {spell.Name} for {spent} slots"

              if spell.Level = 0 && spent > 0 then
                  $"{name}'s {spell.Name} takes a slot"
          | _ when spent > 1 -> $"{name} spends {spent} slots in one turn"
          | _ -> () ]

/// The world between two pages.
let private worldFaults (world: World) =
    let round = world.Combat |> Option.map _.Round
    let timers = world.Combat |> Option.map _.Timers |> Option.defaultValue []
    let isPast (ends: int option) = Option.map2 (fun ends round -> ends < round) ends round = Some true

    let holds =
        world.Characters.Values
        |> Seq.collect (fun one -> one.Concentration |> Option.map _.Holds |> Option.defaultValue [])
        |> List.ofSeq

    [ for timer in timers do
          if isPast (Some timer.EndsAfterRound) then
              $"a timer of {timer.Who} is past: {timer.Condition}"

          if not (world.Characters[timer.Who].Conditions.ContainsKey timer.Condition) then
              $"a timer of {timer.Who} has no {timer.Condition}"

      for edge in world.Combat |> Option.bind _.Edges |> Option.defaultValue [] do
          if isPast (Some edge.EndsAfterRound) then
              $"an edge is past: {edge}"

      for one in world.Characters.Values do
          let name = Id.character one.Id

          if
              one.Life = Down
              && one.Kind = NonPlayer
              && not (List.contains one.Id world.Party || Spare.isKnockedOut world one.Id)
          then
              $"{name}, a foe, is down and not dead"

          if one.Concentration |> Option.bind _.EndsAfterRound |> isPast then
              $"{name}'s spell is past its time"

          for held in Active.all one do
              if isPast held.EndsAfterRound then
                  $"{name}'s {held.Feature} is past its time"

              match held.Feature with
              | Spelled(spell, by) when (Spells.tryFind spell).Value.Concentration ->
                  if world.Characters[by].Concentration |> Option.map _.Spell <> Some spell then
                      $"{name} is still under {spell}, which {by} does not hold"
              | _ -> ()

          for KeyValue(condition, ends) in one.Conditions do
              let hasEnd =
                  ends.IsSome
                  || one.Life <> Alive
                  || condition = Prone
                  || condition = Petrified
                  || Spare.isKnockedOut world one.Id
                  || timers |> List.exists (fun timer -> timer.Who = one.Id && timer.Condition = condition)
                  || List.contains { Bearer = one.Id; Effect = condition } holds
                  || Active.has Turned one
                  || world.Characters.Values |> Seq.exists (Active.has (Stunning one.Id))

              if not hasEnd then
                  $"{name} is {condition} with no end"

      // A band goes one way: none of it fights on here while another has gone or given up.
      for band in world.Bands do
          let members = World.bandMembers band |> List.map (fun id -> world.Characters[id])

          let fights (one: Character) = one.Life = Alive && one.Attitude = Hostile && one.Location = world.PartyLocation

          let hasLeft (one: Character) =
              one.Life = Alive
              && (one.Attitude <> Hostile || one.Location <> world.PartyLocation)
              && not (Spare.isKnockedOut world one.Id)

          if world.Combat.IsSome && List.exists fights members && List.exists hasLeft members then
              $"{band.Called} are not as one: {members |> List.map (fun one -> one.Name, one.Life, one.Attitude, one.Location)}"

      match world.Combat with
      | Some fight ->
          for side in [ PartySide; FoeSide ] do
              if (CombatOrders.standingOn world fight side).IsEmpty then
                  $"the fight goes on with nobody on the {side}"
      | None -> () ]

/// Experience comes once for each foe, as the fight ends.
let private xpFaults (before: World) (after: World) (events: Event list) =
    let paid =
        events
        |> List.collect (function
            | FoesPaid foes -> foes
            | _ -> [])

    let gains =
        events
        |> List.choose (function
            | XpGained(who, amount) -> Some(who, amount)
            | _ -> None)

    let ends = events |> List.filter _.IsFightEnded |> List.length
    let sharers = World.heroes after |> List.filter (fun hero -> hero.Life <> Dead) |> List.length

    [ if paid |> List.exists before.PaidFoes.Contains || paid <> List.distinct paid then
          $"a foe is paid for twice: {paid}"

      if not gains.IsEmpty && ends = 0 then
          "experience before the fight ends"

      if
          sharers > 0
          && gains |> List.exists (fun (_, amount) -> amount <> (paid |> List.sumBy (Xp.foeXp after)) / sharers)
      then
          $"experience of {gains} for {paid}"

      if gains |> List.countBy fst |> List.exists (fun (_, count) -> count > 1) then
          $"experience twice: {gains}"

      if ends <> (if before.Combat.IsSome && after.Combat.IsNone then 1 else 0) && before.Combat.IsSome then
          $"the fight ends {ends} times" ]

// ---------- one fight ----------

type private Told =
    {
        Faults: string list
        Ends: string list
        /// What was said of a typed line that was refused.
        Unread: string list
    }

let private nothing = { Faults = []; Ends = []; Unread = [] }

/// The most rounds a fight of these orders may take.
let private longest = 80

let rec private fightOn
    difficulty
    seed
    (rng: Rng)
    page
    (world: World)
    arriving
    (rounds: PlannedAction list list)
    (told: Told)
    =
    let party = world.Party |> List.map (fun id -> world.Characters[id])
    let able = party |> List.filter Sheet.canAct |> List.map _.Id

    let foes =
        match world.Combat with
        | Some fight -> CombatOrders.targets world fight PartySide
        | None -> List.map fst arriving

    let line =
        if world.Combat.IsSome && not able.IsEmpty && chance rng 35 then
            Commands.ofInput world (typed rng world foes able)
        else
            None

    let orders, answers =
        match line with
        | Some(Ok orders) -> orders, []
        | _ when world.Combat.IsSome && chance rng 3 ->
            able |> List.map (fun id -> act id "runs for the cave" (Flee cave)), []
        | _ when world.Combat.IsSome && chance rng 1 ->
            able |> List.map (fun id -> act id "gives up" (Yield "enough")), []
        | _ ->
            // An order for one who cannot act comes at times, and is refused.
            world.Party
            |> List.filter (fun id -> List.contains id able || chance rng 5)
            |> List.map (plan rng world foes)
            |> List.unzip
            |> fun (one, other) -> List.concat one, List.concat other

    let lastRound =
        if world.Combat.IsSome then
            CombatOrders.toRepeat (Evolve.fold world (Throws.returned world)) rounds orders
        else
            []

    let play =
        Combat.playRoundAnswered
            None
            []
            (Map.ofList answers)
            (Some difficulty)
            seed
            page
            world
            arriving
            lastRound
            orders
        |> Option.get

    let playedOut = play.Outcome.World

    let context =
        { Decide.unchecked (Rng.forKey seed page "ops") with
            RoundPage = true
            MayStopFighting = Combat.stopCauses playedOut play.Orders play.Outcome.Rolls }

    let resolved, resolvedEvents, _ = Decide.applyOps context playedOut (potions rng world able)
    let closing = Combat.close resolved

    let closing =
        if difficulty = StoryDifficulty.Gentle then
            closing @ Harm.stabiliseDying (Evolve.fold resolved closing)
        else
            closing

    let after = Evolve.fold resolved closing
    let events = play.Outcome.Events @ resolvedEvents @ closing

    let written: Page =
        { ArcTests.blank with
            Number = page
            Round = Some play.Round
            Actions = play.Orders
            Rolls = play.Outcome.Rolls
            Events = events }

    let faults =
        [ yield! Invariants.check world after
          yield! Invariants.checkPage world written
          yield! eventFaults world events
          yield! turnFaults orders play
          yield! worldFaults after
          yield!
              xpFaults
                  (Evolve.fold
                      world
                      (play.Outcome.Events |> List.takeWhile (not << _.IsFightEnded) |> List.filter _.IsFightBegan))
                  after
                  events
          if Evolve.fold world events <> after then
              "the world is not the fold of its events"
          if after.Characters[bound].Hp <> world.Characters[bound].Hp then
              "the bound man is hurt" ]

    let told =
        { Faults =
            told.Faults
            @ (faults
               |> List.map (fun fault -> $"seed {seed}, {difficulty}, page {page}, round {play.Round}: {fault}"))
          Ends =
            told.Ends
            @ (events
               |> List.choose (function
                   | FightEnded ending -> Some(string ending)
                   | _ -> None))
          Unread =
            told.Unread
            @ (match line with
               | Some(Error reason) -> [ reason ]
               | _ -> []) }

    match after.Combat with
    | None -> after, page + 1, told
    | Some _ when play.Round >= longest ->
        after,
        page + 1,
        { told with
            Faults = told.Faults @ [ $"seed {seed}: no end after {longest} rounds" ] }
    | Some _ -> fightOn difficulty seed rng (page + 1) after [] (rounds @ [ play.Orders ]) told

/// An evening: a party and two fights, with a short rest between them at times.
let private evening (seed: int) =
    let rng = Rng.scenarioSeed "many fights" seed |> Rng.seeded
    let difficulty = [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ][seed % 3]
    let seed = uint64 seed

    let fight number (world: World, page, told: Told) =
        if (World.heroes world |> List.exists Sheet.canAct) then
            // Back at the beach, if they fled.
            let world =
                if world.PartyLocation = cave then
                    Evolve.fold world [ PartyMoved(world.Characters[bound].Location, world.Party) ]
                else
                    world

            let ready, foes = withFoes rng number world

            // At times somebody who yielded, fled or was let go in the first fight is among them.
            let back =
                foeNames
                |> List.choose (fun name -> world.Characters.TryFind(CharacterId(name.ToLowerInvariant())))
                |> List.filter (fun foe -> foe.Life = Alive && chance rng 60)
                |> List.truncate (max 0 (8 - world.Party.Length - foes.Length))
                |> List.map _.Id

            let ready =
                back
                |> List.collect (fun id -> [ CharacterMoved(id, world.PartyLocation); AttitudeChanged(id, Hostile) ])
                |> Evolve.fold ready

            let foes = foes @ back

            if chance rng 50 then
                fightOn difficulty seed rng page ready (Combat.startingFoes ready [ foes.Head, Near ]) [] told
            else
                let events, _ =
                    Combat.ambushWith (Some difficulty) seed page ready [ StartFight(foes, chance rng 50, "they come") ]

                fightOn difficulty seed rng (page + 1) (Evolve.fold ready events) [] [] told
        else
            world, page, told

    let rested (world: World, page, told) =
        let events = if chance rng 50 then Rest.restFor 0 rng world ShortRest else []
        Evolve.fold world events, page, told

    let _, _, told = (partyOf rng, 1, nothing) |> fight 1 |> rested |> fight 2
    told

/// The bands that fight: a name, a look and a stat block.
let private bands =
    [ "The Toll-Takers", "Rough-looking men in leather aprons", "bandit"
      "The Canal Watch", "A squad of men in blue coats", "guard"
      "Pack of Wolves", "lean grey shapes", "wolf"
      "Goblins", "small, quick and many", "goblin-warrior"
      "The Rattle-Bones", "A group of dry bones on their feet", "skeleton"
      "Hooded Smuggler", "two hooded figures with a cart", "bandit" ]

/// A party against a band, struck at or striking first; at times with a lone foe beside it.
let private bandFight (seed: int) =
    let rng = Rng.scenarioSeed "a band" seed |> Rng.seeded
    let difficulty = [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ][seed % 3]
    let name, look, block = bands[seed / 3 % bands.Length]
    let seed = uint64 seed

    let world, _ =
        apply
            (partyOf rng)
            [ CreateCharacter
                  { Name = name
                    Pronouns = None
                    Concept = look
                    Visual = look
                    Description = look
                    StatBlock = Some block
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] }
              if chance rng 30 then
                  npc "Grash" (Some "bandit-captain") ]

    let captain = world.Characters.Values |> Seq.filter (fun one -> one.Name = "Grash") |> Seq.toList

    let world = Evolve.fold world (captain |> List.map (fun one -> AttitudeChanged(one.Id, Hostile)))

    let leader = CharacterId(Slug.ofName name)
    let strike = [ act world.Party.Head "strikes" (Attack(leader, None)) ]
    let gathered = Combat.gathering (Some difficulty) seed 1 [] false world strike

    let _, _, told =
        match gathered with
        | _ :: _ when chance rng 50 ->
            let there = Evolve.fold world gathered
            let foes = Combat.startingFoes there [ leader, Close ]
            fightOn difficulty seed rng 1 there foes [] nothing
        | _ ->
            let foes = leader :: (captain |> List.map _.Id)

            let events, _ =
                Combat.ambushGathered (Some difficulty) seed 1 [] "" world [ StartFight(foes, false, "they come") ]

            fightOn difficulty seed rng 2 (Evolve.fold world events) [] [] nothing

    told, (Bands.joining gathered).Length

/// More of them for a search by hand: `RPGGEN_EVENINGS=2000`.
let private evenings =
    System.Environment.GetEnvironmentVariable "RPGGEN_EVENINGS"
    |> Option.ofObj
    |> Option.map int
    |> Option.defaultValue 100

[<Tests>]
let tests =
    testList
        "many fights"
        [ test "what must hold holds after every round" {
              let told = [| 1..evenings |] |> Array.Parallel.map evening |> List.ofArray
              let faults = told |> List.collect _.Faults
              Expect.isEmpty faults (faults |> List.truncate 20 |> String.concat "\n")

              // They end in every way, and each typed line was read.
              let ends = told |> List.collect _.Ends |> List.distinct |> List.sort
              Expect.equal ends [ "Fled"; "PartyFell"; "Routed"; "Surrendered"; "Won" ] "the ways a fight ends"
              Expect.isEmpty (told |> List.collect _.Unread) "typed lines"
          }

          test "and it holds in the fights with a band, which goes one way" {
              let fights = [| 1 .. 2 * evenings |] |> Array.Parallel.map bandFight |> List.ofArray
              let faults = fights |> List.collect (fst >> _.Faults)
              Expect.isEmpty faults (faults |> List.truncate 20 |> String.concat "\n")

              // Some bands come as several, and some alone.
              let sizes = fights |> List.map snd |> List.distinct |> List.sort
              Expect.equal sizes [ 0; 1; 2; 3 ] "how many come beside the leader"
          } ]
