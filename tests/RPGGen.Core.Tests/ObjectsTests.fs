module RPGGen.Core.Tests.ObjectsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private check who input words = Objects.check world (world.Characters[CharacterId who]) input words

/// A refusal, which also says that the copy call is made for this text: `mayRefuse` may not miss it.
let private refused who input words =
    Expect.isSome (check who input (Some words)) $"should refuse: {input} [{words}]"

    let act: PlannedAction =
        { Actor = CharacterId who
          Intent = input
          Kind = Check("", SkillCheck Perception, Medium, Normal, None) }

    Expect.isTrue (Objects.mayRefuse "" world world.Characters[act.Actor] input act) $"should copy: {input}"

let private allowed who input words = Expect.isNone (check who input (Some words)) $"should allow: {input} [{words}]"

[<Tests>]
let objects =
    testList
        "objects"
        [ test "the player gives the actor something nobody has" {
              refused "mira" "Mira uses her healing potion on Bram." "healing potion"
              refused "bram" "Bram fires his crossbow at the wolf." "crossbow"
              refused "mira" "Mira opens the chest with the master key." "the master key"
              refused "bram" "Bram blows the horn he carries." "the horn he carries"
              refused "bram" "Bram drinks the antidote from his belt pouch." "antidote"
          }

          test "a thing that the words give to somebody else is not the hero's to have" {
              // The one named by what they hold, a thing somebody is helped with, or one that is dealt with.
              allowed "bram" "Bram slips past the tall man with the scimitar." "scimitar"
              allowed "bram" "Mira whispers to Bram to keep an eye on the one with the sceptre." "sceptre"
              allowed "mira" "Mira throws a net over the bandit with the crossbow." "crossbow"
              allowed "bram" "Bram hurries over to help her with the snagged nets." "snagged nets"
              allowed "mira" "Mira asks them what they intend to do with the relic." "relic"
              // Ours would be "our boat", and Bram is named only after the rope.
              allowed "bram" "We search their boat." "boat"
              allowed "bram" "We take our prisoner back down on his halter, Bram first." "halter"

              refused "bram" "Bram strikes the bandit with the silver dagger." "silver dagger"
              refused "bram" "Bram slashes at the tall man with the silver dagger." "silver dagger"
              refused "mira" "Mira treats the wound with the healing salve." "healing salve"
              refused "bram" "We hold the line and Bram fires his crossbow." "crossbow"
          }

          test "a thing that the page before shows is there to be used" {
              let mira shown input words =
                  Objects.checkShown shown world world.Characters[CharacterId "mira"] input (Some words)

              let page = "The hulking thing drops its crate, and a sceptre rolls out across the floor."
              let bars = "Mira bars the door with the crate."
              Expect.isSome (mira "" bars "crate") "no page shows a crate"
              Expect.isNone (mira page bars "crate") "the page does"
              Expect.isNone (mira page "Mira shoots the hulking thing with the crate." "crate") "whosever it is"
              Expect.isSome (mira page "Mira raises her sceptre." "sceptre") "said to be hers, and it is not"

              // What the sheet settles, no page does.
              let poor =
                  { world.Characters[CharacterId "mira"] with
                      Purse = 0 }

              let pays = "Mira pays the ferryman with the gold."

              Expect.isSome
                  (Objects.checkShown "Gold gleams in the chest." world poor pays (Some "gold"))
                  "an empty purse"
          }

          test "the copy call is skipped only where no copy could refuse" {
              let may input =
                  let act: PlannedAction =
                      { Actor = CharacterId "mira"
                        Intent = input
                        Kind = Check("", SkillCheck Perception, Medium, Normal, None) }

                  Objects.mayRefuse "" world world.Characters[act.Actor] input act

              Expect.isTrue (may "Mira uses her healing potion on Bram.") "nobody has a potion"
              Expect.isTrue (may "Mira opens the chest with the master key.") "nobody has a key"
              Expect.isFalse (may "Mira ties her rope to a rock.") "her rope, and nothing else is hers"
              Expect.isFalse (may "Mira scratches her head.") "the body is assumed"
          }

          test "held things, things here and people here pass" {
              allowed "mira" "Mira ties her rope to a rock." "rope"
              allowed "bram" "Bram raises his shield." "shield"
              allowed "bram" "Bram hands his longsword to Mira." "Longsword"
              allowed "mira" "Mira points her sword at the wolf." "sword" // the end of "Shortsword"
              allowed "bram" "Bram drags the wolf by its scruff." "Wolf"
          }

          test "an everyday name is met by the weapon it is said of (#416)" {
              // Every weapon here is this one, so no other weapon's name can meet the word.
              let armed name key words input =
                  let world =
                      { world with
                          Items =
                              world.Items
                              |> Map.map (fun _ item ->
                                  if item.Kind.IsWeapon then
                                      { item with
                                          Name = name
                                          Kind = Weapon key }
                                  else
                                      item) }

                  Objects.check world world.Characters[CharacterId "bram"] input (Some words)

              let knife = "Bram gets his knife out so nobody can jump him."
              Expect.isNone (armed "Dagger" "dagger" "his knife" knife) "a dagger is a knife"

              Expect.equal
                  (armed "Warhammer" "warhammer" "his knife" knife)
                  (Some "Bram has no knife")
                  "a hammer is not"

              let sword = "Bram draws his sword."
              Expect.isNone (armed "Rapier" "rapier" "his sword" sword) "a rapier is a sword"
              Expect.isNone (armed "Scimitar" "scimitar" "his sword" sword) "and a scimitar"
              Expect.equal (armed "Dagger" "dagger" "his sword" sword) (Some "Bram has no sword") "a dagger is not"

              Expect.equal
                  (armed "Dagger" "dagger" "enchanted knife" "Bram draws his enchanted knife.")
                  (Some "Bram has no enchanted knife")
                  "an adjective claims more"
          }

          test "a general word is met by what the actor holds, not by its name (#278)" {
              allowed "bram" "Bram reaches for his weapon to defend them from the shadow." "his weapon"
              allowed "mira" "Mira readies her weapons." "weapons"
              allowed "mira" "Mira draws her blade." "her blade" // a Shortsword
              allowed "bram" "Bram checks his gear." "gear"

              let without (keep: Item -> bool) =
                  { world with
                      Items =
                          world.Items
                          |> Map.filter (fun _ item -> item.Holder <> HeldBy(CharacterId "bram") || keep item) }

              let bram world words input = Objects.check world world.Characters[CharacterId "bram"] input (Some words)

              let draws = "Bram reaches for his weapon."
              let unarmed = without (fun item -> not item.Kind.IsWeapon)
              Expect.equal (bram unarmed "his weapon" draws) (Some "Bram has no weapon") "unarmed, though Mira is not"

              let broken =
                  { world with
                      Items =
                          world.Items
                          |> Map.map (fun _ item ->
                              if item.Kind.IsWeapon then
                                  { item with
                                      Tags = item.Tags.Add "destroyed" }
                              else
                                  item) }

              Expect.equal (bram broken "weapon" draws) (Some "Bram has no weapon") "destroyed"

              // Left on the ground by an op: no longer in hand, and the page before said so.
              let dropped =
                  { world with
                      Items =
                          world.Items
                          |> Map.map (fun _ item ->
                              if item.Kind.IsWeapon then
                                  { item with
                                      Holder = InLocation world.PartyLocation }
                              else
                                  item) }

              Expect.equal (bram dropped "weapon" draws) (Some "Bram has no weapon") "dropped"

              let hammer =
                  { world with
                      Items =
                          world.Items
                          |> Map.map (fun _ item ->
                              if item.Kind.IsWeapon then
                                  { item with
                                      Name = "Warhammer"
                                      Kind = Weapon "warhammer" }
                              else
                                  item) }

              Expect.isNone (bram hammer "weapon" draws) "a hammer is a weapon"
              Expect.equal (bram hammer "his blade" "Bram draws his blade.") (Some "Bram has no blade") "but no blade"

              Expect.equal
                  (bram (without (fun _ -> false)) "gear" "Bram checks his gear.")
                  (Some "Bram has no gear")
                  "nothing"

              // An adjective claims more than the general word.
              refused "mira" "Mira swings her enchanted blade." "enchanted blade"
              refused "bram" "Bram draws his legendary weapon." "legendary weapon"
          }

          test "his light is any torch or lantern of the party here (#392)" {
              let holding name (holder: Holder) =
                  let rope = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")

                  let lit =
                      { rope with
                          Id = ItemId "lit"
                          Name = name
                          Holder = holder }

                  { world with
                      Items = world.Items.Add(lit.Id, lit) }

              let mira world words input = Objects.check world world.Characters[CharacterId "mira"] input (Some words)

              let steady = "Mira holds her light steady."
              let hers = HeldBy(CharacterId "mira")
              let brams = HeldBy(CharacterId "bram")

              Expect.equal (mira world "her light" steady) (Some "Mira has no light") "nobody has one"

              for name in [ "Torch"; "Lit Torch"; "Bundle of Torches"; "Hooded Lantern"; "Oil Lamp"; "Candle" ] do
                  Expect.isNone (mira (holding name hers) "her light" steady) $"her own {name}"
                  Expect.isNone (mira (holding name brams) "her light" steady) $"Bram's {name}"

              Expect.isNone
                  (mira (holding "Torch" brams) "light source" "Mira lifts her light source high.")
                  "by its other name"

              for name in [ "Lamplighter's Badge"; "Rope" ] do
                  Expect.isSome (mira (holding name hers) "her light" steady) $"no light: {name}"

              Expect.isSome (mira (holding "Torch" (InLocation world.PartyLocation)) "her light" steady) "on the ground"

              let spent = holding "Torch" brams

              let spent =
                  { spent with
                      Items =
                          spent.Items
                          |> Map.map (fun _ item ->
                              if item.Name = "Torch" then
                                  { item with
                                      Tags = item.Tags.Add "destroyed" }
                              else
                                  item) }

              Expect.isSome (mira spent "her light" steady) "destroyed"

              let apart = holding "Torch" brams

              let apart =
                  { apart with
                      Characters =
                          apart.Characters
                          |> Map.map (fun id character ->
                              if id = CharacterId "bram" then
                                  { character with
                                      Location = LocationId "elsewhere" }
                              else
                                  character) }

              Expect.isSome (mira apart "her light" steady) "with a hero who is elsewhere"

              Expect.isSome
                  (mira (holding "Torch" brams) "enchanted light" "Mira raises her enchanted light.")
                  "an adjective claims more"

              Expect.isSome
                  (mira (holding "Lantern" brams) "her torch" "Mira raises her torch.")
                  "a lantern is no torch"
          }

          test "words, not letters: 'she' is not 'shield'; 'crossbow' is not 'longsword'" {
              refused "mira" "Mira rings the bell she is carrying." "the bell she is carrying"
              refused "bram" "Bram aims his crossbow." "crossbow"
          }

          test "everyday supplies, the body and money in the purse are assumed" {
              allowed "bram" "Bram offers a swig from his flask." "flask"
              allowed "mira" "Mira shares her bread." "bread"
              allowed "mira" "Mira runs her hand along the wall." "hand"
              allowed "bram" "Bram pays with his silver." "silver"
          }

          test "a hurt is never missing gear (#249)" {
              for hurt in [ "wound"; "wounds"; "gash"; "cut"; "injury"; "bruises"; "scratch"; "burn"; "bite" ] do
                  allowed "bram" $"Bram pays Sister Maud two silver to look at his {hurt}." hurt

              refused "bram" "Bram looks at his wound, then throws his grappling hook." "grappling hook"
          }

          test "ordinary clothes and a bag are assumed, however they look (#285)" {
              allowed "mira" "Mira wipes her hands on her cloak." "her cloak"
              allowed "bram" "Bram stamps with his heavy boots." "heavy boots"
              allowed "mira" "Mira searches her satchel." "her satchel"
              allowed "mira" "Mira catches the foam in her empty pouch." "empty pouch"
              allowed "mira" "Mira gives her cloak to the old woman." "her cloak"
              allowed "mira" "Mira tears her cloak for bandages." "her cloak"
              allowed "mira" "Mira tears a strip from her cloak." "strip from her cloak"
              // Money and sales that are not of the garment.
              allowed "mira" "Bram sells the map while Mira pulls her cloak tight." "her cloak"
              allowed "mira" "Mira sells the fish and wipes her hands on her cloak." "her cloak"
              allowed "mira" "Mira pays two silver for the crossing and pulls her cloak tight." "her cloak"
              allowed "mira" "Mira exchanges a glance with Tam and pulls up her hood." "her hood"
              allowed "mira" "Mira tucks the payment into her pouch." "her pouch"
              allowed "mira" "Mira dries her cloak, then offers her sword for ten gold." "her cloak"
          }

          test "a special one, a sale and what a bag holds are still checked (#285)" {
              refused "mira" "Mira wraps herself in her magic cloak." "magic cloak"
              refused "mira" "Mira stamps with her enchanted boots." "her enchanted boots"
              refused "mira" "Mira pulls up the hood of her elven cloak." "elven cloak"
              refused "mira" "Mira raises her cloak of invisibility." "cloak of invisibility"
              refused "mira" "Mira sells her cloak to the smith." "her cloak"
              refused "mira" "Mira offers her cloak for sale." "her cloak"
              refused "mira" "Mira gives the smith her cloak for five gold." "her cloak"
              refused "mira" "Mira asks two silver for her old boots." "old boots"
              refused "mira" "Mira drinks her antidote from her pouch." "antidote from her pouch"
              refused "mira" "Mira takes a healing potion from her pack." "healing potion"
              refused "mira" "Mira draws her dagger in her boot." "dagger in her boot"
              refused "mira" "Mira opens her map case." "her map case"
              refused "mira" "Mira pulls on her gauntlets." "her gauntlets"
          }

          test "a special one that is held passes (#285)" {
              let cloaked =
                  { world with
                      Items =
                          world.Items.Add(
                              ItemId "mira-cloak",
                              { Id = ItemId "mira-cloak"
                                Name = "Cloak of Elvenkind"
                                Kind = Gear
                                Description = ""
                                Holder = HeldBy(CharacterId "mira")
                                Quantity = 1
                                Tags = Set.empty }
                          ) }

              for words in [ "magic cloak"; "elven cloak"; "cloak of elvenkind" ] do
                  Expect.isNone
                      (Objects.check
                          cloaked
                          cloaked.Characters[CharacterId "mira"]
                          $"Mira raises her {words}."
                          (Some words))
                      words
          }

          test "British spelling and more of the body pass (#148)" {
              allowed "mira" "Mira tightens her armour." "her armour" // she wears Leather Armor
              allowed "mira" "Mira tightens the straps of her armour." "armour straps"
              allowed "mira" "Mira ties back her hair." "her hair"
              allowed "bram" "Bram strokes his beard." "his beard"
              allowed "mira" "Mira wipes her face." "her face"
              // Near misses: still refused, and the refusal shows the thing without the possessive.
              Expect.equal
                  (check "mira" "Mira raises her lantern." (Some "her lantern"))
                  (Some "Mira has no lantern")
                  "no her"

              Expect.equal
                  (check "mira" "Mira draws her colourful banner." (Some "her colourful banner"))
                  (Some "Mira has no colourful banner")
                  ""
          }

          test "no money when the purse is empty" {
              let broke =
                  { world.Characters[CharacterId "bram"] with
                      Purse = 0 }

              Expect.isSome (Objects.check world broke "Bram pays with his silver." (Some "silver")) ""
          }

          test "ammunition needs a weapon that shoots it" { refused "bram" "Bram nocks one of his arrows." "arrows" }

          test "an object without the actor's mark is what they act on, never refused" {
              allowed "mira" "Mira grabs a floating crate." "a floating crate"
              allowed "mira" "Mira studies the prints in the wet sand." "the prints"
              allowed "mira" "Mira tends a drunk who has gashed his hand." "his hand"
          }

          test "'with' marks the actor's own only before a determiner" {
              allowed "mira" "Mira tries to light a fire with soaked driftwood." "soaked driftwood"
              refused "mira" "Mira opens the door with the hold's master key." "master key"
              refused "mira" "Mira opens the door with the hold's master key." "the hold's master key"
              refused "mira" "Mira cuts the net using her silver dagger." "silver dagger"
          }

          test "an attack with no object words is checked against the weapon the player names" {
              let attack who input =
                  let action =
                      { Actor = CharacterId who
                        Intent = input
                        Kind = Attack(CharacterId "wolf", None) }

                  Objects.checkAction "" world (world.Characters[CharacterId who]) input action None

              Expect.isSome (attack "bram" "Bram fires his crossbow at the wolf.") "crossbow"
              Expect.isNone (attack "bram" "Bram swings his longsword at the wolf.") "longsword is held"
              Expect.isNone (attack "bram" "Bram attacks the wolf.") "no weapon named"
              Expect.isNone (attack "bram" "Bram grabs a spear from the rack and throws it.") "not his own"
          }

          test "a foe's weapon the attacker avoids is not the attacker's (#147)" {
              let attack who input =
                  let action =
                      { Actor = CharacterId who
                        Intent = input
                        Kind = Attack(CharacterId "wolf", None) }

                  Objects.checkAction "" world (world.Characters[CharacterId who]) input action None

              Expect.isNone (attack "mira" "Mira ducks his axe and stabs the wolf.") "the foe's axe"
              Expect.isNone (attack "mira" "Mira ducks under his axe and stabs the wolf.") "under the foe's axe"
              Expect.isNone (attack "bram" "Bram parries its sword and cuts at the wolf.") "parries its"
              // Near misses: the attacker's own weapon, which they do not hold, is still refused.
              Expect.equal (attack "mira" "Mira swings her axe at the wolf.") (Some "Mira has no axe") "her own axe"

              Expect.equal
                  (attack "mira" "Mira grabs her axe and swings at the wolf.")
                  (Some "Mira has no axe")
                  "grabs her own axe"

              Expect.equal
                  (attack "mira" "Mira ducks his axe and swings her greataxe at the wolf.")
                  (Some "Mira has no greataxe")
                  "the next weapon is hers"

              Expect.equal
                  (attack "bram" "Bram dodges its claws and fires his crossbow at the wolf.")
                  (Some "Bram has no crossbow")
                  "dodges, then his own crossbow"
          }

          test "a bolt with no shooting in the text is not ammunition (#147)" {
              allowed "bram" "Bram bars the door with the bolt." "the bolt"
              allowed "mira" "Mira draws the bolt on the gate." "the bolt"
              refused "bram" "Bram fires his bolts at the wolf." "his bolts"
              refused "bram" "Bram loads a bolt from his quiver." "his quiver"
          }

          test "the copy call is skipped when nothing in the text can mark an object as the actor's own" {
              Expect.isFalse (Objects.mayCue "Fenn asks the guard for directions to the fish market.") "no cue"
              Expect.isFalse (Objects.mayCue "Bram flies up to the cave.") "no cue"
              Expect.isTrue (Objects.mayCue "Mira uses her healing potion on Bram.") "her"
              Expect.isTrue (Objects.mayCue "Hilde opens the door with the hold's master key.") "with"
              Expect.isTrue (Objects.mayCue "Pip blows the horn he carries.") "carries"
          }

          test "another person's thing needs that person named before the his, her or their" {
              let other who input words = Objects.otherOwnerNamed world (CharacterId who) input words

              // Where one word fits both (#311; PronounsTests has the rest).
              Expect.isTrue
                  (other "bram" "Bram asks Old Tam if he can borrow his oilskin coat." "oilskin coat")
                  "Old Tam's coat"

              Expect.isTrue
                  (other "bram" "Bram asks Tam to lend him his boat hook." "his boat hook")
                  "last word of the name"

              Expect.isFalse
                  (other "mira" "Mira asks Old Tam if she can borrow his oilskin coat." "oilskin coat")
                  "his is never hers: nothing to ask"

              Expect.isFalse (other "mira" "Mira unlocks the chest with its key." "key") "its: never hers"
              Expect.isFalse (other "mira" "Mira drinks from her flask." "flask") "nobody else named"
              Expect.isFalse (other "bram" "Bram fires his crossbow at the wolf." "crossbow") "the wolf comes after"
              Expect.isFalse (other "mira" "Mira uses her healing potion on Bram." "healing potion") "Bram comes after"
              Expect.isFalse (other "mira" "Mira asks Old Tam for the master key." "master key") "no possessive"
              Expect.isFalse (other "mira" "Mira asks Old Tam about his boat." "lantern") "words not in the text"
              Expect.isFalse (other "mira" "Mira asks Old Tam about his boat." "") "empty"
              Expect.isFalse (other "bram" "Bram tells the wolf to drop its bone." "bone") "its: never his (#311)"
              Expect.isFalse (other "bram" "Bram opens the chest with its key while Old Tam watches." "key") "Tam after"
          }

          test "the lack question is asked of ordinary things only (#456)" {
              let bram = world.Characters[CharacterId "bram"]
              Expect.isTrue (Objects.asksLack bram "his ribs" "Bram has no ribs") "a thing"
              Expect.isFalse (Objects.asksLack bram "his money" "Bram has no money") "the sheet settles money"

              Expect.isFalse
                  (Objects.asksLack bram "his arrows" "Bram has no weapon that shoots arrows")
                  "and ammunition"

              Expect.isFalse
                  (Objects.asksLack bram "his legendary blade" "Bram has no legendary blade")
                  "a claim of more than an ordinary thing"
          }

          test "a refusal is let go only when every order is sure (#456)" {
              let odds none has other = Some(Map [ "NONE", none; "HAS", has; "OTHER", other ])
              Expect.isTrue (Objects.notLacking [ odds 0.1 0.5 0.4; odds 0.3 0.0 0.7 ]) "HAS and OTHER count together"
              Expect.isFalse (Objects.notLacking [ odds 0.1 0.5 0.4; odds 0.4 0.3 0.3 ]) "one order unsure"
              Expect.isFalse (Objects.notLacking [ odds 0.0 0.0 1.0; None ]) "no odds"
              Expect.isFalse (Objects.notLacking []) "not asked"
          }

          test "the owner question says someone else's only when every order is sure" {
              let odds (own: float) (other: float) = Some(Map [ "OWN", own; "OTHER", other ])
              Expect.isTrue (Objects.someoneElses [ odds 0.0 1.0; odds 0.2 0.8 ]) "both sure"
              Expect.isFalse (Objects.someoneElses [ odds 0.0 1.0; odds 0.5 0.5 ]) "one order unsure"
              Expect.isFalse (Objects.someoneElses [ odds 0.0 1.0; None ]) "missing odds"
              Expect.isFalse (Objects.someoneElses [ odds 0.0 0.3; odds 0.0 0.3 ]) "thin odds"
              Expect.isFalse (Objects.someoneElses []) "no odds"
          }

          test "words the player did not write, empty and null are never refused" {
              allowed "mira" "Mira climbs the cliff." "her leather satchel"
              Expect.isNone (check "mira" "Mira climbs." None) "none"
              allowed "mira" "Mira climbs." ""
              allowed "mira" "Mira climbs." "null"
          } ]

