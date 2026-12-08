module RPGGen.Core.Tests.DecideTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let decide rolls w op = Decide.decide (ctx rolls) w op

let rejectedWith (expectedCount: int) result =
    match result with
    | Ok events -> failtestf "expected rejection, got %A" events
    | Error errors -> Expect.equal (List.length errors) expectedCount (sprintf "%A" errors)

let mid = CharacterId "mira"
let bid = CharacterId "bram"

[<Tests>]
let tests =
    testList
        "decide"
        [ test "a very easy check needs no roll; harder checks keep theirs" {
              let act d =
                  { Actor = mid
                    Intent = "Mira lights her torch"
                    Kind = Check("lighting a torch", AbilityCheck Dexterity, d, Normal) }

              Expect.isTrue (Mechanics.settleTrivial (act VeryEasy)).Kind.IsNoRoll "VeryEasy"
              Expect.equal (Mechanics.settleTrivial (act Easy)) (act Easy) "Easy"

              let save =
                  { act VeryEasy with Kind = Check("dodging", SavingThrow Dexterity, VeryEasy, Normal) }

              Expect.equal (Mechanics.settleTrivial save) save "a save keeps its roll"
          }

          test "the rest verdict needs every order sure and enough mass; settling sets kinds, adds one, never removes" {
              let m l s n = Some(Map [ "LONG", l; "SHORT", s; "NO", n ])
              Expect.equal (Mechanics.restVerdict [ m 0.99 0.0 0.01; m 0.9 0.05 0.05; m 0.85 0.1 0.05 ]) (Some LongRest) "long"
              Expect.equal (Mechanics.restVerdict [ m 0.48 0.0 0.52; m 1.0 0.0 0.0; m 0.99 0.0 0.01 ]) None "one order unsure"
              Expect.equal (Mechanics.restVerdict [ m 0.99 0.0 0.01; None; m 0.99 0.0 0.01 ]) None "missing odds"
              Expect.equal (Mechanics.restVerdict [ m 0.2 0.0 0.0; m 0.2 0.0 0.0; m 0.2 0.0 0.0 ]) None "thin mass"

              let search =
                  { Actor = mid
                    Intent = "Mira looks for a campsite"
                    Kind = Check("searching", SkillCheck Survival, Easy, Normal) }

              let added, wasAdded = Mechanics.settleRest world (Some LongRest) [ search ]
              Expect.isTrue wasAdded "added"
              Expect.equal (added |> List.map _.Kind) [ search.Kind; TakeRest LongRest ] "search kept, rest added"

              let short = { search with Kind = TakeRest ShortRest }
              let fixedKind, wasAdded2 = Mechanics.settleRest world (Some LongRest) [ short; short ]
              Expect.isFalse wasAdded2 "nothing added"
              Expect.equal (fixedKind |> List.map _.Kind) [ TakeRest LongRest; TakeRest LongRest ] "every rest set"

              Expect.equal (Mechanics.settleRest world None [ short ]) ([ short ], false) "no verdict: untouched"
          }

          test "after a rest the Resolver's AdvanceTime is dropped with a reason; otherwise kept" {
              let ops = [ AdvanceTime 480; SetFact("camp", "made") ]
              let keep, dropped = Mechanics.restTime true ops
              Expect.equal keep [ SetFact("camp", "made") ] "kept"
              Expect.equal (dropped |> List.map _.Op) [ AdvanceTime 480 ] "dropped"
              Expect.equal (Mechanics.restTime false ops) (ops, []) "no rest: untouched"
          }

          test "the roll check asks only about Easy skill and ability checks, never Stealth or saves" {
              let act check d =
                  { Actor = mid
                    Intent = "x"
                    Kind = Check("x", check, d, Normal) }

              Expect.isTrue (Mechanics.rollCheckCandidate (act (SkillCheck Arcana) Easy)) "Easy Arcana"
              Expect.isTrue (Mechanics.rollCheckCandidate (act (AbilityCheck Strength) Easy)) "Easy Strength"
              Expect.isFalse (Mechanics.rollCheckCandidate (act (SkillCheck Stealth) Easy)) "Stealth"
              Expect.isFalse (Mechanics.rollCheckCandidate (act (SavingThrow Dexterity) Easy)) "save"
              Expect.isFalse (Mechanics.rollCheckCandidate (act (SkillCheck Arcana) Medium)) "Medium"
          }

          test "the roll is dropped only when both orders are sure, and kept on any missing or thin odds" {
              let a =
                  { Actor = mid
                    Intent = "Mira reads"
                    Kind = Check("recall", SkillCheck Arcana, Easy, Normal) }

              let settled odds = Mechanics.settleByOdds a odds |> Option.map _.Kind.IsNoRoll
              Expect.equal (settled [ Some(0.02, 0.98); Some(0.1, 0.9) ]) (Some true) "both sure"
              Expect.equal (settled [ Some(0.02, 0.98); Some(0.5, 0.5) ]) None "one order unsure"
              Expect.equal (settled [ Some(0.02, 0.98); None ]) None "missing odds"
              Expect.equal (settled [ Some(0.001, 0.2); Some(0.001, 0.2) ]) None "too little mass"
              Expect.equal (settled []) None "no odds"
          }

          test "only characters the player names act, unless the text speaks for the group" {
              let act who intent =
                  { Actor = who
                    Intent = intent
                    Kind = NoRoll "x" }

              let both = [ act mid "Mira calls out"; act bid "Bram watches the treeline" ]
              let ids xs = xs |> List.map _.Actor
              Expect.equal (ids (Mechanics.dropUnasked world "Mira calls out to see if anyone is about." both)) [ mid ] "unasked"
              Expect.equal (ids (Mechanics.dropUnasked world "We call out." both)) [ mid; bid ] "we"
              Expect.equal (ids (Mechanics.dropUnasked world "Mira calls and Bram watches." both)) [ mid; bid ] "both named"
              Expect.equal (ids (Mechanics.dropUnasked world "She calls out." both)) [ mid; bid ] "nobody named"

              let tam = CharacterId "old-tam"
              let withNpc = [ act mid "Mira asks for directions"; act tam "Old Tam points the way" ]

              Expect.equal
                  (ids (Mechanics.dropUnasked world "Ask Old Tam for directions." withNpc))
                  [ mid; tam ]
                  "an NPC named alone names no party member, so nothing is dropped"
          }

          test "a PC at 0 HP goes down and unconscious; an NPC dies" {
              let m = mira' world
              let evs = Decide.damage m 9 Bludgeoning "fall"
              Expect.contains evs (LifeChanged(mid, Down)) ""
              Expect.contains evs (ConditionAdded(mid, Unconscious, None)) ""
              let evs = Decide.damage (wolf world) 11 Slashing "sword"
              Expect.contains evs (LifeChanged(CharacterId "wolf", Dead)) ""
          }

          test "massive damage kills a PC outright" {
              let evs = Decide.damage (mira' world) 18 Bludgeoning "rockfall"
              Expect.contains evs (LifeChanged(mid, Dead)) "9 HP, 9 left over = max HP"
          }

          test "healing a downed PC brings them back" {
              let w, _ = Decide.applyOps (ctx [ 9 ]) world [] |> fun (w, e, _) -> w, e
              let down = Evolve.fold w (Decide.damage (mira' w) 9 Bludgeoning "fall")
              let evs = Decide.heal (mira' down) 3
              Expect.contains evs (LifeChanged(mid, Alive)) ""
              Expect.contains evs (ConditionRemoved(mid, Unconscious)) ""
          }

          test "every validation error is reported at once" {
              decide [ 1 ] world (SetFact("!!!", " ")) |> rejectedWith 2
              Expect.equal (decide [ 1 ] world (SetFact("Climb_Path", "a fissure"))) (Ok [ FactSet("climb-path", "a fissure") ]) "normalised"
          }

          test "a character attacked this page cannot also take hazard damage" {
              let c = { ctx [ 5 ] with AttackedThisPage = Set [ CharacterId "wolf" ] }
              Decide.decide c world (Damage(CharacterId "wolf", "rocks", Nuisance, Bludgeoning)) |> rejectedWith 1
          }

          test "hazard damage rolls the SRD tier" {
              match decide [ 7 ] world (Damage(mid, "needle", Nuisance, Poison)) with
              | Ok(Damaged(_, 7, Poison, _, hp) :: _) -> Expect.equal hp.Current 2 "9 - 7"
              | other -> failtestf "%A" other
          }

          test "the party never splits" {
              decide [ 1 ] world (MoveCharacter(mid, Place "ledge-cave")) |> rejectedWith 1
          }

          test "the party moves together along exits" {
              let w, events = apply world [ MoveParty(LocationId "ledge-cave") ]
              Expect.equal w.PartyLocation (LocationId "ledge-cave") ""
              Expect.equal (mira' w).Location w.PartyLocation ""
              Expect.equal (bram' w).Location w.PartyLocation ""
              Expect.equal events [ PartyMoved(LocationId "ledge-cave", [ mid; bid ]) ] ""
          }

          test "an unconnected place is out of reach" {
              let w, _ =
                  apply
                      world
                      [ CreateLocation
                            { Name = "Far Isle"
                              Description = "d"
                              Visual = "v"
                              ConnectTo = None
                              WayThere = ""
                              WayBack = ""
                              PartyEntersNow = false } ]

              decide [ 1 ] w (MoveParty(LocationId "far-isle")) |> rejectedWith 1
          }

          test "new things get ids from their names, uniquely" {
              let w, _ = apply world [ npc "Old Tam" None ]
              Expect.isTrue (w.Characters.ContainsKey(CharacterId "old-tam-2")) "second Old Tam"
          }

          test "an NPC from a stat block gets its gear, equipped" {
              let w, _ = apply world [ npc "Gate Guard" (Some "guard") ]
              let g = w.Characters[CharacterId "gate-guard"]
              Expect.equal g.ArmorClass 16 ""
              Expect.equal (g.Equipped.Count) 3 "chain shirt, shield, spear"
          }

          test "containers cannot contain themselves" {
              let w, _ =
                  apply
                      world
                      [ for n in [ "Sack"; "Box" ] ->
                            CreateItem
                                { Name = n
                                  Description = ""
                                  Category = ItemCategory.Gear
                                  SrdKey = None
                                  ValueCp = None
                                  Destination = Destination "here"
                                  Quantity = 1 } ]

              let w, _ = apply w [ TransferItem(ItemId "sack", Destination "box") ]
              decide [ 1 ] w (TransferItem(ItemId "box", Destination "sack")) |> rejectedWith 1
              decide [ 1 ] w (TransferItem(ItemId "box", Destination "box")) |> rejectedWith 1
          }

          test "XP levels the party up with fixed HP" {
              let w, events = apply world [ for _ in 1..3 -> AwardXp("deeds", High) ]
              Expect.equal (bram' w).Level 2 "300 XP"
              Expect.equal (bram' w).Hp.Max 20 "12 + (10/2 + 1 + 2)"
              Expect.contains events (LevelGained(bid, 2, { Current = 20; Max = 20; Temp = 0 })) ""
          }

          test "one award can raise two levels, HP growing each time" {
              let w = { world with Characters = world.Characters.Add(bid, { bram' world with Xp = 899 }) }

              let gains =
                  Decide.awardXp w Low
                  |> List.choose (function
                      | LevelGained(c, level, hp) when c = bid -> Some(level, hp.Max)
                      | _ -> None)

              Expect.equal gains [ 2, 20; 3, 28 ] "12, +8, +8"
          }

          test "a short rest spends Hit Dice one at a time until little is missing" {
              let b = bram' world
              let w = { world with Characters = world.Characters.Add(bid, { b with HitDice = { b.HitDice with Current = 3; Max = 3 } }) }
              let hurt = Evolve.fold w (Decide.damage (bram' w) 10 Slashing "cut")
              let rested = Evolve.fold hurt (Decide.rest (Rng.fixedRolls [ 1 ]) hurt ShortRest)
              Expect.equal (bram' rested).Hp.Current 8 "2 + 3 + 3, then 4 missing is under half a d10 + 1"
              Expect.equal (bram' rested).HitDice.Current 1 "two dice spent"
          }

          test "a new character's kit gets distinct ids for things with the same name" {
              let pip: Op =
                  CreateCharacter
                      { Name = "Pip"
                        Concept = "Pip"
                        Visual = "Pip"
                        Description = ""
                        StatBlock = Some "commoner"
                        Attitude = Friendly
                        Place = Place "here"
                        Carrying = [ "Rope"; "Rope" ] }

              let _, events = apply world [ pip ]
              let ids = events |> List.choose (function ItemCreated i when i.Name = "Rope" -> Some i.Id | _ -> None)
              Expect.equal ids.Length 2 "two ropes (the stat block brings its own gear too)"
              Expect.equal (ids |> List.distinct).Length 2 "distinct"
              Expect.isFalse (ids |> List.exists (fun i -> world.Items.ContainsKey i)) "none clash with Mira's rope"
          }

          test "conditions expire when time passes" {
              let w, _ = apply world [ AddCondition(mid, Poisoned, Some 60) ]
              let w, events = apply w [ AdvanceTime 61 ]
              Expect.contains events (ConditionRemoved(mid, Poisoned)) ""
              Expect.isFalse ((mira' w).Conditions.ContainsKey Poisoned) ""
          }

          test "a long rest restores HP and takes eight hours" {
              let hurt = Evolve.fold world (Decide.damage (bram' world) 5 Slashing "cut")
              let before = World.minutes hurt.Clock
              let w = Evolve.fold hurt (Decide.rest (Rng.fixedRolls [ 1 ]) hurt LongRest)
              Expect.equal (bram' w).Hp.Current 12 ""
              Expect.equal (World.minutes w.Clock) (before + 480) ""
          }

          test "a short rest spends Hit Dice" {
              let hurt = Evolve.fold world (Decide.damage (bram' world) 8 Slashing "cut")
              let w = Evolve.fold hurt (Decide.rest (Rng.fixedRolls [ 6 ]) hurt ShortRest)
              Expect.equal (bram' w).Hp.Current 12 "4 + 6 + 2, capped at 12"
              Expect.equal (bram' w).HitDice.Current 0 ""
          }

          test "equipment changes recompute AC; a shield replaces a shield" {
              let b = bram' world
              let shield = b.Equipped |> Seq.find (fun i -> world.Items[i].Kind = Armor "shield")
              let w, _ = apply world [ Unequip(bid, shield) ]
              Expect.equal (bram' w).ArmorClass 16 ""
              let w, _ = apply w [ Equip(bid, shield) ]
              Expect.equal (bram' w).ArmorClass 18 ""
          }

          test "giving away an equipped item unequips it" {
              let b = bram' world
              let shield = b.Equipped |> Seq.find (fun i -> world.Items[i].Kind = Armor "shield")
              let w, _ = apply world [ TransferItem(shield, Destination "mira") ]
              Expect.isFalse ((bram' w).Equipped.Contains shield) ""
              Expect.equal (bram' w).ArmorClass 16 ""
          }

          test "mechanics: an attack's damage is applied once, and angers the target" {
              let action =
                  { Actor = bid
                    Intent = "Bram strikes the wolf"
                    Kind = Attack(CharacterId "wolf", None) }

              let o = Mechanics.run (Rng.fixedRolls [ 15 ]) world [ action ]
              let shieldBash = { action with Kind = Attack(CharacterId "wolf", Some(ItemId "bram-shield")) }
              let s = Mechanics.run (Rng.fixedRolls [ 15; 2 ]) world [ shieldBash ]
              // Improvised (SRD): Str +3, no proficiency, 1d4 + 3 bludgeoning: 2 + 3 = 5.
              match s.Rolls with
              | [ Attacked(_, _, "Shield", roll, _, true, false, 5) ] -> Expect.equal roll.Modifier 3 "no proficiency"
              | other -> failtestf "shield bash: %A" other
              Expect.equal (o.World.Characters[CharacterId "wolf"]).Hp.Current 7 "unarmed: 11 - (1 + Str 3)"
              Expect.equal (o.World.Characters[CharacterId "wolf"]).Attitude Hostile ""
              Expect.isTrue (o.Attacked.Contains(CharacterId "wolf")) ""
          }

          test "a downed PC wakes with 1 HP on a short rest, then spends Hit Dice" {
              let down = Evolve.fold world (Decide.damage (mira' world) 9 Bludgeoning "fall")
              Expect.equal (mira' down).Life Down ""
              let w = Evolve.fold down (Decide.rest (Rng.fixedRolls [ 3 ]) down ShortRest)
              Expect.equal (mira' w).Life Alive ""
              Expect.isFalse ((mira' w).Conditions.ContainsKey Unconscious) ""
              Expect.equal (mira' w).Hp.Current 5 "1 + (3 + Con 1)"
          }

          test "mechanics: an attack forced onto a bystander is refused" {
              // "attack the wolf" with no wolf: the id enum lands on Old Tam, who is not hostile and not named.
              let action =
                  { Actor = bid
                    Intent = "Bram charges the wolf"
                    Kind = Attack(CharacterId "old-tam", None) }

              let o = Mechanics.run (Rng.fixedRolls [ 15 ]) world [ action ]

              match o.Rolls with
              | [ Refused _ ] -> Expect.equal (o.World.Characters[CharacterId "old-tam"]).Hp.Current 4 "unhurt"
              | other -> failtestf "%A" other

              let named = { action with Intent = "Bram punches Old Tam" }

              match (Mechanics.run (Rng.fixedRolls [ 15 ]) world [ named ]).Rolls with
              | [ Attacked _ ] -> ()
              | other -> failtestf "naming him allows it: %A" other
          }

          test "mechanics: a downed character cannot act" {
              let w = Evolve.fold world (Decide.damage (mira' world) 9 Bludgeoning "fall")
              let o = Mechanics.run (Rng.fixedRolls [ 10 ]) w [ { Actor = mid; Intent = "Mira sneaks"; Kind = NoRoll "sneaking" } ]

              match o.Rolls with
              | [ Refused _ ] -> ()
              | other -> failtestf "%A" other
          } ]
