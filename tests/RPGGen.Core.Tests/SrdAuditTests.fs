/// The errors the SRD 5.2.1 audit found (#360, docs/design/srd-audit.md), each with the case that showed it.
module RPGGen.Core.Tests.SrdAuditTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private id = CharacterId

let private scores str dex : AbilityScores =
    { Str = str
      Dex = dex
      Con = 12
      Int = 10
      Wis = 14
      Cha = 14 }

let private pc name classKey abilities skills : Setup.PcSpec =
    { Name = name
      Pronouns = None
      Concept = classKey
      Visual = classKey
      Description = classKey
      Class = classKey
      Abilities = abilities
      Skills = skills
      Expertise = []
      Gear = []
      GoldGp = 5 }

/// Bram the fighter (longsword and Shield), Mira the rogue, Rhea the ranger, Wren the wizard, Lyra the bard, Pell the
/// paladin; a hostile wolf and grey wolf, and a scout with a longbow.
let private party =
    let members =
        [ bram
          mira
          pc "Rhea" "ranger" (scores 12 16) [ Nature; Stealth; Survival ]
          pc "Wren" "wizard" (scores 8 14) [ Arcana; History ]
          pc "Lyra" "bard" (scores 8 14) [ Performance; Persuasion; Insight ]
          pc "Pell" "paladin" (scores 16 10) [ Athletics; Insight ] ]

    let opened =
        Evolve.fold
            Evolve.empty
            (Expect.wantOk (Setup.opening { opening with Party = members }) "a valid party for the audit")

    let built, _ =
        apply opened [ npc "Wolf" (Some "wolf"); npc "Grey Wolf" (Some "wolf"); npc "Scout" (Some "scout") ]

    Evolve.fold built [ for foe in [ "wolf"; "grey-wolf"; "scout" ] -> AttitudeChanged(id foe, Hostile) ]

let private who name (current: World) = current.Characters[id name]
let private set events (current: World) = Evolve.fold current events
let private under condition name = set [ ConditionAdded(id name, condition, None) ]

let private withScores str dex name (current: World) =
    { current with
        Characters =
            current.Characters.Change(
                id name,
                Option.map (fun character ->
                    { character with
                        Abilities =
                            { character.Abilities with
                                Str = str
                                Dex = dex } })
            ) }

/// The character holds this weapon as well (nothing else changes).
let private arm key name (current: World) =
    let item: Item =
        { (current.Items.Values |> Seq.find _.Kind.IsWeapon) with
            Id = ItemId key
            Name = key
            Kind = Weapon key
            Holder = HeldBy(id name) }

    { current with
        Items = current.Items.Add(item.Id, item) }

let private withoutShield (current: World) =
    { current with
        Items =
            current.Items
            |> Map.filter (fun _ item ->
                match item.Kind with
                | Armor key -> key <> "shield"
                | _ -> true) }

let private line key name (current: World) = Sheet.attackWith current (who name current) (Some(ItemId key))

