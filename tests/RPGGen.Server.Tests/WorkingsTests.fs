// How a roll was worked out (#666): the rows of the card on a dice badge, against rolls made by the rules themselves.
module RPGGen.Server.Tests.WorkingsTests

open Expecto
open RPGGen.Core
open RPGGen.Server

let private mira, bram, wolf = CharacterId "mira", CharacterId "bram", CharacterId "grey-wolf"

/// The canned story's heroes at its first place, with a wolf there.
let private world =
    let start = Evolve.ofPages Fixture.story.Pages

    Evolve.fold
        start
        (Decide.newNpc
            start
            { Name = "Grey Wolf"
              Pronouns = Some Pronouns.It
              Concept = "a hungry wolf"
              Visual = "grey"
              Description = "A grey wolf."
              StatBlock = Some "wolf"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }
            start.PartyLocation
            wolf)

/// A character as healthy and as placed as a test needs.
let private set (id: CharacterId) (change: Character -> Character) (world: World) =
    { world with
        Characters = world.Characters.Add(id, change world.Characters[id]) }

let private under (feature: FeatureEffect) (id: CharacterId) (world: World) =
    Evolve.fold
        world
        [ FeatureStarted(
              id,
              { Feature = feature
                Ends = None
                EndsAfterRound = None }
          ) ]

let private weaponOf (world: World) (who: CharacterId) =
    world.Characters[who].Equipped |> Seq.tryFind (fun id -> world.Items[id].Kind.IsWeapon)

let private page (rolls: RollResult list) (events: Event list) (actions: PlannedAction list) =
    { List.last Fixture.story.Pages with
        Round = None
        Rolls = rolls
        Events = events
        Actions = actions }

let private shown (before: World) (page: Page) = (StoryView.pageDice id before before page).Rolls

let private one (before: World) (page: Page) = shown before page |> List.exactlyOne

let private rows (parts: Workings.PartView list) = parts |> List.map (fun part -> part.Name, part.Value)

let private working (view: StoryView.RollView) = Expect.wantSome view.Working "worked out"

/// The parts that are told add up to what was logged.
let private addsUp (view: StoryView.RollView) =
    let told = working view
    Expect.equal (told.Bonus |> List.sumBy _.Value) view.Modifier $"the bonus of {view.Who} {view.What}"

/// Mira's blow at `target` by the rules, with these dice.
let private blow (faces: int list) (before: World) (attacker: CharacterId) (target: CharacterId) sources =
    match
        Mechanics.strike
            (Rng.fixedRolls faces)
            before
            before.Characters[attacker]
            before.Characters[target]
            (weaponOf before attacker)
            sources
    with
    | Ok(roll, events) -> roll, events
    | Error reason -> failwith reason