[<Tests>]
let thrownGear =
    testList
        "thrown gear (#125)"
        [ test "an attack with thrown SRD gear needs no possessive to be checked" {
              let attack who input =
                  Objects.checkAction
                      ""
                      world
                      (world.Characters[CharacterId who])
                      input
                      { Actor = CharacterId who
                        Intent = input
                        Kind = Attack(CharacterId "wolf", None) }
                      None

              Expect.equal
                  (attack "bram" "Bram throws a flask of alchemist's fire at the wolf.")
                  (Some "Bram has no alchemist's fire")
                  "nobody holds it"

              Expect.isNone (attack "bram" "Bram casts acid splash at the wolf.") "a cantrip, not a vial of acid"
              Expect.isNone (Objects.gearNamed "Bram hurls a stone from the beach at the wolf.") "a stone is not gear"
          }

          test "a spell on the sheet needs no thing in hand; one that lands with a blow needs its weapon" {
              let mira =
                  { world.Characters[CharacterId "mira"] with
                      Spells = Some(Set [ "burning-hands"; "true-strike"; "light" ]) }

              let castAs line spell =
                  Objects.checkAction
                      ""
                      world
                      mira
                      line
                      { Actor = mira.Id
                        Intent = "Mira casts a spell"
                        Kind = Cast(SpellId spell, [ CharacterId "wolf" ]) }
                      (Some "crossbow")

              let cast = castAs "Mira throws it over the bandit with her crossbow."

              Expect.isNone
                  (castAs "Mira throws it over the bandit with the crossbow." "burning-hands")
                  "the crossbow is the bandit's"

              Expect.isNone (cast "burning-hands") "a spell on the sheet, whatever she holds"
              Expect.isSome (cast "true-strike") "a blow with a weapon"
              Expect.isSome (cast "light") "a light on a thing she has not got"
              Expect.isSome (cast "fireball") "not on the sheet"
          }

          test "a check that throws SRD gear needs it held too (#129)" {
              let asChecked who input copied =
                  Objects.checkAction
                      ""
                      world
                      (world.Characters[CharacterId who])
                      input
                      { Actor = CharacterId who
                        Intent = input
                        Kind = Check("aiming a flask", AbilityCheck Dexterity, Medium, Normal, None) }
                      copied

              Expect.equal
                  (asChecked "bram" "Bram throws a flask of alchemist's fire at the wolf." None)
                  (Some "Bram has no alchemist's fire")
                  "the model made the throw a Dexterity check"

              Expect.equal
                  (asChecked "bram" "Bram throws a flask of alchemist's fire at the wolf." (Some "flask"))
                  (Some "Bram has no alchemist's fire")
                  "whatever the copy call gave"

              Expect.equal
                  (asChecked "mira" "Mira scatters caltrops across the path." None)
                  (Some "Mira has no caltrops")
                  "scattering"

              // Near misses: the gear is named but not thrown.
              Expect.isNone (asChecked "mira" "Mira asks the smith for a flask of oil." None) "asked for, not thrown"
              Expect.isNone (asChecked "mira" "Mira looks for caltrops on the road." None) "looked for"

              Expect.isNone
                  (asChecked "bram" "Bram throws his cloak aside and then searches for a flask of oil." None)
                  "another clause"

              Expect.isNone
                  (asChecked "bram" "Bram hurls a stone from the beach at the wolf." None)
                  "a stone is not gear"
          }

          test "a thrown-gear check refuses only the thrower and still checks the copied words (#129)" {
              let checkFor (current: World) who input copied =
                  Objects.checkAction
                      ""
                      current
                      current.Characters[CharacterId who]
                      input
                      { Actor = CharacterId who
                        Intent = input
                        Kind = Check("a check", AbilityCheck Dexterity, Medium, Normal, None) }
                      copied

              let line = "Bram throws a flask of oil at the wolf while Mira climbs the cliff."
              Expect.equal (checkFor world "bram" line None) (Some "Bram has no flask of oil") "the thrower"
              Expect.isNone (checkFor world "mira" line None) "Mira only climbs"

              Expect.isNone
                  (checkFor world "mira" "Mira climbs the cliff and Bram throws a flask of oil at the wolf." None)
                  "named after Mira, Bram is the thrower"

              Expect.equal
                  (checkFor world "bram" "He throws a flask of oil at the wolf." None)
                  (Some "Bram has no flask of oil")
                  "no name before it"

              // Held gear passes, and the copied words are still checked.
              let holding =
                  { world with
                      Items =
                          world.Items.Add(
                              ItemId "bram-oil",
                              { Id = ItemId "bram-oil"
                                Name = "Flask of Oil"
                                Kind = Gear
                                Description = ""
                                Holder = HeldBy(CharacterId "bram")
                                Quantity = 1
                                Tags = Set.empty }
                          ) }

              Expect.isNone (checkFor holding "bram" "Bram throws a flask of oil at the wolf." None) "held"

              Expect.equal
                  (checkFor
                      holding
                      "bram"
                      "Bram throws a flask of oil from his crossbow case."
                      (Some "his crossbow case"))
                  (Some "Bram has no crossbow case")
                  "held gear, but the copied thing is still checked"
          } ]

