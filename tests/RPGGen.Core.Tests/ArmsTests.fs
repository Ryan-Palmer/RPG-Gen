/// #442: a commoner is made with no weapon, and takes up their own thing as they first come into a fight.
module RPGGen.Core.Tests.ArmsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Core.Tests.Fixture

let private who = CharacterId "wenna-pike"
let private miraId = CharacterId "mira"

let private person: NewCharacter =
    { Name = "Wenna Pike"
      Concept = "a baker"
      Pronouns = Some Pronouns.She
      Visual = "a stout woman in a floury apron"
      Description = "She is setting out loaves."
      StatBlock = None
      Attitude = Hostile
      Place = Place "here"
      Carrying = [] }

let private met spec = apply world [ CreateCharacter spec ] |> fst

let private begins (current: World) =
    let events, _ = Combat.ambush 7UL 3 current [ StartFight([ who ], false, "they set on you") ]
    Evolve.fold current events, events

let private held (world: World) = World.itemsHeldBy who world |> List.map _.Name

let private line (world: World) = Sheet.attackWith world world.Characters[who] None

/// The name of her blow in her first fight, and what she holds in it.
let private fights spec =
    let after, _ = met spec |> begins
    (line after).Name, held after

let private bare = "Bare Hands", []

[<Tests>]
let tests =
    testList
        "people's own things (#442)"
        [ test "nobody is handed a weapon, and nothing is chosen before a fight" {
              let before = met person
              Expect.isEmpty (held before) "a search finds nothing"
              Expect.isNone before.Characters[who].FightsWith "not settled"
          }

          test "her work gives her a thing as the fight begins, with the commoner's numbers" {
              let after, events = met person |> begins
              let blow = line after
              Expect.equal (blow.Name, held after) ("Rolling Pin", [ "Rolling Pin" ]) "a baker"
              Expect.equal (blow.ToHit, blow.Damage) (2, Dice.d 1 4) "+2, 1d4"
              Expect.equal (events |> List.filter _.IsTookUp |> List.length) 1 "one event"
              Expect.isEmpty (Invariants.check after after) "the world is whole"
          }

          test "her look comes before what she carries, and that before her work" {
              let carrying =
                  { person with
                      Carrying = [ "Copper Ladle" ] }

              Expect.equal (fights carrying) ("Copper Ladle", [ "Copper Ladle" ]) "her own ladle, and nothing made"

              let seen =
                  { carrying with
                      Visual = "a stout woman with a cudgel in her fist" }

              Expect.equal (fights seen |> fst) "Cudgel" "what she is seen with"
          }

          test "a weapon in the look is made with her, so that a search finds it, and only once" {
              let armed =
                  { person with
                      Visual = "a stout woman, a longsword at her hip" }

              Expect.equal (held (met armed)) [ "Longsword" ] "before any fight"
              Expect.equal (fights armed) ("Longsword", [ "Longsword" ]) "and in it"

              let named =
                  { armed with
                      Carrying = [ "Old Longsword" ] }

              Expect.equal (held (met named)) [ "Old Longsword" ] "already said"

              let after, _ = met armed |> begins
              Expect.equal (line after).Damage (Dice.d 1 4) "her numbers stay the commoner's"
          }

          test "a look that comes later counts at the fight" {
              let changed =
                  Evolve.evolve
                      (met person)
                      (DescriptionUpdated(EntityRef.Character who, "She has snatched up a poker."))

              Expect.equal (held (fst (begins changed))) [ "Poker" ] "as she is now"
          }

          test "looks that only sound like a weapon" {
              for look in
                  [ "a woman whose eyes dart about"
                    "a woman with an arm in a sling"
                    "a woman with a nose like a hammer"
                    "a woman with a knife wound in her side"
                    "a woman with a baby in the crook of her arm" ] do
                  Expect.equal (fights { person with Visual = look } |> fst) "Rolling Pin" look
          }

          test "a quarterstaff is the staff of her look, and no second one is made" {
              for look, thing in [ "leaning on a staff", "Quarterstaff"; "with an axe at her belt", "Battleaxe" ] do
                  let _, things =
                      fights
                          { person with
                              Visual = $"a thin woman {look}"
                              Carrying = [ thing ] }

                  Expect.equal things.Length 1 look
          }

          test "a horseshoe is not the hoe of her look" {
              for look, carried, thing in
                  [ "leaning on a hoe", "horseshoe", "Hoe"
                    "leaning on a cane", "Hurricane Lamp", "Cane"
                    "with an axe at her belt", "Ledger of Taxes", "Axe" ] do
                  let blow, things =
                      fights
                          { person with
                              Visual = $"a thin woman {look}"
                              Carrying = [ carried ] }

                  Expect.equal blow thing look
                  Expect.equal things.Length 2 "what she carries is still hers"
          }

          test "what is said of who they are counts as a look, and an edge cuts" {
              let after, _ =
                  met
                      { person with
                          Concept = "a gaunt figure clutching a rusted axe" }
                  |> begins

              Expect.equal ((line after).Name, (line after).DamageType) ("Axe", Slashing) "an axe"
              Expect.equal (line after).Damage (Dice.d 1 4) "at the same numbers"

              Expect.equal
                  (fights
                      { person with
                          Concept = "a knife-scarred baker" }
                   |> fst)
                  "Rolling Pin"
                  "a scar"
          }

          test "whose work it is" {
              for concept, thing in
                  [ "a weathered ferryman who fears the thieves", "Oar"
                    "a gang of smugglers", "Belaying Pin"
                    "a thief", "Cosh"
                    "a masked enforcer for the guild", "Cosh"
                    "a fisherman's son", "Bare Hands"
                    "the widow of a miller", "Bare Hands"
                    "a stranger who owes the baker", "Bare Hands"
                    "owes the grain merchant two harvests", "Bare Hands"
                    "a shadowy figure", "Bare Hands" ] do
                  Expect.equal (fights { person with Concept = concept } |> fst) thing concept
          }

          test "a child and a thing that is no person have bare hands" {
              Expect.equal
                  (fights
                      { person with
                          Concept = "a baker's boy" })
                  bare
                  "a boy"

              Expect.equal
                  (fights
                      { person with
                          Concept = "a young thief"
                          Visual = "a girl of nine with a cudgel" })
                  bare
                  "a girl, whatever she holds"

              Expect.equal
                  (fights
                      { person with
                          Concept = "a smuggler skiff"
                          Pronouns = Some Pronouns.It }
                   |> fst)
                  "Bare Hands"
                  "a boat"
          }

          test "it is hers for life: taken from her, she has bare hands and gets no other" {
              let after, _ = met person |> begins
              let pin = World.itemsHeldBy who after |> List.exactlyOne

              let robbed = Evolve.fold after [ ItemTransferred(pin.Id, HeldBy miraId); FightEnded FightEnd.Fled ]

              Expect.equal (line robbed).Name "Bare Hands" "robbed"
              Expect.equal (line robbed).Damage (Dice.d 1 4) "at the same numbers"

              let again, events = begins robbed
              Expect.isEmpty (held again) "no second pin"
              Expect.isFalse (events |> List.exists _.IsTookUp) "not settled twice"

              let returned = Evolve.evolve again (ItemTransferred(pin.Id, HeldBy who))
              Expect.equal (line returned).Name "Rolling Pin" "given back"

              let broken = Evolve.evolve returned (ItemDestroyed(pin.Id, "it snaps"))
              Expect.equal (line broken).Name "Bare Hands" "broken"
          }

          test "what her look names is one thing for life, also when the party gets it before her first fight (#467)" {
              let armed =
                  { person with
                      Visual = "a stout woman, a longsword at her hip" }

              for spec, name in
                  [ armed, "Longsword"
                    { armed with
                        Carrying = [ "Old Longsword" ] },
                    "Old Longsword" ] do
                  let before = met spec
                  let sword = World.itemsHeldBy who before |> List.exactlyOne
                  Expect.equal sword.Name name "made with her"

                  for lost in [ ItemTransferred(sword.Id, HeldBy miraId); ItemDestroyed(sword.Id, "it snaps") ] do
                      let after, _ = begins (Evolve.evolve before lost)
                      Expect.equal (line after).Name "Bare Hands" "no second one"
                      Expect.equal after.Items.Count before.Items.Count "nothing is made"
          }

          test "two people of one trade get a thing each" {
              let second = { person with Name = "Odo Pike" }
              let both = apply (met person) [ CreateCharacter second ] |> fst
              let odo = CharacterId "odo-pike"
              let events, _ = Combat.ambush 7UL 3 both [ StartFight([ who; odo ], false, "both") ]
              let after = Evolve.fold both events
              Expect.isEmpty (Invariants.check after after) "whole"

              let things = [ who; odo ] |> List.collect (fun id -> World.itemsHeldBy id after)
              Expect.equal (things |> List.map _.Name) [ "Rolling Pin"; "Rolling Pin" ] "one each"
              Expect.equal (things |> List.distinctBy _.Id |> List.length) 2 "two items"
          }

          test "a fight that the party begins settles it too" {
              let calm = met { person with Attitude = Indifferent }

              let page =
                  Combat.playRoundAnswered None [] RulingAnswers.none None 7UL 3 calm [ who, Near ] [] []
                  |> Option.get

              Expect.equal
                  (Evolve.fold calm page.Outcome.Events).Characters[who].FightsWith
                  (Some(OwnThing.Thing(ItemId "rolling-pin")))
                  "at its start"
          }

          test "someone with a stat block of their own, and someone of an old story with a club, keep what they have" {
              let guard = { person with StatBlock = Some "guard" }

              let after, events = met guard |> begins
              Expect.isFalse (events |> List.exists _.IsTookUp) "a guard has the guard's spear"
              Expect.equal (line after).Name "Spear" "and strikes with it"

              let club: Item =
                  { Id = ItemId "club"
                    Name = "Club"
                    Kind = Weapon "club"
                    Description = ""
                    Holder = HeldBy who
                    Quantity = 1
                    Tags = Set.empty }

              let old = Evolve.fold (met person) [ ItemCreated club; Equipped(who, club.Id) ]
              Expect.equal (held (fst (begins old))) [ "Club" ] "her club, and no rolling pin"
              Expect.equal (line (fst (begins old))).Name "Club" "and her blow is its"
          }

          test "the thing they took up is not made again in their hands (#565)" {
              let after, _ = met person |> begins
              let own = held after |> List.exactlyOne

              let made name target quantity =
                  CreateItem
                      { Name = name
                        Description = "Heavy and worn."
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination target
                        Quantity = quantity }

              let again = made (own.ToUpperInvariant()) (Id.character who) 1

              let others = [ made "Lantern" (Id.character who) 1; made own "here" 1; made own (Id.character who) 2 ]

              Expect.equal (Arms.dropMade after (again :: others)) (others, [ again ]) "only that one"
              let withThe = made $"The {own}" (Id.character who) 1
              Expect.equal (Arms.dropMade after [ withThe ]) ([], [ withThe ]) "with an article"
              Expect.equal (Arms.dropMade (met person) [ again ]) ([ again ], []) "nothing taken up yet"
          }

          test "who joins the party fights with their class's kit, and still does after leaving" {
              for concept in [ "a baker"; "a stranger" ] do
                  let fought, _ = met { person with Concept = concept } |> begins
                  let calm = Evolve.fold fought [ FightEnded FightEnd.Surrendered ]

                  let joined = apply calm [ JoinParty(who, "fighter") ] |> fst

                  let left = apply joined [ LeaveParty(who, Hostile) ] |> fst
                  let kit = left.Characters[who].Attacks.Head
                  Expect.notEqual kit.Name "Bare Hands" "a fighter's weapon"
                  Expect.equal (line left) kit concept
          }

          test "every row is whole: a thing for each, no word twice, and each thing can strike when carried" {
              let words = WorkThings.workThings |> List.collect _.Work
              Expect.equal words (List.distinct words) "no word twice"

              for row in WorkThings.workThings do
                  Expect.isNonEmpty row.Work row.Thing
          } ]