[<Tests>]
let tests =
    testList
        "workings (#666)"
        [ test "a critical Sneak Attack: every die and every number has its name" {
              // A wolf that stands it, so that the whole blow is told.
              let before =
                  world
                  |> set wolf (fun it ->
                      { it with
                          Hp = { it.Hp with Current = 200; Max = 200 } })

              let roll, events = blow [ 20; 4; 6; 3; 2 ] before mira wolf [ Advantage, "from hiding" ]

              // The first die of two for Advantage is the 20, the second the next of the sequence.
              let view = one before (page [ roll ] events [])
              let told = working view
              addsUp view

              Expect.equal
                  (rows told.Bonus |> List.map fst)
                  [ "Dexterity"; "Proficiency" ]
                  "the ability and proficiency"

              Expect.equal (told.Amount |> List.map _.Name) [ "Shortsword"; "Sneak Attack"; "Dexterity" ] "the damage"

              Expect.equal
                  (told.Amount |> List.sumBy _.Value)
                  (view.DamageDice |> Option.get |> List.sumBy (fun group -> List.sum group.Faces + group.Modifier))
                  "the rows add up to what was rolled"

              Expect.equal view.Damage (Some(told.Amount |> List.sumBy _.Value)) "all of it taken"

              Expect.equal
                  told.Notes
                  [ "A 20 on the die always hits, and is a critical: its damage dice are doubled." ]
                  "what a 20 does"
          }

          test "a check with expertise, and with two dice" {
              let mine = world.Characters[mira]
              let skill = Seq.head mine.Expertise

              let roll =
                  Checks.check (Rng.fixedRolls [ 4; 17 ]) world mine (SkillCheck skill) Difficulty.Medium Advantage

              let view = one world (page [ roll ] [] [])
              addsUp view
              Expect.equal view.Faces [ 4; 17 ] "both dice"

              Expect.equal
                  (rows (working view).Bonus |> List.map fst |> List.tail)
                  [ "Proficiency"; "Expertise (proficiency again)" ]
                  "expertise is proficiency twice"
          }

          test "Bless's die is named, whether it was at work before the page or came on it" {
              let blessed = world |> under (Spelled("bless", bram)) mira

              let roll =
                  Checks.checkDc
                      (Rng.fixedRolls [ 3; 10 ])
                      blessed
                      blessed.Characters[mira]
                      (SavingThrow Wisdom)
                      12
                      Normal

              let started =
                  [ FeatureStarted(
                        mira,
                        { Feature = Spelled("bless", bram)
                          Ends = None
                          EndsAfterRound = None }
                    ) ]

              for before, events in [ blessed, []; world, started ] do
                  let view = one before (page [ roll ] events [])
                  addsUp view

                  Expect.equal (rows (working view).Bonus |> List.last) ("Bless (1d4)", 3) "the spell's die"

              // With no cause to be sure of, the difference has no name of its own.
              let view = one world (page [ roll ] [] [])
              addsUp view
              Expect.equal (rows (working view).Bonus |> List.last) ("Other", 3) "not known"
          }

          test "a foe's blow has its attack bonus only, and a raging hero takes half, with the reason" {
              let before =
                  world
                  |> set bram (fun it ->
                      { it with
                          Hp = { it.Hp with Current = 100; Max = 100 } })
                  |> under Raging bram

              let roll, events =
                  match
                      Mechanics.strikeLine
                          (Rng.fixedRolls [ 18; 5; 6 ])
                          before
                          before.Characters[wolf]
                          before.Characters[bram]
                          before.Characters[wolf].Attacks.Head
                          []
                  with
                  | roll, events -> roll, events

              let view = one before (page [ roll ] events [])
              addsUp view
              let told = working view
              Expect.equal (told.Bonus |> List.map _.Name) [ "Its attack bonus" ] "a stat block's number"
              Expect.equal told.Notes [ "Bram is raging, so it does half." ] "why"
              Expect.isLessThan view.Damage.Value (told.Amount |> List.sumBy _.Value) "half"

              // An old story's log has no dice: to hit, and the damage as a total.
              let old = events |> List.filter (not << _.IsDamageRolled)
              let view = one before (page [ roll ] old [])
              addsUp view
              Expect.isEmpty (working view).Amount "no dice to tell of"
          }

          test "darts, one roll against many and a hazard are named for what threw them" {
              let dice (sides: int) (faces: int list) (modifier: int) =
                  [ { Sides = sides
                      Faces = faces
                      Modifier = modifier
                      From = None } ]

              let cast =
                  { Actor = mira
                    Intent = "Mira casts"
                    Kind = Cast(SpellId "magic-missile", [ wolf ]) }

              let events =
                  [ Damaged(wolf, 9, Force, "Mira's Magic Missile", world.Characters[wolf].Hp)
                    DamageRolled(OfDarts(mira, wolf), dice 4 [ 3; 1; 2 ] 3) ]

              let darts = one world (page [ Unrolled mira ] events [ cast ])

              Expect.equal (rows (working darts).Amount) [ "Magic Missile", 6; "1 more for each dart", 3 ] "the darts"

              let harmed (source: DamageSource) = one world (page [] [ DamageRolled(source, dice 6 [ 4; 5 ] 0) ] [])

              Expect.equal
                  (rows (working (harmed (OfArea(mira, "Burning Hands")))).Amount)
                  [ "Burning Hands", 9 ]
                  "the area spell"

              Expect.equal (rows (working (harmed (OfHazard bram))).Amount) [ "Harm", 9 ] "the hazard"
          }

          test "two spells that could both have added to a roll are not told apart" {
              let blessed = world |> under (Spelled("bless", bram)) mira

              let roll =
                  Checks.checkDc
                      (Rng.fixedRolls [ 3; 10 ])
                      blessed
                      blessed.Characters[mira]
                      (SavingThrow Wisdom)
                      12
                      Normal

              let spent = [ FeatureEnded(mira, Inspired(6, bram), "spent on a failed roll") ]

              let view = one blessed (page [ roll ] spent [])
              addsUp view
              Expect.equal (rows (working view).Bonus |> List.last) ("Other", 3) "either, or both"
          }

          test "healing: the spell's dice and the caster's ability" {
              let cast =
                  { Actor = mira
                    Intent = "Mira prays"
                    Kind = Cast(SpellId "healing-word", [ bram ]) }

              let before = world |> set mira (fun it -> { it with Class = Some "cleric" })
              let wisdom = Sheet.modifier before.Characters[mira] Wisdom

              let events = [ Healed(bram, 3, before.Characters[bram].Hp); HealingRolled(bram, 4, [ 2; 3 ], wisdom) ]

              let view = one before (page [ Unrolled mira ] events [ cast ])

              Expect.equal
                  (rows (working view).Amount)
                  [ "Healing Word", 5; "Wisdom", wisdom ]
                  "the dice and the ability"

              Expect.equal (working view).Notes [ "Nobody goes past their full hit points." ] "3 of them came back"
          } ]