let private fight zones (current: World) =
    let foes =
        zones
        |> List.map (fun (name, zone) ->
            { Id = id name
              Side = FoeSide
              Initiative = 5
              Zone = Some zone })

    let members =
        current.Party
        |> List.map (fun member' ->
            { Id = member'
              Side = PartySide
              Initiative = 15
              Zone = None })

    set
        [ FightBegan
              { Round = 1
                Order = members @ foes
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]
        current

let private strike rolls name target weapon (current: World) =
    Mechanics.strike
        (Rng.fixedRolls rolls)
        current
        (who name current)
        (who target current)
        (weapon |> Option.map ItemId)
        []
    |> Result.map fst

/// The Advantage an attack was rolled with, and whether it was a Critical Hit.
let private rolled result =
    match result with
    | Ok(Attacked(_, _, _, d20, _, _, critical, _)) -> d20.Advantage, critical
    | other -> failtestf "not an attack: %A" other

let private order name kind : PlannedAction =
    { Actor = id name
      Intent = $"{name} acts against the wolf"
      Kind = kind }

let private round (rolls: (string * int list) list) dodging orders (current: World) =
    let streams = rolls |> List.map (fun (name, faces) -> id name, Rng.fixedRolls faces) |> Map.ofList

    Round.round (fun who -> streams[who]) dodging current orders

/// One party member's order, with everyone else on guard and the wolf waiting.
let private alone name rolls kind (current: World) =
    let guards =
        current.Party
        |> List.filter ((<>) (id name))
        |> List.map (fun member' ->
            { Actor = member'
              Intent = "waits"
              Kind = NoRoll "waits" })

    let foes =
        (current.Combat |> Option.get).Order
        |> List.filter (fun combatant -> combatant.Side = FoeSide)
        |> List.map (fun combatant ->
            { Actor = combatant.Id
              Intent = "waits"
              Kind = NoRoll "waits" })

    round
        [ for combatant in (current.Combat |> Option.get).Order ->
              (Id.character combatant.Id, (if combatant.Id = id name then rolls else [])) ]
        Set.empty
        (order name kind :: guards @ foes)
        current

let private weaponTests =
    testList
        "weapons"
        [ test "a Versatile weapon rolls its two-handed die when no Shield is equipped" {
              let twoHanded =
                  [ "quarterstaff", 8
                    "spear", 8
                    "battleaxe", 10
                    "longsword", 10
                    "trident", 10
                    "warhammer", 10
                    "war-pick", 10 ]

              for key, sides in twoHanded do
                  let armed = party |> arm key "bram"
                  Expect.equal (line key "bram" armed).Damage.Sides (sides - 2) $"{key} beside the Shield"
                  Expect.equal (line key "bram" (withoutShield armed)).Damage.Sides sides $"{key} in two hands"

              Expect.equal
                  (Srd.weapons
                   |> List.filter (_.Properties >> List.contains "versatile")
                   |> List.map _.Key
                   |> Set.ofList)
                  (twoHanded |> List.map fst |> Set.ofList)
                  "the SRD's seven"
          }

          test "a Heavy weapon has Disadvantage in hands with a score under 13" {
              let advantage key str dex =
                  party
                  |> arm key "bram"
                  |> withScores str dex "bram"
                  |> strike [ 15; 14; 1; 1; 1 ] "bram" "wolf" (Some key)
                  |> rolled
                  |> fst

              Expect.equal (advantage "greataxe" 12 18) Disadvantage "Strength 12"
              Expect.equal (advantage "greataxe" 13 8) Normal "Strength 13"
              Expect.equal (advantage "longbow" 18 12) Disadvantage "Dexterity 12"
              Expect.equal (advantage "longbow" 8 13) Normal "Dexterity 13"
              Expect.equal (advantage "longsword" 8 8) Normal "not Heavy"
          }

          test "a Dart uses the better of Strength and Dexterity; a Blowgun adds neither" {
              let strong = party |> arm "dart" "bram" |> withScores 18 10 "bram"
              Expect.equal (line "dart" "bram" strong).Damage.Bonus 4 "Strength 18"

              Expect.equal
                  (line "blowgun" "mira" (party |> arm "blowgun" "mira")).Damage
                  { Count = 0; Sides = 1; Bonus = 1 }
                  "1 Piercing"
          } ]

let private closeQuartersTests =
    testList
        "close quarters"
        [ test "a ranged attack is hampered only by a Close enemy that can see and act" {
              let shot change =
                  party
                  |> arm "shortbow" "mira"
                  |> fight [ "grey-wolf", Close; "wolf", Near ]
                  |> change
                  |> strike [ 15; 14; 1 ] "mira" "wolf" (Some "shortbow")
                  |> rolled
                  |> fst

              Expect.equal (shot (fun current -> current)) Disadvantage "a wolf stands Close"
              Expect.equal (shot (under Stunned "grey-wolf")) Normal "it is Stunned"
              Expect.equal (shot (under Blinded "grey-wolf")) Normal "it is Blinded"
              Expect.equal (shot (set [ AttitudeChanged(id "grey-wolf", Indifferent) ])) Normal "it yielded"
              Expect.equal (shot (under Invisible "mira")) Advantage "it cannot see her"
          }

          test "a ranged spell attack is hampered in the same way, and a melee one is not" {
              let cast spell zone =
                  let outcome =
                      party
                      |> fight [ "wolf", zone ]
                      |> alone "wren" [ 15; 14; 1; 1 ] (Cast(SpellId spell, [ id "wolf" ]))

                  outcome.Rolls |> List.find _.IsAttacked |> Ok |> rolled |> fst

              Expect.equal (cast "fire-bolt" Close) Disadvantage "Close"
              Expect.equal (cast "fire-bolt" Near) Normal "Near"
          }

          test "within 5 feet is by zone: an arrow at a Close, Prone or Unconscious foe" {
              let shot condition zone =
                  party
                  |> arm "shortbow" "mira"
                  |> fight [ "wolf", zone ]
                  |> under condition "wolf"
                  // Unable to act, it hampers nobody.
                  |> under Stunned "wolf"
                  |> strike [ 15; 14; 1; 1 ] "mira" "wolf" (Some "shortbow")
                  |> rolled

              Expect.equal (shot Prone Close) (Advantage, false) "Prone and Close"
              Expect.equal (shot Prone Near) (Normal, false) "Prone and Near: cancelled"
              Expect.equal (shot Paralyzed Close) (Advantage, true) "a Critical Hit within 5 feet"
              Expect.equal (shot Paralyzed Near) (Advantage, false) "not beyond"
          }

          test "Sneak Attack holds when Advantage and Disadvantage cancelled and an ally is beside the target" {
              let current =
                  party
                  |> arm "shortsword" "mira"
                  |> fight [ "wolf", Close ]
                  |> under Poisoned "mira"
                  |> under Stunned "wolf"

              // d20 15 hits; the sword's 3; the Sneak Attack's 4.
              match strike [ 15; 3; 4 ] "mira" "wolf" (Some "shortsword") current with
              | Ok(Attacked(_, _, _, d20, _, true, _, damage)) ->
                  Expect.equal d20.Advantage Normal "cancelled"
                  Expect.equal damage (3 + 4 + Sheet.modifier (who "mira" current) Dexterity) "both dice"
              | other -> failtestf "%A" other
          } ]

let private conditionTests =
    testList
        "conditions"
        [ test "a Petrified creature takes half of any damage, before Vulnerability" {
              let taken kind (character: Character) =
                  Harm.damage character 9 kind "a test"
                  |> List.pick (function
                      | Damaged(_, amount, _, _, _) -> Some amount
                      | _ -> None)

              Expect.equal (taken Cold (party |> under Petrified "bram" |> who "bram")) 4 "9 halved, rounded down"
              Expect.equal (taken Cold (who "bram" party)) 9 "not otherwise"
          }

          test "two Resistances halve once: a creature's own (#367) and Petrified's" {
              let ooze =
                  { who "wolf" party with
                      StatBlock = Some "gray-ooze" }

              let stone =
                  { ooze with
                      Conditions = ooze.Conditions.Add(Petrified, None) }

              let taken kind amount (character: Character) =
                  Harm.damage character amount kind "a test"
                  |> List.pick (function
                      | Damaged(_, amount, _, reason, _) -> Some(amount, reason.Contains "half harm")
                      | _ -> None)

              Expect.equal (taken Cold 9 ooze) (4, true) "its own"
              Expect.equal (taken Cold 9 stone) (4, true) "both"
              Expect.equal (taken Thunder 9 stone) (4, false) "Petrified alone"
              Expect.equal (taken Cold 1 ooze) (0, false) "nothing left"
          }

          test "a held creature stays Prone; one that is free stands up" {
              let prone = party |> under Prone "bram"

              Expect.equal
                  (Mechanics.standUp (who "bram" prone) (NoRoll "acts"))
                  [ ConditionRemoved(id "bram", Prone) ]
                  "free"

              for hold in [ Grappled; Restrained ] do
                  Expect.isEmpty
                      (Mechanics.standUp (prone |> under hold "bram" |> who "bram") (NoRoll "acts"))
                      $"{hold}"
          }

          test "a Dodge does nothing for one who is held, and hampers spell attacks" {
              let bite change =
                  let outcome =
                      party
                      |> fight [ "wolf", Close ]
                      |> change
                      |> round
                          [ for name in [ "bram"; "mira"; "rhea"; "wren"; "lyra"; "pell"; "wolf" ] ->
                                name, (if name = "wolf" then [ 15; 14; 1; 1 ] else []) ]
                          Set.empty
                          [ yield order "bram" (Dodge "on guard")
                            for name in [ "mira"; "rhea"; "wren"; "lyra"; "pell" ] -> order name (NoRoll "waits")
                            yield order "wolf" (Attack(id "bram", None)) ]

                  outcome.Rolls |> List.find _.IsAttacked |> Ok |> rolled |> fst

              Expect.equal (bite (fun current -> current)) Disadvantage "he dodges"
              Expect.equal (bite (under Grappled "bram")) Normal "Speed 0"

              Expect.equal (bite (under Blinded "bram")) Advantage "he cannot see it, and is easier to hit"

              let bolt dodging =
                  let current = party |> fight [ "wolf", Near ]

                  match
                      Mechanics.castSpell
                          dodging
                          (Rng.fixedRolls [ 15; 14; 1 ])
                          current
                          (who "wren" current)
                          { Actor = id "wren"
                            Intent = "fire at the wolf"
                            Kind = Cast(SpellId "fire-bolt", [ id "wolf" ]) }
                          (fun _ -> false)
                          (SpellId "fire-bolt")
                          [ id "wolf" ]
                  with
                  | Ok(rolls, _) -> rolls |> List.head |> Ok |> rolled |> fst
                  | Error reason -> failtest reason

              Expect.equal (bolt (Set.singleton (id "wolf"))) Disadvantage "a dodging target"
              Expect.equal (bolt Set.empty) Normal "one that is not"
          }

          test "a foe that is held cannot run when it breaks" {
              // The wolf goes from full HP to 1: bloodied, and the save (a 1) fails.
              let broken change =
                  let before = party |> fight [ "wolf", Close ] |> change
                  let wolf = who "wolf" before
                  let after = before |> set (Harm.damage wolf (wolf.Hp.Current - 1) Slashing "a test")

                  let _, events = FoeAi.moraleWith None (fun _ -> Rng.seeded 1UL) [] before after

                  events
                  |> List.exists (function
                      | CombatantLeft _ -> true
                      | _ -> false)

              Expect.isFalse (broken (under Grappled "wolf")) "Grappled"
          }

          test "initiative: Disadvantage for one who cannot act, Advantage for the Invisible, each foe by itself" {
              let entrants =
                  [ "bram", PartySide; "wolf", FoeSide; "grey-wolf", FoeSide ]
                  |> List.map (fun (name, side) ->
                      { Id = id name
                        Side = side
                        Zone = (if side = FoeSide then Some Near else None) }
                      : Entrant)

              let advantageOf change =
                  let _, rolls =
                      Initiative.rollInitiative (fun _ -> Rng.fixedRolls [ 10; 12 ]) (change party) false entrants

                  fun name ->
                      rolls
                      |> List.pick (function
                          | Initiative(members, d20, _) when members |> List.contains (id name) ->
                              Some(d20.Advantage, members.Length)
                          | _ -> None)

              let plain = advantageOf (fun current -> current)
              Expect.equal (plain "wolf") (Normal, 2) "the wolves share a roll"
              let stunned = advantageOf (under Stunned "wolf")
              Expect.equal (stunned "wolf") (Disadvantage, 1) "Stunned"
              Expect.equal (stunned "grey-wolf") (Normal, 1) "the other as before"
              Expect.equal (advantageOf (under Invisible "bram") "bram") (Advantage, 1) "Invisible"
          }

          test "a fall that does no damage leaves nobody Prone" {
              // Raging, a 1 on the d6 is halved to 0.
              let raging =
                  party
                  |> set
                      [ FeatureStarted(
                            id "bram",
                            { Feature = Raging
                              Ends = None
                              EndsAfterRound = None }
                        ) ]

              let falls roll =
                  let _, events, _ = Decide.applyOps (ctx [ roll ]) raging [ Fall(id "bram", 10, "a drop") ]
                  events |> List.contains (ConditionAdded(id "bram", Prone, None))

              Expect.isFalse (falls 1) "0 damage"
              Expect.isTrue (falls 2) "1 damage"
          } ]

let private roundTests =
    testList
        "rounds"
        [ test "a shove moves in from Near, and from Far only closes" {
              let shove zone =
                  party
                  |> fight [ "wolf", zone ]
                  |> alone "bram" [ 1; 20 ] (Contest(SkillCheck Athletics, id "wolf", SkillCheck Athletics))

              let close = ZoneChanged(id "wolf", Close)
              let near = shove Near
              Expect.isTrue near.Rolls.Head.IsContested "he shoves"
              Expect.contains near.Events close "from beside it"
              let far = shove Far
              Expect.contains far.Rolls (Closed(id "bram", id "wolf", Near)) "too far"
              Expect.isFalse (far.Rolls |> List.exists _.IsContested) "no contest yet"
              Expect.isFalse ((shove Close).Events |> List.contains close) "there already"
          }

          test "a hero healed earlier in the round acts: on their feet and on guard, not 'no order'" {
              let bram = who "bram" party

              let current =
                  party |> set (Harm.damage bram bram.Hp.Current Slashing "a test") |> fight [ "wolf", Near ]

              // Lyra comes before Bram.
              let current =
                  { current with
                      Combat =
                          current.Combat
                          |> Option.map (fun combat ->
                              { combat with
                                  Order =
                                      combat.Order
                                      |> List.sortBy (fun combatant -> if combatant.Id = id "lyra" then 0 else 1) }) }

              Expect.equal (who "bram" current).Life Down "he is down"

              let outcome =
                  round
                      [ for name in [ "bram"; "mira"; "rhea"; "wren"; "lyra"; "pell"; "wolf" ] ->
                            name, (if name = "lyra" then [ 4; 4 ] else []) ]
                      Set.empty
                      [ yield order "lyra" (Cast(SpellId "healing-word", [ id "bram" ]))
                        for name in [ "mira"; "rhea"; "wren"; "pell"; "wolf" ] -> order name (NoRoll "waits") ]
                      current

              Expect.contains outcome.Rolls (Unrolled(id "bram")) "he acts"
              Expect.isFalse (outcome.Rolls |> List.contains (Skipped(id "bram", "no order"))) "no lost turn"
              Expect.contains outcome.Events (ConditionRemoved(id "bram", Prone)) "he stands up"

              Expect.equal
                  (outcome.Added |> List.map (fun added -> added.Actor, added.Kind.IsDodge))
                  [ id "bram", true ]
                  "code's order, for the page"
          } ]

let private knows spell name (current: World) =
    { current with
        Characters =
            current.Characters.Change(
                id name,
                Option.map (fun character ->
                    { character with
                        Spells = character.Spells |> Option.defaultValue Set.empty |> Set.add spell |> Some })
            ) }

let private startTests =
    let armed = party |> arm "longbow" "rhea" |> arm "longsword" "bram"

    let opened current orders = Combat.partyAttacks 7UL 3 current orders |> Combat.startingFoes current |> Map.ofList

    let shot = order "rhea" (Attack(id "wolf", Some(ItemId "longbow")))
    let cut target = order "bram" (Attack(id target, Some(ItemId "longsword")))

    testList
        "where a fight starts"
        [ test "a foe that is only shot at starts Near, one struck starts Close" {
              Expect.equal (opened armed [ shot ]).[id "wolf"] Near "shot at"
              Expect.equal (opened armed [ cut "wolf" ]).[id "wolf"] Close "struck"
              Expect.equal (opened armed [ shot; cut "wolf" ]).[id "wolf"] Close "shot at and struck"
              let both = opened armed [ shot; cut "grey-wolf" ]
              Expect.equal (both[id "wolf"], both[id "grey-wolf"]) (Near, Close) "each by what was done to it"
          }

          test "a spell from a distance starts it Near; a touch or a cone from the caster's hands, Close" {
              let zone spell =
                  let current = party |> knows spell "wren"
                  (opened current [ order "wren" (Cast(SpellId spell, [ id "wolf" ])) ]).[id "wolf"]

              Expect.equal (zone "fire-bolt") Near "120 feet"
              Expect.equal (zone "sacred-flame") Near "a save, 60 feet"
              Expect.equal (zone "shocking-grasp") Close "a touch"
              Expect.equal (zone "burning-hands") Close "a cone from the caster"
          }

          test "a refused blow brings nobody close" {
              Expect.equal (opened armed [ shot; order "bram" (Attack(id "mira", None)) ]).[id "wolf"] Near ""
          }

          test "the opening shot has no Disadvantage, and the foe still moves in and bites in round 1" {
              let foes = Combat.partyAttacks 7UL 3 armed [ shot ] |> Combat.startingFoes armed

              let alone = foes |> List.filter (fun (foe, _) -> foe = id "wolf")

              let plays =
                  [ for seed in 1UL .. 40UL ->
                        Combat.playRoundWith None seed 3 armed alone [] [ shot ] |> Option.get |> _.Outcome ]

              let attacks who (outcome: RoundOutcome) =
                  outcome.Rolls
                  |> List.choose (function
                      | Attacked(attacker, _, _, d20, _, _, _, _) when attacker = id who -> Some d20.Advantage
                      | _ -> None)

              // Before the wolf's turn it is Near; once it has moved in, a shot is hampered as the rules say.
              for outcome in plays do
                  let movedFirst =
                      outcome.Rolls
                      |> List.choose (function
                          | Attacked(attacker, _, _, _, _, _, _, _) -> Some attacker
                          | _ -> None)
                      |> List.tryHead
                          =
                          Some(id "wolf")

                  // A bite may fell her before she shoots.
                  if outcome.World.Characters[id "rhea"].Life = Alive then
                      Expect.equal (attacks "rhea" outcome) [ (if movedFirst then Disadvantage else Normal) ] "the shot"

                  if outcome.World.Characters[id "wolf"].Life = Alive then
                      Expect.hasLength (attacks "wolf" outcome) 1 "it bites in the round it closes in"

                  Expect.isFalse (outcome.Rolls |> List.exists _.IsClosed) "no turn is lost to closing in"
          } ]

let private paid (events: Event list) =
    events
    |> List.sumBy (function
        | XpGained(who, amount) when who = id "mira" -> amount
        | _ -> 0)

let private killed name = set [ LifeChanged(id name, Dead) ]
let private calmed name = set [ AttitudeChanged(id name, Indifferent) ]
let private angered name = set [ AttitudeChanged(id name, Hostile) ]

/// Six members share a wolf's 50 XP: 8 each.
let private xpTests =
    let closed current =
        let events = Combat.close current
        paid events, set events current

    testList
        "XP for foes, once each"
        [ test "a foe that yielded is paid for once, however often it is beaten" {
              let first, after = party |> fight [ "wolf", Close ] |> calmed "wolf" |> closed
              Expect.equal first 8 "it yielded"

              let again, after = after |> angered "wolf" |> fight [ "wolf", Close ] |> killed "wolf" |> closed
              Expect.equal again 0 "killed later: paid already"
              Expect.isNone after.Combat "that fight ends all the same"
          }

          test "a foe that fled is paid for once; one new beside it still pays" {
              let gone = [ CombatantLeft(id "wolf", LeftHow.Fled) ]
              let first, after = party |> fight [ "wolf", Close ] |> set gone |> closed
              Expect.equal first 8 "it fled"

              let both = [ "wolf", Close; "grey-wolf", Close ]
              let again, _ = after |> fight both |> killed "wolf" |> killed "grey-wolf" |> closed
              Expect.equal again 8 "the grey wolf alone"
          }

          test "a foe calmed outside a fight is paid for once, and the model's award does not fill the gap" {
              let success =
                  [ Checked(
                        id "mira",
                        SkillCheck Persuasion,
                        10,
                        { Faces = [ 15 ]
                          Kept = 15
                          Modifier = 0
                          Total = 15
                          Advantage = Normal },
                        true
                    ) ]

              let calm before =
                  Rulings.applyPaying
                      (ctx [])
                      before
                      before
                      success
                      [ SetAttitude(id "wolf", Indifferent); AwardXp("a calm word", XpAward.Moderate) ]

              let first = calm party
              Expect.equal (paid first.OvercomeXp) 8 "calmed"
              let again = calm (angered "wolf" first.World)
              Expect.equal (paid (again.Events @ again.OvercomeXp)) 0 "calmed again"
              Expect.hasLength again.XpDropped 1 "the award is dropped"
          }

          test "a party that falls or yields has the XP for the foes it beat first, not for those still up" {
              let halfWon = party |> fight [ "wolf", Close; "grey-wolf", Close ] |> killed "wolf"

              let fallen = halfWon |> set [ for who in halfWon.Party -> LifeChanged(who, Down) ]

              let events = Combat.close fallen
              Expect.contains events (FightEnded FightEnd.PartyFell) "it fell"
              Expect.equal (paid events) 8 "one wolf"

              let gaveUp =
                  round
                      [ for who in (halfWon.Combat |> Option.get).Order -> Id.character who.Id, [] ]
                      Set.empty
                      [ for who in halfWon.Party -> order (Id.character who) (Yield "yields") ]
                      halfWon

              Expect.contains gaveUp.Events (FightEnded FightEnd.Surrendered) "it yielded"
              Expect.equal (paid gaveUp.Events) 8 "one wolf"
          }

          test "a party that flees has the XP for the foe it beat first" {
              let cave = LocationId "ledge-cave"

              let current, _ =
                  apply
                      party
                      [ CreateLocation
                            { Name = "Ledge Cave"
                              Description = "a dry cave"
                              Visual = "dark cave mouth"
                              ConnectTo = Some(Place "here")
                              WayThere = "up the slick rock"
                              WayBack = "down to the beach"
                              PartyEntersNow = false } ]

              let halfWon = current |> fight [ "wolf", Close; "grey-wolf", Near ] |> killed "wolf"

              let fled =
                  round
                      [ for who in (halfWon.Combat |> Option.get).Order ->
                            Id.character who.Id, (if who.Id = id "grey-wolf" then [ 1; 1 ] else []) ]
                      Set.empty
                      [ yield! [ for who in halfWon.Party -> order (Id.character who) (Flee cave) ]
                        order "grey-wolf" (NoRoll "waits") ]
                      halfWon

              Expect.contains fled.Events (FightEnded FightEnd.Fled) "it fled"
              Expect.equal (paid fled.Events) 8 "one wolf"
          } ]

let private inspired name =
    set
        [ FeatureStarted(
              id name,
              { Feature = Inspired(6, id "lyra")
                Ends = None
                EndsAfterRound = None }
          ) ]

let private featureTests =
    testList
        "features and spells"
        [ test "Revivify is refused with a reason and keeps its slot: nothing brings back the dead" {
              let slot = Spellcasting.slotPool 3

              let current =
                  party
                  |> knows "revivify" "wren"
                  |> set
                      [ ResourceGranted(
                            id "wren",
                            slot,
                            { Current = 1
                              Max = 1
                              Recharge = OnLongRest }
                        ) ]
                  |> killed "bram"

              let outcome =
                  Mechanics.run (Rng.fixedRolls []) current [ order "wren" (Cast(SpellId "revivify", [ id "bram" ])) ]

              Expect.equal
                  outcome.Rolls
                  [ Refused(id "wren", "no Revivify is cast: the dead cannot be called back") ]
                  "why"

              Expect.isEmpty outcome.Events "no slot spent, and Bram is as he was"
          }

          test "a lost contest spends the Bardic Inspiration die, won or not" {
              let contest rolls current =
                  Mechanics.rollContest
                      (Rng.fixedRolls rolls)
                      current
                      (who "bram" current)
                      (SkillCheck Athletics)
                      (who "wolf" current)
                      (SkillCheck Athletics)
                      Normal

              let wins roll =
                  match roll with
                  | Contested(_, _, _, _, won) -> won
                  | other -> failtestf "%A" other

              let holding = party |> inspired "bram"

              let gap =
                  Sheet.checkBonus (who "bram" party) (SkillCheck Athletics)
                  - Sheet.checkBonus (who "wolf" party) (SkillCheck Athletics)
              // The wolf ties Bram's total: a loss, and any number on the die wins it.
              let raised, spent = contest [ 5; 5 + gap; 1 ] holding
              Expect.isTrue (wins raised) "a tie beaten by 1"
              Expect.equal spent.Length 1 "the die is spent"

              let lost, spent = contest [ 1; 20; 6 ] holding
              Expect.isFalse (wins lost) "still lost"
              Expect.equal spent.Length 1 "and spent"

              let _, none = contest [ 1; 20 ] party
              Expect.isEmpty none "no die, no roll"
          }

          test "an unconscious ally cannot be inspired" {
              let result =
                  UseFeature.useFeature
                      (Rng.fixedRolls [])
                      (party |> under Unconscious "bram")
                      { User = id "lyra"
                        Use = UseFeature.FeatureUse.BardicInspiration(id "bram") }

              Expect.isError result "he hears nothing"
          }

          test "Favored Enemy casts Hunter's Mark without a slot, then slots pay" {
              let pool = Features.Pools.favoredEnemy

              let cast current =
                  let spent =
                      Mechanics.castSpell
                          Set.empty
                          (Rng.fixedRolls [])
                          current
                          (who "rhea" current)
                          { Actor = id "rhea"
                            Intent = "marks the wolf"
                            Kind = Cast(SpellId "hunters-mark", [ id "wolf" ]) }
                          (fun _ -> false)
                          (SpellId "hunters-mark")
                          [ id "wolf" ]
                      |> fun result -> Expect.wantOk result "she casts it"
                      |> snd

                  set spent current

              let left name (current: World) = (who "rhea" current).Resources[name].Current

              let slots = Spellcasting.slotPool 1
              let once = cast party
              Expect.equal (left pool once, left slots once) (1, left slots party) "a use, no slot"
              let twice = cast once
              Expect.equal (left pool twice, left slots twice) (0, left slots party) "the last use"
              let third = cast twice
              Expect.equal (left pool third, left slots third) (0, left slots party - 1) "then a slot"
          }

          test "a spell of Range Self that acts on others may name them" {
              let targets key = Spells.tryFind key |> Option.map _.Targets

              for key in [ "pass-without-trace"; "gust-of-wind"; "tiny-hut"; "goodberry"; "speak-with-plants" ] do
                  Expect.equal (targets key) (Some Spells.Area) key

              Expect.equal (targets "detect-thoughts") (Some(Spells.Creatures 1)) "one mind"
              Expect.equal (targets "false-life") (Some Spells.SelfOnly) "the caster's own"
          }

          test "a spell with a casting time of a minute or more is refused in a fight" {
              let knowing =
                  { party with
                      Characters =
                          party.Characters.Change(
                              id "wren",
                              Option.map (fun wren ->
                                  { wren with
                                      Spells = wren.Spells |> Option.map (Set.add "mending") })
                          ) }

              let cast current =
                  CastSpell.cast
                      (Rng.fixedRolls [])
                      current
                      { Caster = id "wren"
                        Spell = "mending"
                        SlotLevel = None
                        Targets = [] }

              Expect.isOk (cast knowing) "in quiet"
              Expect.isError (cast (knowing |> fight [ "wolf", Near ])) "not in a round"
          } ]

/// The orders when the player orders everything that is asked about (#614).
let private withAll (current: World) (words: string) (orders: PlannedAction list) =
    let rec add asked orders =
        match BonusActs.next current words asked orders with
        | None -> orders
        | Some opening -> add ((opening.Hero, opening.Asked) :: asked) opening.Orders

    add [] orders

/// A spell of a Bonus Action and the act beside it (#610, docs/design/bonus-acts.md).
let private besideTests =
    let armed =
        party
        |> arm "longbow" "rhea"
        |> knows "eldritch-blast" "wren"
        |> knows "hex" "wren"
        |> knows "healing-word" "lyra"
        |> fight [ "wolf", Near; "scout", Near ]

    let shot = order "rhea" (Attack(id "wolf", Some(ItemId "longbow")))
    let mark = Cast(SpellId "hunters-mark", [ id "wolf" ])
    let kinds words orders = withAll armed words orders |> List.map _.Kind
    let quiet names = [ for name in names -> order name (NoRoll "waits") ]

    let stream name faces =
        [ for one in [ "bram"; "mira"; "rhea"; "wren"; "lyra"; "pell"; "wolf"; "scout" ] ->
              one, (if one = name then faces else []) ]

    testList
        "a spell beside a blow"
        [ test "the words give the shot its Hunter's Mark" {
              for words in
                  [ "I mark the wolf and shoot it"
                    "Rhea marks the wolf and shoots it"
                    "Rhea casts hunters mark on the wolf, then shoots"
                    "Pell guards Mira while Rhea marks it and shoots" ] do
                  Expect.equal (kinds words [ shot ]) [ mark; shot.Kind ] words
          }

          test "words with no name of it, a quote and another hero's words ask nothing" {
              for words in
                  [ "Rhea shoots the wolf"
                    "Rhea marks the trail with a cut and shoots the wolf"
                    "Rhea shoots the wolf while Pell marks the scout"
                    "\"Cast hunter's mark on the wolf!\" Rhea shoots it" ] do
                  Expect.equal (kinds words [ shot ]) [ shot.Kind ] words
          }

          test "nothing is added that Core would refuse, nor to a hero with two acts or a mark held" {
              let words = "Rhea marks the wolf and shoots it"

              let spent =
                  armed
                  |> set [ for pool in who ("rhea") armed |> _.Resources.Keys -> ResourceSet(id "rhea", pool, 0) ]

              Expect.equal (withAll spent words [ shot ]) [ shot ] "no slot and no free use"
              let two = [ shot; order "rhea" (Dodge "waits") ]
              Expect.equal (withAll armed words two) two "two acts"

              let held =
                  (Mechanics.castSpell
                      Set.empty
                      (Rng.fixedRolls [])
                      armed
                      (who "rhea" armed)
                      (order "rhea" mark)
                      (fun _ -> false)
                      (SpellId "hunters-mark")
                      [ id "wolf" ]
                   |> fun cast -> Expect.wantOk cast "marked")
                  |> snd

              Expect.equal (withAll (set held armed) words [ shot ]) [ shot ] "marked already"
          }

          test "the spell alone gets the blow of the words, at the marked one or the one named" {
              let marking = order "rhea" mark
              let bow = AttackChoice.offeredWeapons armed (who "rhea" armed) |> List.map _.Id

              let struck words =
                  match kinds words [ marking ] with
                  | [ spell; Attack(foe, _) ] when spell = mark -> Some foe
                  | [ _ ] -> None
                  | other -> failtestf "%A" other

              Expect.isNonEmpty bow "she is armed"
              Expect.equal (struck "Rhea marks the wolf and shoots it") (Some(id "wolf")) "it"
              Expect.equal (struck "Rhea marks the wolf and shoots the scout") (Some(id "scout")) "the other"

              for words in [ "Rhea marks the wolf"; "Rhea marks the wolf while Bram strikes it" ] do
                  Expect.equal (struck words) None words
          }

          test "a false refusal or an easy check gives way to the spell of the words; a true refusal stands" {
              let refusal reason = order "wren" (Impossible reason)
              let hex = Cast(SpellId "hex", [ id "wolf" ])
              let blast = Cast(SpellId "eldritch-blast", [ id "wolf" ])
              let two = "Wren cannot cast two spells in one round"

              Expect.equal (kinds "Wren hexes the wolf and blasts it" [ refusal two ]) [ hex; blast ] "both"
              Expect.equal (kinds "Wren hexes the wolf and steps back" [ refusal two ]) [ hex ] "the spell alone"
              let flight = refusal "nobody can fly here"

              Expect.equal
                  (kinds "Wren hexes the wolf and flies away" [ flight ])
                  [ flight.Kind ]
                  "about something else"

              let words = "Wren hexes the wolf and blasts it"

              let spent =
                  armed |> set [ for pool in (who "wren" armed).Resources.Keys -> ResourceSet(id "wren", pool, 0) ]

              Expect.equal (withAll spent words [ refusal two ]) [ refusal two ] "no slot"

              Expect.equal
                  (kinds "Mira hexes the wolf" [ order "mira" (Impossible two) ])
                  [ Impossible two ]
                  "not known"

              let tend = order "lyra" (Check("tending", SkillCheck Medicine, Easy, Normal, None))
              let cut = order "lyra" (Attack(id "wolf", None))
              let mend = Cast(SpellId "healing-word", [ id "bram" ])

              Expect.equal
                  (kinds "Lyra: healing word for Bram, rapier for the wolf" [ tend; cut ])
                  [ mend; cut.Kind ]
                  "a check"

              Expect.equal
                  (kinds "Lyra binds Bram's wounds and stabs the wolf" [ tend; cut ])
                  [ tend.Kind; cut.Kind ]
                  "no spell"
          }

          test "a refusal stands unless it is for the count of acts or a lack, and two make one cast" {
              let refusal reason = order "wren" (Impossible reason)
              let hex = Cast(SpellId "hex", [ id "wolf" ])
              let twice () = refusal "Wren cannot cast two spells in one round"
              Expect.equal (kinds "Wren hexes the wolf and steps back" [ twice (); twice () ]) [ hex ] "once"
              let higher = refusal "Wren cannot cast Disintegrate yet (a level 6 spell)"
              Expect.equal (kinds "Wren casts Disintegrate, then hexes the wolf" [ higher ]) [ higher.Kind ] "true"

              let long =
                  refusal "He cannot cast a spell and dodge: the player's command to keep his shield up is one order"

              Expect.equal
                  (kinds "Wren hexes the wolf and keeps low" [ long ])
                  [ hex ]
                  "a command and a shield are no spells here"

              let gagged = refusal "Wren cannot cast spells while his mouth is gagged"
              Expect.equal (kinds "Wren hexes the wolf" [ gagged ]) [ gagged.Kind ] "gagged"
              let lacking = refusal "Wren does not have the hex spell"
              Expect.equal (kinds "Wren hexes the wolf" [ lacking ]) [ hex ] "he has it"

              Expect.equal
                  (kinds "Wren hexes the scout beside the wolf and blasts it" [ twice () ])
                  [ Cast(SpellId "hex", [ id "scout" ]); Cast(SpellId "eldritch-blast", [ id "scout" ]) ]
                  "the foe named first"
          }

          test "added once: a second look, after a kick became a blow (#613), adds nothing twice" {
              let words = "Rhea marks the wolf and kicks it"
              let kick = order "rhea" (Attack(id "wolf", None))
              let once = withAll armed words [ kick ]
              Expect.equal (once |> List.map _.Kind) [ mark; kick.Kind ] "the mark and the kick"
              Expect.equal (withAll armed words once) once "the same"
          }

          test "a spell for somebody who is not here goes to nobody else" {
              let cut = order "wren" (Attack(id "wolf", None))

              for words in
                  [ "Wren casts hex on the dragon and hits the wolf"; "Wren hexes the dragon and hits the wolf" ] do
                  Expect.equal (kinds words [ cut ]) [ cut.Kind ] words

              let holy = armed |> knows "shield-of-faith" "lyra"
              let stab = order "lyra" (Attack(id "wolf", None))

              Expect.equal
                  (withAll holy "Lyra casts shield of faith on the smith and stabs the wolf" [ stab ])
                  [ stab ]
                  "a stranger"

              Expect.hasLength (withAll holy "Lyra casts shield of faith and stabs the wolf" [ stab ]) 2 "herself"
          }

          test "each goes at the foe of its own words, and in doubt nothing is added (the second reader's lines)" {
              let blow who foe = order who (Attack(id foe, None))
              let hexed foe = Cast(SpellId "hex", [ id foe ])
              let marked foe = Cast(SpellId "hunters-mark", [ id foe ])
              let stab = blow "wren" "scout"

              for words, given, added in
                  [ "Wren curses the wolf with a hex and stabs the scout", stab, hexed "wolf"
                    "Rhea marks the wolf beside the scout and shoots the scout", blow "rhea" "scout", marked "wolf"
                    "Rhea marks the wolf beside Bram and shoots it", shot, marked "wolf"
                    "Rhea shoots the wolf while she marks it", shot, marked "wolf"
                    "Wren puts a hex on his heart and stabs him", stab, hexed "scout" ] do
                  Expect.equal (kinds words [ given ]) [ added; given.Kind ] words

              let hex = order "wren" (hexed "wolf")

              Expect.equal
                  (kinds "Wren hexes the wolf and hits the scout with an eldritch blast" [ hex ])
                  [ hex.Kind; Cast(SpellId "eldritch-blast", [ id "scout" ]) ]
                  "the blast at the other"

              let mend = order "lyra" (Cast(SpellId "healing-word", [ id "bram" ]))
              let holy = armed |> knows "guiding-bolt" "lyra"

              for words in
                  [ "Lyra speaks a healing word to Bram as he swings at the wolf, and hits the scout"
                    "Lyra casts healing word on Bram and hurls a guiding bolt at the wolf" ] do
                  Expect.equal (withAll holy words [ mend ]) [ mend ] words

              let two = [ order "lyra" (Impossible "Lyra cannot cast two leveled spells in one turn") ]
              Expect.equal (withAll holy "Lyra casts healing word on Bram and guiding bolt at the wolf" two) two "true"
          }

          test "my Hex, a spell the hero knows, is no thing to hold" {
              let refused who =
                  let cast = order who (Cast(SpellId "hex", [ id "wolf" ]))
                  Objects.checkAction armed armed.Characters[id who] "I curse the wolf with my Hex" cast (Some "my Hex")

              Expect.isNone (refused "wren") "known"
              Expect.isSome (refused "mira") "not known"
              let shoots = order "rhea" (Attack(id "wolf", None))

              let aim =
                  Objects.checkAction armed armed.Characters[id "rhea"] "I steady my aim and loose at the wolf" shoots

              Expect.isNone (aim (Some "my aim")) "an aim is no thing"
          }

          test "an added blow is struck with the weapon of the words" {
              let both = armed |> arm "shortsword" "rhea"

              let equipped =
                  { both with
                      Characters =
                          both.Characters.Change(
                              id "rhea",
                              Option.map (fun hero ->
                                  { hero with
                                      Equipped = Set.ofList [ ItemId "shortsword" ] })
                          ) }

              let weapon words =
                  match withAll equipped words [ order "rhea" mark ] |> List.map _.Kind with
                  | [ _; Attack(_, weapon) ] -> weapon
                  | other -> failtestf "%A" other

              Expect.equal (weapon "Rhea marks the wolf and shoots it") (Some(ItemId "longbow")) "a shot"
              Expect.equal (weapon "Rhea marks the wolf and strikes it") (Some(ItemId "shortsword")) "in hand"
              Expect.equal (weapon "Rhea marks the wolf and hits it with the longbow") (Some(ItemId "longbow")) "named"
          }

          test "Hex goes with the blast, and Healing Word with a blow for a friend who is named" {
              let blast = Cast(SpellId "eldritch-blast", [ id "wolf" ])
              let hex = Cast(SpellId "hex", [ id "wolf" ])
              let words = "Wren hexes the wolf and blasts it"
              Expect.equal (kinds words [ order "wren" blast ]) [ hex; blast ] "from the blast"
              Expect.equal (kinds words [ order "wren" hex ]) [ hex; blast ] "from the hex"

              let cut = order "lyra" (Attack(id "wolf", None))
              let mend = Cast(SpellId "healing-word", [ id "bram" ])
              Expect.equal (kinds "Lyra casts healing word on Bram and stabs the wolf" [ cut ]) [ mend; cut.Kind ] ""
              Expect.equal (kinds "Lyra casts healing word and stabs the wolf" [ cut ]) [ cut.Kind ] "for whom?"
          }

          test "the round plays both, the Mark first, and its die is on the arrow" {
              let outcome =
                  round
                      (stream "rhea" [ 15; 4; 6 ])
                      Set.empty
                      (order "rhea" mark :: shot :: quiet [ "bram"; "mira"; "wren"; "lyra"; "pell"; "wolf"; "scout" ])
                      armed

              Expect.isFalse (outcome.Rolls |> List.exists _.IsRefused) "nothing refused"

              Expect.exists
                  outcome.Rolls
                  (function
                  | Attacked(who, _, _, _, _, true, _, damage) -> who = id "rhea" && damage = 4 + 3 + 6
                  | _ -> false)
                  "the bow's 4, Dexterity 3 and the Mark's 6"
          }

          test "a spell that cannot be cast costs no blow, and one slot is the turn's limit" {
              let raw = armed |> knows "cure-wounds" "lyra"

              let play faces orders current =
                  let others = [ "bram"; "mira"; "rhea"; "wren"; "pell"; "wolf"; "scout" ]
                  round (stream "lyra" faces) Set.empty (orders @ quiet others) current

              let refusals (outcome: RoundOutcome) =
                  outcome.Rolls
                  |> List.choose (function
                      | Refused(_, why) -> Some why
                      | _ -> None)

              let mend = order "lyra" (Cast(SpellId "healing-word", [ id "bram" ]))
              let cut = order "lyra" (Attack(id "wolf", None))
              let empty = raw |> set [ ResourceSet(id "lyra", Spellcasting.slotPool 1, 0) ]
              let bare = play [ 15; 1 ] [ mend; cut ] empty
              Expect.hasLength (refusals bare) 1 "the spell"
              Expect.exists bare.Rolls _.IsAttacked "the blow is struck"

              let both = play [ 4; 4 ] [ mend; order "lyra" (Cast(SpellId "cure-wounds", [ id "pell" ])) ] raw

              Expect.equal
                  (refusals both)
                  [ "no Healing Word is cast: one spell slot per turn" ]
                  "the act keeps the slot"

              let slots (current: World) = (who "lyra" current).Resources[Spellcasting.slotPool 1].Current
              Expect.equal (slots both.World) (slots raw - 1) "one slot"

              let beyond = raw |> knows "fireball" "lyra"
              let kept = play [ 4; 4 ] [ mend; order "lyra" (Cast(SpellId "fireball", [ id "wolf" ])) ] beyond
              Expect.hasLength (refusals kept) 1 "only the spell with no slot"
              Expect.isLessThan (slots kept.World) (slots beyond) "the Healing Word is cast"
          } ]

[<Tests>]
let tests =
    testList
        "the SRD audit (#360)"
        [ weaponTests
          closeQuartersTests
          conditionTests
          roundTests
          startTests
          besideTests
          xpTests
          featureTests ]
