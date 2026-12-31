/// Four mends of 31 December read together: who is struck, by what, and what is told of it (docs/design/right-target.md,
/// what-spells-do.md, real-monsters.md, plain-casts-441.md).
module RPGGen.Core.Tests.FightReadTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.MagicTests

let private bramId, private miraId, private wolfId =
    CharacterId "bram", CharacterId "mira", CharacterId "wolf"

let private cave = LocationId "ledge-cave"

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private update id change (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

let private knows key level spells =
    worldOf key level
    |> update cass (fun one ->
        { one with
            Spells = Some(Set.ofList spells) })

let private first, private second = CharacterId "bandit-one", CharacterId "bandit-two"

/// Two of one name beside the party; the wolf is away.
let private twoOf name (current: World) =
    let made, _ = apply current [ npc "Bandit One" (Some "bandit"); npc "Bandit Two" (Some "bandit") ]

    made
    |> update first (fun one -> { one with Name = name })
    |> update second (fun one ->
        { one with
            Name = name
            Attitude = Hostile })
    |> update wolfId (fun one -> { one with Location = cave })

let private strike target = Attack(target, None)

let private settled world input intent kind = (RightTarget.settle world [] input [ act bramId intent kind ]).Head

let private fightWith side ids (world: World) =
    let one id side zone =
        { Id = id
          Side = side
          Initiative = 10
          Zone = zone }

    Evolve.fold
        world
        [ FightBegan
              { Round = 1
                Order =
                  [ one cass PartySide None
                    one bramId PartySide None
                    for id in ids do
                        one id side (if side = FoeSide then Some Close else None)
                    one second FoeSide (Some Close) ]
                Timers = []
                StartedOnPage = 1
                Fled = None
                Edges = None } ]

[<Tests>]
let tests =
    testList
        "four mends of a fight, read together"
        [ test "a ward or a boon goes to the friend it is cast on, whom the answer leaves out" {
              for spell, name, key in
                  [ "haste", "Haste", "wizard"
                    "sanctuary", "Sanctuary", "cleric"
                    "magic-weapon", "Magic Weapon", "wizard"
                    "invisibility", "Invisibility", "wizard" ] do
                  let world = knows key 5 [ spell ]

                  for targets in [ [ cass ]; [] ] do
                      let order = act cass $"Cass casts {name} on Bram" (Cast(SpellId spell, targets))
                      let after = (Mechanics.run (Rng.fixedRolls [ 10 ]) world [ order ]).World

                      let has id =
                          Active.isUnder spell after.Characters[id]
                          || after.Characters[id].Conditions.ContainsKey Invisible

                      Expect.equal (has bramId, has cass) (true, false) $"{name}, %A{targets}"
          }

          test "a ward cast on oneself as a foe closes in is not on the foe, and is not refused" {
              let world =
                  knows "cleric" 5 [ "sanctuary" ] |> update wolfId (fun one -> { one with Attitude = Hostile })

              for targets in [ [ cass; wolfId ]; [ wolfId ]; [ wolfId; cass ] ] do
                  let order =
                      act
                          cass
                          "Cass casts Sanctuary on herself as the wolf closes in"
                          (Cast(SpellId "sanctuary", targets))

                  let after = (Mechanics.run (Rng.fixedRolls [ 10 ]) world [ order ]).World
                  Expect.isTrue (Active.isUnder "sanctuary" after.Characters[cass]) $"%A{targets}"
                  Expect.isFalse (Active.isUnder "sanctuary" after.Characters[wolfId]) $"%A{targets}"
          }

          test "a threat, an offer or a question about tying up ties nobody" {
              let world =
                  Evolve.fold (twoOf "Bandit" world) [ FoesPaid [ first ] ]
                  |> update first (fun one ->
                      { one with
                          Hp = { one.Hp with Current = 1 } })
                  |> update second (fun one -> { one with Location = cave })

              for input in
                  [ "Mira threatens to tie him up and leave him for the wolves."
                    "Bram offers to tie him up."
                    "Bram asks the ferryman to tie him up."
                    "Bram tells Old Tam to tie the bandit."
                    "Mira wants to tie him up, but Bram shakes his head." ] do
                  Expect.isEmpty (Prisoners.withLostTying world input []) input

              for input in [ "Mira kneels to tie him up."; "Bram says he is sorry and bends to tie him up." ] do
                  Expect.hasLength (Prisoners.withLostTying world input []) 1 input
          }

          test "a spell that was not cast takes nothing from another hero's blow that knocks somebody out" {
              let sleep = act cass "Cass casts Sleep on the bandit" (Cast(SpellId "sleep", [ first ]))
              let out = AddCondition(first, Unconscious, None)

              for intent, kept in
                  [ "Bram knocks the bandit out with his pommel", [ out ]
                    "Bram knocks the ferryman out cold", []
                    "Bram strikes the bandit", [] ] do
                  let left, _ = Rulings.dropUncast [] [ sleep; act bramId intent (NoRoll "") ] [ out ]
                  Expect.equal left kept intent
          }

          test "a blow at the dead stays at the dead" {
              let world = twoOf "Bandit" world |> update first (fun one -> { one with Life = Dead })

              Expect.equal
                  (settled world "Bram strikes the bandit dead." "Bram strikes Bandit" (strike first)).Kind
                  (strike second)
                  "dead by the blow"

              for input in [ "Bram cuts off the dead bandit's head."; "Bram stabs the bandit's corpse to be sure." ] do
                  Expect.equal (settled world input "Bram stabs Bandit" (strike first)).Kind (strike first) input

              Expect.equal
                  (settled world "Bram strikes the bandit." "Bram strikes Bandit" (strike first)).Kind
                  (strike second)
                  "the living one"
          }

          test "a blow at somebody away whom the line tells of is not turned on one whom another hero is busy with" {
              let world =
                  twoOf "Bandit" world
                  |> update first (fun one ->
                      { one with
                          Name = "Bandit Captain"
                          Location = cave })

              let input = "Bram shoots the captain on the far bank while Mira holds the bandit off."
              Expect.equal (settled world input "Bram shoots" (strike first)).Kind (strike first) "the captain is away"
          }

          test "a blow moved to another names him, not the prisoner" {
              let world =
                  Evolve.fold (twoOf "Bandit" world) [ FoesPaid [ first ] ]
                  |> update first (fun one -> { one with Name = "Shadowy Bandit" })
                  |> update second (fun one -> { one with Name = "Bandit Thug" })

              let moved = settled world "Bram strikes the bandit." "Bram strikes Shadowy Bandit" (strike first)

              Expect.equal moved.Kind (strike second) "the free one"
              Expect.isFalse (moved.Intent.Contains "Shadowy") moved.Intent
          }

          test "somebody whom the players have not seen is never struck instead, and an unknown id is left alone" {
              let hidden =
                  twoOf "Bandit" world
                  |> update first (fun one -> { one with Location = cave })
                  |> update second (fun one ->
                      { one with
                          Tags = one.Tags.Add "hidden" })

              let blow = strike first
              Expect.equal (settled hidden "Bram strikes the bandit." "Bram strikes Bandit" blow).Kind blow "not seen"
              let nobody = strike (CharacterId "nobody")
              Expect.equal (settled hidden "Bram strikes." "Bram strikes" nobody).Kind nobody "no such person"
          }

          test "of two with one name the enemy is struck, not the friend" {
              for attitude in [ Friendly; Indifferent ] do
                  let world = twoOf "Guard" world |> update first (fun one -> { one with Attitude = attitude })

                  Expect.equal
                      (settled world "Bram strikes the guard." "Bram strikes Guard" (strike first)).Kind
                      (strike second)
                      $"{attitude}"
          }

          test "in a fight a spell at one who gave up, or at an ally, goes to the foe of the same name" {
              for side, attitude in [ FoeSide, Indifferent; PartySide, Friendly ] do
                  let world =
                      twoOf "Guard" (knows "wizard" 5 [ "fire-bolt" ])
                      |> update first (fun one -> { one with Attitude = attitude })
                      |> fightWith side [ first ]

                  let order = act cass "Cass casts Fire Bolt at Guard" (Cast(SpellId "fire-bolt", [ first ]))

                  let struck =
                      (Round.round
                          (fun _ -> Rng.fixedRolls [ 15 ])
                          Set.empty
                          world
                          (RightTarget.settle world [] "Cass casts fire bolt at the guard." [ order ]))
                          .Rolls
                      |> List.choose (function
                          | Attacked(who, target, _, _, _, _, _, _) when who = cass -> Some target
                          | _ -> None)

                  Expect.equal struck [ second ] $"{side}"
          }

          test "a burst at them strikes those who stand here, though the answer lists a dead or an absent one too" {
              for out in
                  [ (fun (one: Character) -> { one with Life = Dead }); (fun one -> { one with Location = cave }) ] do
                  let world =
                      twoOf "Bandit" (knows "wizard" 5 [ "burning-hands" ])
                      |> update first (fun one ->
                          { out one with
                              Name = "Old Raider"
                              Attitude = Hostile })

                  let order =
                      act cass "Cass casts Burning Hands at them" (Cast(SpellId "burning-hands", [ first; second ]))

                  let outcome = Mechanics.run (Rng.fixedRolls [ 5 ]) world [ order ]

                  Expect.isTrue
                      (outcome.Rolls
                       |> List.exists (function
                           | Checked(who, _, _, _, _) -> who = second
                           | _ -> false))
                      $"%A{outcome.Rolls}"
          }

          test "a spell at somebody told by their look is at them, once a question has said so" {
              let world, _ = apply (knows "wizard" 1 [ "fire-bolt" ]) [ npc "Old Tam" None ]
              let tam = world.Characters.Values |> Seq.find (fun one -> one.Name = "Old Tam")

              let world =
                  world
                  |> update wolfId (fun one -> { one with Location = cave })
                  |> update tam.Id (fun one -> { one with Attitude = Indifferent })

              let order = act cass "Cass casts Fire Bolt at the grey shape" (Cast(SpellId "fire-bolt", [ tam.Id ]))
              Expect.isFalse (Mechanics.isUsable world order) "in doubt nobody is struck"
              Expect.isTrue (Mechanics.isUsable world (AttackChoice.atYielded order tam)) "marked"

              let marked = AttackChoice.atYielded order tam

              Expect.equal
                  (SpellAim.aim
                      world
                      world.Characters[cass]
                      (fun _ -> false)
                      marked.Intent
                      (Spells.tryFind "fire-bolt").Value
                      [ tam.Id ])
                  (Ok [ tam.Id ])
                  "at him"
          }

          test "a spell for one who is away is not turned on whoever is here" {
              let world =
                  twoOf "Bandit" (knows "wizard" 5 [ "hold-person" ])
                  |> update first (fun one ->
                      { one with
                          Name = "Dale"
                          Location = cave })

              let order =
                  act cass "Cass casts Hold Person on the merchant" (Cast(SpellId "hold-person", [ first; second ]))

              let outcome = Mechanics.run (Rng.fixedRolls [ 5 ]) world [ order ]
              Expect.isTrue (outcome.Rolls |> List.forall _.IsRefused) $"%A{outcome.Rolls}"
          } ]