[<Tests>]
let wholeWordTests =
    let withPlaceText (text: string) =
        let place = world.Locations[world.PartyLocation]

        { world with
            Locations = world.Locations.Add(place.Id, { place with Description = text }) }

    let thrown (current: World) =
        Objects.checkAction
            ""
            current
            current.Characters[CharacterId "bram"]
            "Bram throws a flask of oil at the wolf."
            { Actor = CharacterId "bram"
              Intent = "Bram throws a flask of oil"
              Kind = Attack(CharacterId "wolf", None) }
            None

    testList
        "whole words in the object check (#157)"
        [ test "thrown gear is not found in 'soil'" {
              Expect.equal
                  (thrown (withPlaceText "damp soil underfoot"))
                  (Some "Bram has no flask of oil")
                  "soil is not oil"

              Expect.equal (thrown (withPlaceText "a coil of wire")) (Some "Bram has no flask of oil") "coil is not oil"
          }

          test "'oil' as a word in the place text still counts" {
              Expect.isNone (thrown (withPlaceText "an oil lamp hangs by the cliff")) "an oil lamp"
              Expect.isNone (thrown (withPlaceText "Oil, spilled on stones")) "Oil, at the start"
          }

          test "an end-of-word match still holds for compounds: sword in Shortsword" {
              Expect.isNone (check "mira" "Mira points her sword at the wolf." (Some "sword")) "sword"
          }

          test "the cue is read at the word, not inside 'soil'" {
              Expect.isSome
                  (check "mira" "Mira wipes the soil and pours her oil on the rope." (Some "oil"))
                  "her oil is Mira's, and she has none"
          } ]

/// "His things" names nothing that anybody could lack (docs/design/honest-noes.md).
[<Tests>]
let placeholderTests =
    testList
        "a thing that is no thing"
        [ for words in [ "his things"; "his belongings"; "his stuff"; "all his things"; "his own things" ] do
              test words { Expect.isNone (check "bram" $"Bram takes {words} from the saddlebags." (Some words)) words }
          test "stuff of a kind is still a thing" {
              refused "bram" "Bram picks the lock with his lockpicking things." "his lockpicking things"
          } ]
