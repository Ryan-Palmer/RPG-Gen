/// The storybook's view of a story: sheets, packs, quests, places, journal and dice from the world fold.
module RPGGen.Server.Tests.StoryViewTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private fixture = Fixture.story
let private view = StoryView.ofStory fixture

let private memberNamed (name: string) (story: StoryView.StoryView) =
    story.Party |> List.find (fun character -> character.Name = name)

/// The fixture with one more page carrying `events`.
let private withPage (events: Event list) : Store.Story =
    let last = List.last fixture.Pages

    { fixture with
        Pages =
            fixture.Pages
            @ [ { last with
                    Number = last.Number + 1
                    Narration = Fixture.naming events
                    Events = events } ] }

[<Tests>]
let tests =
    testList
        "story view"
        [ test "a hero's features are on the view, and the page tells of a level that they gained there only (#595)" {
              let world = Evolve.ofPages fixture.Pages
              let hero = world.Characters[world.Party.Head]
              let story = withPage (Xp.gain hero (Srd.xpForLevel[hero.Level] - hero.Xp))
              let after = StoryView.ofStory story
              Expect.isNonEmpty after.Party.Head.Powers.Features "features"
              let gained = after.Journal |> List.map _.Gained
              Expect.isTrue (gained |> List.take fixture.Pages.Length |> List.forall List.isEmpty) "no page before"

              match List.last gained with
              | [ line ] -> Expect.stringStarts line $"{hero.Name} reaches level {hero.Level + 1}: " "the hero's line"
              | other -> failtest $"one line, not %A{other}"
          }

          test "the Party page lists the spells at work, with the caster and with whom they are on" {
              let world = Evolve.ofPages fixture.Pages
              let one, two = world.Party[0], world.Party[1]
              let haste = FeatureStarted(two, ClassFeatures.lasting world (Spelled("haste", one)) 10)
              let view = StoryView.ofStory (withPage [ haste ])

              let line =
                  $"{world.Characters[one].Name}'s Haste is on {world.Characters[two].Name} for 10 more minutes."

              Expect.equal (view.Party |> List.map _.Spells |> List.truncate 2) [ [ line ]; [ line ] ] "both"
          }

          test "a page tells of a boon made ready on it, and of a spell that is over, but not in a fight" {
              let world = Evolve.ofPages fixture.Pages
              let one, two = world.Party[0], world.Party[1]

              let under spell who = FeatureStarted(who, ClassFeatures.lasting world (Spelled(spell, one)) 1)

              let lasts round events =
                  let story = withPage events
                  let earlier, last = story.Pages |> List.splitAt fixture.Pages.Length

                  let view =
                      StoryView.ofStory
                          { story with
                              Pages = earlier @ (last |> List.map (fun page -> { page with Round = round })) }

                  Expect.isTrue
                      (view.Journal |> List.take fixture.Pages.Length |> List.forall _.Lasts.IsEmpty)
                      "no page before"

                  (List.last view.Journal).Lasts

              let name = world.Characters[one].Name

              Expect.equal
                  (lasts None [ under "bless" one; under "bless" two ])
                  [ $"{name}'s Bless will hold for ten minutes, or through a fight that begins in them." ]
                  "once"

              let over who = FeatureEnded(who, Spelled("bless", one), "its time ran out")
              let ended = ConcentrationEnded(one, "bless", "its duration ended")

              Expect.equal
                  (lasts None [ under "bless" one; under "bless" two; ended; over one; over two ])
                  [ $"{name}'s Bless is over." ]
                  "cast and over on one page"

              Expect.equal (lasts (Some 1) [ ended ]) [ $"{name}'s Bless is over." ] "in a fight only this"
              Expect.equal (lasts None [ over one; under "bless" one ]).Length 1 "cast again"

              Expect.equal (lasts None [ under "mage-armor" one ]) [] "eight hours"
              Expect.equal (lasts (Some 1) [ under "bless" one ]) [] "a fight's minute is ten rounds"
          }

          test "the gold that robbers ask for is on the view while the demand stands (#531)" {
              let world = Evolve.ofPages fixture.Pages
              let hero = world.Characters[world.Party.Head]

              let robber =
                  { hero with
                      Id = CharacterId "rask"
                      Name = "Rask"
                      Kind = NonPlayer
                      Attitude = Hostile
                      StatBlock = Some "bandit" }

              let one id side : Combatant =
                  { Id = id
                    Side = side
                    Initiative = 5
                    Zone = None }

              let demanded =
                  [ GoldChanged(hero.Id, 20)
                    CharacterCreated robber
                    FightBegan
                        { Round = 1
                          Order = [ one hero.Id PartySide; one robber.Id FoeSide ]
                          Timers = []
                          StartedOnPage = 1
                          Fled = None
                          Edges = None }
                    FoeAimed(robber.Id, FoeAim.Rob)
                    RansomAsked(robber.Id, 13) ]

              Expect.equal
                  (StoryView.ofStory (withPage demanded)).Demand
                  (Some { By = "Rask"; Sum = "13 gold" })
                  "shown"

              let over = demanded @ [ FightEnded FightEnd.Won ]
              Expect.isNone (StoryView.ofStory (withPage over)).Demand "gone with the fight"
              Expect.isNone view.Demand "none before"
          }

          test "round-page rolls (#95): initiative and death saves have dice; a lost or spent turn is not a refusal" {
              let world = Evolve.ofPages fixture.Pages
              let mira, bram = CharacterId "mira", CharacterId "bram"

              let roll kept =
                  { Faces = [ kept ]
                    Kept = kept
                    Modifier = 3
                    Total = kept + 3
                    Advantage = Normal }

              // A death save has no ability modifier; Exhaustion lowers its total (#150).
              let save kept penalty =
                  { roll kept with
                      Modifier = -penalty
                      Total = kept - penalty }

              let rolls =
                  [ Initiative([ mira; bram ], roll 12, 15)
                    DeathSave(bram, save 9 0, { Successes = 0; Failures = 1 })
                    Skipped(bram, "down")
                    Closed(mira, bram, Close) ]

              let views = StoryView.rollViews world rolls
              Expect.equal (views |> List.map _.Outcome) [ "initiative"; "failure"; "skipped"; "closed" ] "outcomes"

              let exhausted =
                  StoryView.rollViews
                      world
                      [ DeathSave(bram, save 12 6, { Successes = 0; Failures = 1 })
                        DeathSave(bram, save 16 6, { Successes = 1; Failures = 1 })
                        DeathSave(bram, save 20 6, DeathSaves.none) ]

              Expect.equal
                  (exhausted |> List.map _.Outcome)
                  [ "failure"; "success"; "success" ]
                  "the badge reads the total; a 20 on the die wakes"

              Expect.equal views.Head.Who "Mira, Bram" "a shared roll names everyone"
              Expect.isFalse (views |> List.exists (fun view -> view.Outcome = "refused")) "nothing reads as refused"

              let lines = Slice.rolls world rolls

              Expect.stringContains
                  lines
                  "- Mira, Bram: initiative rolled 12 + 3 = 15: 15"
                  "initiative for the Resolver"

              Expect.stringContains lines "- Bram: loses the turn (down)" "a skipped turn"
          }

          test "hit points that came back stand in the dice" {
              let world = Evolve.ofPages Fixture.story.Pages
              let mira, bram = CharacterId "mira", CharacterId "bram"
              let hp = world.Characters[bram].Hp

              let word targets =
                  { Actor = mira
                    Intent = "Mira prays"
                    Kind = Cast(SpellId "healing-word", targets) }

              let page =
                  { List.last Fixture.story.Pages with
                      Round = None
                      Actions = [ word [ bram ] ]
                      Rolls = [ Unrolled mira ]
                      Events = [ Healed(bram, 6, hp) ] }

              let shown page =
                  (StoryView.pageDice id world world page).Rolls
                  |> List.map (fun roll -> roll.Who, roll.What, roll.Outcome, roll.Regained)

              Expect.equal (shown page) [ "Mira", "heals Bram", "healed", Some 6 ] "a friend"
              Expect.equal (shown { page with Actions = [] }) [ "Bram", "is healed", "healed", Some 6 ] "a potion"

              let dice events =
                  (StoryView.pageDice id world world { page with Events = events }).Rolls
                  |> List.map (fun roll -> roll.Sides, roll.Faces, roll.Modifier, roll.Total, roll.Regained)

              Expect.equal (dice page.Events) [ None, [], 0, 0, Some 6 ] "an older page has no dice"

              Expect.equal
                  (dice (page.Events @ [ HealingRolled(bram, 4, [ 4; 3 ], 3) ]))
                  [ Some 4, [ 4; 3 ], 3, 10, Some 6 ]
                  "the roll, and what came back of it"

              Expect.equal
                  (dice [ Healed(bram, 3, hp); Healed(bram, 5, hp); HealingRolled(bram, 4, [ 2; 3 ], 0) ])
                  [ None, [], 0, 0, Some 3; Some 4, [ 2; 3 ], 0, 5, Some 5 ]
                  "dice go with their own heal"

              Expect.isEmpty
                  (shown
                      { page with
                          Events = [ Healed(bram, 0, hp) ] })
                  "nothing came back"

              let slept = page.Events @ [ LongRestEnded world.Clock ]
              Expect.isEmpty (shown { page with Events = slept }) "a long rest"

              // In a round: with the healer's turn.
              let combatant id initiative =
                  { Id = id
                    Side = PartySide
                    Initiative = initiative
                    Zone = None }

              let began =
                  FightBegan
                      { Round = 1
                        Order = [ combatant mira 15; combatant bram 10 ]
                        Timers = []
                        StartedOnPage = 0
                        Fled = None
                        Edges = None }

              let refused = Refused(bram, "Bram has no rope left")

              let round =
                  { page with
                      Round = Some 1
                      Rolls = [ Unrolled mira; refused ]
                      Events = began :: page.Events }

              let turns =
                  (StoryView.pageDice id world world round).Rolls |> List.map (fun roll -> roll.Outcome, roll.Turn)

              Expect.equal turns [ "healed", Some "mira"; "refused", Some "bram" ] "before the turn after hers"
          }

          test "damage dice stand with their own blow, and one shared roll stands once" {
              let world = Evolve.ofPages Fixture.story.Pages
              let mira, bram = CharacterId "mira", CharacterId "bram"

              let d20 =
                  { Faces = [ 15 ]
                    Kept = 15
                    Modifier = 2
                    Total = 17
                    Advantage = Normal }

              let blow hit = Attacked(mira, bram, "Shortsword", d20, 13, hit, false, (if hit then 5 else 0))

              let dice face =
                  [ { Sides = 6
                      Faces = [ face ]
                      Modifier = 1
                      From = None } ]

              let save = Checked(bram, SavingThrow Dexterity, 12, d20, true)

              let page =
                  { List.last Fixture.story.Pages with
                      Round = None
                      Actions = []
                      Rolls = [ blow true; blow false; blow true; save ]
                      Events =
                          [ DamageRolled(OfAttack(mira, bram), dice 4)
                            DamageRolled(OfSpellOnHit(mira, bram), dice 2)
                            DamageRolled(OfAttack(mira, bram), dice 3)
                            DamageRolled(OfArea(mira, "Burning Hands"), dice 6) ] }

              let shown =
                  (StoryView.pageDice id world world page).Rolls
                  |> List.map (fun roll ->
                      roll.What, roll.DamageDice |> Option.map (List.collect _.Faces) |> Option.defaultValue [])

              Expect.equal
                  shown
                  [ "attacks Bram with Shortsword", [ 4; 2 ]
                    "attacks Bram with Shortsword", []
                    "attacks Bram with Shortsword", [ 3 ]
                    "Burning Hands", [ 6 ]
                    "Dexterity saving throw", [] ]
                  "each hit its own, the spell's dice with its blow, the shared roll before its saves"

              let flat =
                  [ { Sides = 1
                      Faces = []
                      Modifier = 1
                      From = None } ]

              let punched =
                  { page with
                      Rolls = [ blow true; blow true ]
                      Events = [ DamageRolled(OfAttack(mira, bram), flat); DamageRolled(OfAttack(mira, bram), dice 3) ] }

              Expect.equal
                  ((StoryView.pageDice id world world punched).Rolls |> List.map _.DamageDice)
                  [ None; Some(dice 3) ]
                  "a blow with no die takes nobody else's"
          }

          test "a fall tells its dice and what it did" {
              let world = Evolve.ofPages Fixture.story.Pages
              let bram = CharacterId "bram"

              let dice =
                  [ { Sides = 6
                      Faces = [ 4; 5 ]
                      Modifier = 0
                      From = None } ]

              let page =
                  { List.last Fixture.story.Pages with
                      Round = None
                      Actions = []
                      Rolls = []
                      Events =
                          [ Damaged(bram, 6, Bludgeoning, "a fall", world.Characters[bram].Hp)
                            DamageRolled(OfHazard bram, dice) ] }

              Expect.equal
                  ((StoryView.pageDice id world world page).Rolls
                   |> List.map (fun roll -> roll.What, roll.Damage, roll.DamageDice))
                  [ "is hurt", Some 6, Some dice ]
                  "9 rolled, 6 taken"
          }

          test "a spell that never misses stands in the dice with its damage" {
              let world = Evolve.ofPages Fixture.story.Pages
              let mira, bram = CharacterId "mira", CharacterId "bram"
              let target = world.Characters[bram]

              let page =
                  { List.last Fixture.story.Pages with
                      Round = None
                      Actions =
                          [ { Actor = mira
                              Intent = "Mira casts Magic Missile"
                              Kind = Cast(SpellId "magic-missile", [ bram ]) } ]
                      Rolls = [ Unrolled mira ]
                      Events = [ Damaged(bram, 10, Force, "Mira's Magic Missile", target.Hp) ] }

              let rolls = (StoryView.pageDice id world world page).Rolls

              Expect.equal
                  (rolls |> List.map (fun roll -> roll.Who, roll.What, roll.Outcome, roll.Damage))
                  [ "Mira", "strikes Bram with Magic Missile", "hit", Some 10 ]
                  "who, whom, what and how much"

              let shown rolls =
                  (StoryView.pageDice id world world { page with Rolls = rolls }).Rolls
                  |> List.map (fun roll -> roll.What, roll.Damage)

              let dart = "strikes Bram with Magic Missile", Some 10
              Expect.equal (shown [ Unrolled mira; Unrolled mira ]) [ dart ] "once, whatever else the caster did"

              let save =
                  Checked(
                      bram,
                      SavingThrow Constitution,
                      10,
                      { Faces = [ 12 ]
                        Kept = 12
                        Modifier = 2
                        Total = 14
                        Advantage = Normal },
                      true
                  )

              Expect.equal (shown [ save ] |> List.head) dart "before the save of one who holds on to a spell"

              let fire =
                  { page with
                      Events = [ Damaged(bram, 3, Fire, "a fallen lantern", target.Hp) ] }

              Expect.isEmpty (StoryView.pageDice id world world fire).Rolls "only what the spell did"

              let tried held (total: int) =
                  let roll =
                      { Faces = [ total - 2 ]
                        Kept = total - 2
                        Modifier = 2
                        Total = total
                        Advantage = Normal }

                  ConcentrationTried(bram, "bless", 10, roll, held)

              let holds round =
                  { page with
                      Round = round
                      Events = page.Events @ [ tried true 14 ] @ page.Events @ [ tried false 5 ] }

              for round in [ None; Some 2 ] do
                  Expect.equal
                      ((StoryView.pageDice id world world (holds round)).Rolls
                       |> List.map (fun roll -> roll.Who, roll.What, roll.Total, roll.Against, roll.Outcome))
                      [ "Mira", "strikes Bram with Magic Missile", 0, "", "hit"
                        "Bram", "keeps Bless in mind", 14, "DC 10", "success"
                        "Bram", "keeps Bless in mind", 5, "DC 10", "failure" ]
                      "a blow that tried the hold on a spell, whether it held or not"
          }

          test "an attack with two dice says why, each its own reason" {
              let world = Evolve.ofPages Fixture.story.Pages
              let mira, bram = CharacterId "mira", CharacterId "bram"

              let shot advantage =
                  Attacked(
                      mira,
                      bram,
                      "Shortbow",
                      { Faces = (if advantage = Normal then [ 6 ] else [ 6; 9 ])
                        Kept = 6
                        Modifier = 5
                        Total = 11
                        Advantage = advantage },
                      12,
                      false,
                      false,
                      0
                  )

              let page =
                  { List.last Fixture.story.Pages with
                      Actions = []
                      Rolls = [ shot Normal; shot Disadvantage; shot Advantage; shot Disadvantage ]
                      Events = [ TwoDice(mira, "it is a long shot"); TwoDice(mira, "from hiding") ] }

              for round in [ None; Some 1 ] do
                  Expect.equal
                      ((StoryView.pageDice id world world { page with Round = round }).Rolls |> List.map _.Reason)
                      [ None
                        Some "The lower of two dice: it is a long shot"
                        Some "The higher of two dice: from hiding"
                        // A page from before the reasons were kept.
                        None ]
                      $"{round}"
          }

          // docs/design/honest-noes.md: nearly every one of these on a page sat on somebody the player spoke to or paid.
          test "that somebody outside the party does not act is no ✕ of the player's" {
              let world = Evolve.ofPages Fixture.story.Pages

              let other =
                  { world.Characters[CharacterId "mira"] with
                      Id = CharacterId "mill-warden"
                      Name = "The Mill-Warden" }

              let world =
                  { world with
                      Characters = world.Characters.Add(other.Id, other) }

              let told reason =
                  let page =
                      { List.last Fixture.story.Pages with
                          Round = None
                          Input = "The warden dresses Bram's wound for a gold."
                          Actions = []
                          Events = []
                          Rolls = [ Refused(other.Id, reason) ] }

                  (StoryView.pageDice id world world page).Rolls.Length

              Expect.equal (told Commands.onlyTheParty) 0 "named or not"
              Expect.equal (told "it has no such breath") 1 "another refusal stays"
          }

          test "the party in sheet order, with class, level, HP, AC and coin" {
              Expect.equal (view.Party |> List.map _.Name) [ "Mira"; "Bram" ] "party members in sheet order"
              let mira = memberNamed "Mira" view
              Expect.equal mira.ClassName (Some "Rogue") "class display name"
              Expect.equal mira.Level 1 "level"
              Expect.equal (mira.Hp, mira.HpMax) (9, 9) "HP"
              Expect.equal mira.ArmorClass 14 "AC"
              Expect.equal mira.Purse 8 "coin in gold"
              Expect.equal mira.Life "alive" "life as a word"

              Expect.equal
                  (mira.Abilities |> List.map _.Key)
                  [ "STR"; "DEX"; "CON"; "INT"; "WIS"; "CHA" ]
                  "all six abilities"

              let dexterity = mira.Abilities |> List.find (fun ability -> ability.Key = "DEX")

              Expect.equal
                  (dexterity.Score, dexterity.Modifier, dexterity.Save)
                  (16, 3, true)
                  "Dex 16 is +3, save proficient"

              Expect.contains
                  (mira.Skills |> List.map (fun skill -> skill.Name, skill.Expertise))
                  ("Stealth", true)
                  "expertise shown"
          }

          test "items carry their category and whether they are equipped, equipped first" {
              let mira = memberNamed "Mira" view
              let bram = memberNamed "Bram" view

              let item (name: string) (character: StoryView.MemberView) =
                  character.Items |> List.find (fun item -> item.Name = name)

              Expect.isTrue (item "Shortsword" mira).Equipped "the shortsword is in hand"
              Expect.isFalse (item "Dagger" mira).Equipped "the dagger is carried, not equipped"
              Expect.equal (item "Leather Armor" mira).Category "armor" "body armour"
              Expect.equal (item "Shield" bram).Category "shield" "a shield is its own category"
              Expect.equal (item "Rope" mira).Category "gear" "gear"

              Expect.isTrue
                  (mira.Items |> List.takeWhile _.Equipped |> List.length = 2)
                  "both equipped items come first"
          }

          test "a pack from a kit says what it holds, to the player and to the DM" {
              let pack =
                  { Id = ItemId "mira-pack"
                    Name = "Burglar's Pack"
                    Kind = Gear
                    Description = ""
                    Holder = HeldBy(CharacterId "mira")
                    Quantity = 1
                    Tags = Set.empty }

              let story = StoryView.ofStory (withPage [ ItemCreated pack ])
              let shown = (memberNamed "Mira" story).Items |> List.find (fun item -> item.Name = pack.Name)
              Expect.stringContains shown.Description "rope" "the note on it"
              Expect.stringContains shown.Description "oil (7 flasks), 5 rations" "with how many are left"
              Expect.stringContains story.TableSheet "Burglar's Pack (holds" "the DM's sheet"

              let described =
                  StoryView.ofStory (
                      withPage
                          [ ItemCreated
                                { pack with
                                    Description = "Patched twice." } ]
                  )

              Expect.stringContains described.TableSheet "Burglar's Pack (holds" "and with a note of its own"
          }

          test "a destroyed item leaves the pack" {
              let story = StoryView.ofStory (withPage [ ItemDestroyed(ItemId "mira-dagger", "lost in the surf") ])
              let names = (memberNamed "Mira" story).Items |> List.map _.Name
              Expect.isFalse (names |> List.contains "Dagger") "no dagger"
              Expect.contains names "Rope" "the rest are still there"
          }

          test
              "an item's card: a weapon's numbers in its holder's hands, armour's, and what an ordinary thing is for (#648)" {
              let world = Evolve.ofPages fixture.Pages
              let mira = memberNamed "Mira" view
              let hero = world.Characters[CharacterId "mira"]
              let named (name: string) = mira.Items |> List.find (fun item -> item.Name = name)
              let sword = named "Shortsword"
              let line = Sheet.attackWith world hero (Some(ItemId sword.Id))

              Expect.stringContains sword.Facts.Head $"{line.ToHit} to hit, {Dice.format line.Damage}" "her own numbers"
              Expect.contains sword.Facts "A trader gives about 5 gold" "half of the price"
              Expect.contains (named "Leather Armor").Facts "Armour Class 11, plus Dexterity" "armour"
              Expect.stringContains (named "Rope").About "climbing" "what it is for"
          }

          test "every picture of a thing is a file, and a thing with a name of its own has its kind's (#649)" {
              let root = System.IO.Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "web", "items")
              let slug (name: string) = name.Replace("'", "").Replace(' ', '-')

              let missing =
                  ItemPicture.pictured
                  |> Set.filter (fun name ->
                      not (System.IO.File.Exists(System.IO.Path.Combine(root, slug name + ".webp"))))

              Expect.isEmpty missing "each is painted"

              let world = Evolve.ofPages fixture.Pages
              let rope = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")
              let file (name: string) = ItemPicture.file { rope with Name = name; Kind = Gear }

              Expect.equal
                  ([ "Nim's Burglar's Pack"
                     "the miller's iron key"
                     "Flask of Oil"
                     "Torches"
                     "Ring of Keys"
                     "Letter from the abbot"
                     "Silver Compass"
                     "Potion of Healing"
                     "a humming" ]
                   |> List.map file)
                  [ Some "burglars-pack"
                    Some "key"
                    Some "oil"
                    Some "torch"
                    Some "key"
                    Some "letter"
                    Some "compass"
                    Some "potion-of-healing"
                    None ]
                  "by what they are"

              Expect.equal
                  (ItemPicture.file
                      { rope with
                          Name = "Dawnbreaker"
                          Kind = Weapon "longsword" })
                  (Some "longsword")
                  "a named blade"
          }

          test "a pack's card lists what is left in it (#648)" {
              let world = Evolve.ofPages fixture.Pages
              let hero = world.Characters[CharacterId "mira"]
              let pack = world.Items.Values |> Seq.find (fun item -> item.Name = "Rope")

              let pack =
                  { pack with
                      Name = "Scholar's Pack"
                      Description = ""
                      Kind = Gear }

              Expect.contains (Packs.told world pack) "parchment (10 sheets)" "its sheets"
              Expect.contains (ItemFacts.facts world hero pack) "A trader gives about 20 gold" "what it brings"
          }

          test "conditions are listed by name" {
              let story = StoryView.ofStory (withPage [ ConditionAdded(CharacterId "bram", Poisoned, None) ])
              Expect.equal (memberNamed "Bram" story).Conditions [ "Poisoned" ] "poisoned"
          }

          test "quests with status and outcome" {
              let quest = view.Quests |> List.exactlyOne
              Expect.equal quest.Status "completed" "the fixture's quest ends on page 6"
              Expect.isSome quest.Outcome "with its outcome"
          }

          test "places: exactly one is here, and hidden exits stay hidden" {
              Expect.equal (view.Map.Places |> List.filter _.Here |> List.length) 1 "one place is here"

              let story =
                  StoryView.ofStory (
                      withPage
                          [ ExitAdded(
                                LocationId "cliff-foot",
                                { To = LocationId "old-ferry-landing"
                                  Label = "a secret stair"
                                  Tags = set [ "hidden" ] }
                            ) ]
                  )

              let labels = story.Map.Places |> List.collect _.Ways |> List.map _.Label
              Expect.isFalse (labels |> List.contains "a secret stair") "hidden exit not shown"
              Expect.contains labels "walk along the shore" "open exits shown"
          }

          test "the DM's notebook never reaches the page" {
              let notebook, lines = Fixture.hiddenNotebook "must-not-show"
              let story = withPage [ NotebookUpdated notebook ]
              let last = List.last story.Pages

              let plotted =
                  { story with
                      Pages =
                          (story.Pages |> List.take (story.Pages.Length - 1))
                          @ [ { last with Plotted = Some notebook } ] }

              Expect.equal plotted.World.Notebook notebook "the notebook did reach the world"
              let text = Json.serialize (StoryView.ofStory plotted)

              for line in lines do
                  Expect.isFalse (text.Contains line) $"'{line}' is not in the JSON"
          }

          test "the journal has every page with its number, and dice have names and outcomes" {
              Expect.equal (view.Journal |> List.map _.Number) [ 0..8 ] "one entry per page"
              Expect.equal view.Journal[3].Input fixture.Pages[3].Input "with what the player typed"
              let attack = view.Dice[6].Rolls |> List.find (fun roll -> roll.What.StartsWith "attacks")
              Expect.equal attack.Who "Bram" "a name, not an id"
              Expect.equal attack.Against "AC 10" "against the target's AC"
              Expect.equal (attack.Outcome, attack.Damage) ("hit", Some 7) "hit for 7"
              let check = view.Dice[6].Rolls.Head
              Expect.equal (check.What, check.Against, check.Outcome) ("Deception check", "DC 15", "success") "a check"
              Expect.isEmpty view.Dice[1].Rolls "no-roll actions leave no dice"
          }

          test "words splits case names" {
              Expect.equal (Text.spaced "SleightOfHand") "Sleight of Hand" "spaced, 'of' lower case"
              Expect.equal (Text.spaced "Stealth") "Stealth" "one word unchanged"
          }

          test "a drawn portrait reaches its member's card; undrawn ones stay empty" {
              let drawn (CharacterId id) = if id = "mira" then Some $"portraits/{id}.png" else None
              let story = StoryView.ofStoryWith drawn fixture
              Expect.equal (memberNamed "Mira" story).Portrait (Some "portraits/mira.png") "Mira's portrait"
              Expect.isNone (memberNamed "Bram" story).Portrait "Bram not drawn yet"
              Expect.isNone (memberNamed "Mira" view).Portrait "ofStory draws none"
          }

          test "a changed look: the cameo is the newest portrait drawn, the earlier ones are kept for the sheet (#44)" {
              let story =
                  withPage
                      [ DescriptionUpdated(EntityRef.Character(CharacterId "mira"), "a fresh scar across her cheek") ]

              let miraLooks = Portraits.paths story.Pages |> Map.find (CharacterId "mira")
              Expect.equal miraLooks.Length 2 "two looks"
              let scarred = List.item 1 miraLooks

              let drawnOnly (drawn: string list) = StoryView.ofStoryDrawn (fun path -> List.contains path drawn) story
              let mira (drawn: string list) = memberNamed "Mira" (drawnOnly drawn)

              Expect.equal
                  ((mira [ "portraits/mira.png" ]).Portrait, (mira [ "portraits/mira.png" ]).EarlierPortraits)
                  (Some "portraits/mira.png", [])
                  "the new look not drawn yet: the old cameo"

              let both = mira [ "portraits/mira.png"; scarred ]

              Expect.equal
                  (both.Portrait, both.EarlierPortraits)
                  (Some scarred, [ "portraits/mira.png" ])
                  "the new cameo, the old one in history"

              Expect.equal ((mira []).Portrait, (mira []).EarlierPortraits) (None, []) "nothing drawn"

              Expect.equal
                  (memberNamed "Bram" (drawnOnly [ "portraits/bram.png"; scarred ])).Portrait
                  (Some "portraits/bram.png")
                  "Bram's own"
          } ]
