/// Animals in the party (#319, docs/design/animals.md): the fixture's wolf, and Old Tam taken for a stray that was made
/// as a commoner.
module RPGGen.Core.Tests.AnimalTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"
let private wolfId = CharacterId "wolf"
let private stray = CharacterId "old-tam"

let private joinedWolf, _ = apply world [ JoinParty(wolfId, "fighter") ]
let private joinedStray, strayEvents = apply world [ JoinParty(stray, "mastiff") ]

let private change who (update: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Add(who, update current.Characters[who]) }

let private refusal (current: World) (op: Op) =
    match Decide.applyOps (ctx [ 4 ]) current [ op ] with
    | _, [], [ rejection ] -> String.concat "; " rejection.Errors
    | _, events, rejected -> failtestf "not refused: %A %A" events rejected

let private gear (name: string) (category: ItemCategory) (key: string option) (toward: string) : Op =
    CreateItem
        { Name = name
          Description = ""
          Category = category
          SrdKey = key
          Worth = None
          Destination = Destination toward
          Quantity = 1 }

let private ask food : Recruit.Ask =
    { Who = wolfId
      By = mira
      Skill = Persuasion
      Food = food }

let private withFight (foes: string list) (current: World) =
    let combatant side id initiative zone =
        { Id = id
          Side = side
          Initiative = initiative
          Zone = zone }

    let fight =
        { Round = 1
          Order =
            [ for index, id in List.indexed current.Party do
                  combatant PartySide id (20 - index) None
              for index, id in List.indexed foes do
                  combatant FoeSide (CharacterId id) (5 - index) (Some Close) ]
          Timers = []
          StartedOnPage = 1
          Fled = None
          Edges = None }

    Evolve.fold
        current
        [ for id in foes do
              AttitudeChanged(CharacterId id, Hostile)
          FightBegan fight ]

[<Tests>]
let tests =
    testList
        "animals in the party (#319)"
        [ test "a stray that fought before it joined has its own bite, not Bare Hands" {
              let bite = Sheet.attackWith joinedStray joinedStray.Characters[stray] None

              let fought =
                  change
                      stray
                      (fun person ->
                          { person with
                              FightsWith = Some OwnThing.BareHands })
                      world

              let joined, _ = apply fought [ JoinParty(stray, "mastiff") ]
              Expect.equal (Sheet.attackWith joined joined.Characters[stray] None) bite "as one that never fought"
              Expect.equal bite.Name "Bite" "a bite"
          }

          test "every animal has a stat block, and only the old ones are the Resolver's to write" {
              for key in World.animals do
                  let block = Expect.wantSome (Srd.tryStatBlock key) key

                  Expect.equal
                      (10 + Rules.modifier block.Abilities.Dex)
                      block.Ac
                      $"{key}: its Armour Class is its Dexterity's"

              Expect.equal
                  (CompanionCheck.beasts |> List.map CompanionCheck.blockKey |> Set.ofList)
                  World.animals
                  "one choice for each"

              let offered = World.animals |> Set.filter (fun key -> List.contains key Srd.statBlockKeys)
              Expect.equal offered (set [ "wolf"; "brown-bear"; "giant-rat" ]) "as before"
          }

          test "a wolf joins with its own block: no class, no kit" {
              let before, after = wolf world, wolf joinedWolf
              Expect.equal joinedWolf.Party [ mira; bram; wolfId ] "in the party"
              Expect.equal (after.Class, after.StatBlock, after.Attacks) (None, Some "wolf", before.Attacks) "its block"
              Expect.equal (after.Hp, after.ArmorClass, after.Level) (before.Hp, before.ArmorClass, 1) "its figures"
              Expect.equal (World.itemsHeldBy wolfId joinedWolf) [] "nothing given"
              Expect.equal after.Concept "a wolf that joined the party" "what it is, and no more"
              Expect.equal (Invariants.check world joinedWolf) [] "invariants"
          }

          test "a stray made as a commoner takes its animal's block, and its club is gone" {
              let after = joinedStray.Characters[stray]
              Expect.equal (after.Class, after.StatBlock) (None, Some "mastiff") "a dog"
              Expect.equal (after.Attacks |> List.map _.Name) [ "Bite" ] "it bites"
              Expect.equal (after.Hp.Max, after.ArmorClass) (5, 12) "the mastiff's figures"
              Expect.isEmpty after.Equipped "nothing worn"

              Expect.isTrue
                  (World.itemsHeldBy stray joinedStray |> List.forall _.Tags.Contains("destroyed"))
                  "no club left"

              Expect.isFalse (strayEvents |> List.exists _.IsItemDestroyed) "and nothing told of it"
              Expect.equal (Invariants.check world joinedStray) [] "invariants"

              let hurt =
                  world
                  |> change stray (fun who ->
                      { who with
                          Hp = { who.Hp with Current = 1 } })

              let hurtDog = (fst (apply hurt [ JoinParty(stray, "mastiff") ])).Characters[stray]
              Expect.equal (hurtDog.Hp.Max - hurtDog.Hp.Current) (hurt.Characters[stray].Hp.Max - 1) "the same wounds"
          }

          test "what a stray wears that the party gave it, it carries on" {
              let dressed, _ =
                  apply
                      world
                      [ gear "Patched Leather" ItemCategory.Armor (Some "leather-armor") "old-tam"
                        Equip(stray, ItemId "patched-leather") ]

              let joined, _ = apply dressed [ JoinParty(stray, "mastiff") ]
              Expect.isFalse (joined.Items[ItemId "patched-leather"].Tags.Contains "destroyed") "the party's armour"
              Expect.equal (Invariants.check dressed joined) [] "invariants"
          }

          test "one that leaves in lower case is asked about" {
              let asked text = CompanionCheck.asked joinedWolf [] [] text |> List.map _.Id
              Expect.equal (asked "The wolf turns and trots away.") [ wolfId ] "named"
              Expect.isEmpty (asked "The tide turns.") "not named"
          }

          test "with every hero down the aftermath comes, though the wolf still stands" {
              let fallen =
                  World.heroes joinedWolf
                  |> List.fold
                      (fun current hero ->
                          current
                          |> change hero.Id (fun who ->
                              { who with
                                  Life = Down
                                  Hp = { who.Hp with Current = 0 } }))
                      joinedWolf

              Expect.isTrue (Sheet.canAct fallen.Characters[wolfId]) "the wolf is up"
              Expect.isSome (Aftermath.after (fun _ -> true) 7UL 3 fallen) "a page of its own"
              Expect.isNone (Aftermath.after (fun _ -> true) 7UL 3 joinedWolf) "not while a hero stands"
          }

          test "nobody asks what the wolf does this round, and nothing is handed to it" {
              let current = withFight [ "old-tam" ] joinedWolf
              let fight = Expect.wantSome current.Combat "a fight"
              let left = CombatOrders.leftOut current fight []
              Expect.contains left mira "a hero is asked about"
              Expect.isFalse (List.contains wolfId left) "the wolf is not"
              Expect.isFalse (Handed.members joinedWolf |> List.exists World.isAnimal) "heroes only"
          }

          test "an animal that was asked is given no words, not even a stray; a person is" {
              let company = Asked.company world
              Expect.isTrue (company |> List.exists (fun one -> one.Id = stray)) "a stray counts as a commoner"

              let after animal =
                  company
                  |> Recruit.mayReply (
                      Some
                          { Who = stray
                            Reply = Recruit.Refuses
                            Animal = animal }
                  )

              Expect.equal (after true) (company |> List.filter (fun one -> one.Id <> stray)) "the dog is left out"
              Expect.equal (after false) company "a person"
          }

          test "it has no purse, and coming back is no rest" {
              let rich = world |> change stray (fun who -> { who with Purse = 70 })
              let joined, _ = apply rich [ JoinParty(stray, "mastiff") ]
              Expect.equal joined.Characters[stray].Purse 0 "the dog has none"
              Expect.equal joined.Characters[mira].Purse (rich.Characters[mira].Purse + 70) "a hero took it"
              Expect.equal (Invariants.check rich joined) [] "invariants"

              let spent =
                  joinedWolf
                  |> change wolfId (fun who ->
                      { who with
                          HitDice = { who.HitDice with Current = 0 } })

              let back, _ = apply spent [ LeaveParty(wolfId, Friendly); JoinParty(wolfId, "wolf") ]
              Expect.isTrue (List.contains wolfId back.Party) "back again"
              Expect.equal back.Characters[wolfId].HitDice.Current 0 "still spent"
          }

          test "what a mule carried is sold for a hero's purse" {
              let paid = [ ChangeGold(wolfId, 50); ChangeGold(wolfId, -5); ChangeGold(bram, 5) ]

              Expect.equal
                  (Sales.toHeroes joinedWolf paid)
                  [ ChangeGold(mira, 50); ChangeGold(wolfId, -5); ChangeGold(bram, 5) ]
                  "only what it would get"

              Expect.equal (Sales.toHeroes world paid) paid "a wolf outside the party is no mule"
          }

          test "it is it, unless the story says otherwise" {
              let pronouns (current: World) =
                  (fst (apply current [ JoinParty(stray, "mastiff") ])).Characters[stray].Pronouns

              let known given = world |> change stray (fun who -> { who with Pronouns = given })

              Expect.equal (pronouns (known None)) (Some Pronouns.It) "an older story"
              Expect.equal (pronouns (known (Some Pronouns.She))) (Some Pronouns.She) "the page said she"
          }

          test "it earns no experience and takes no share, and the party's level and budget are the heroes'" {
              let after, _ = apply joinedWolf [ AwardXp("deeds", Low) ]
              let alone, _ = apply world [ AwardXp("deeds", Low) ]
              Expect.equal (wolf after).Xp 0 "no XP"
              Expect.equal (mira' after).Xp (mira' alone).Xp "the heroes get what they would have"
              Expect.equal (Encounter.budget High joinedWolf) (Encounter.budget High world) "no harder foes"

              let raise (current: World) =
                  Evolve.fold current (Xp.gain (mira' current) 2700 @ Xp.gain (bram' current) 2700)

              Expect.equal (Harm.partyLevel (raise joinedWolf)) 4 "the heroes' level"
          }

          test "it can carry, but never wears, wields, or keeps coin" {
              let laden, _ = apply joinedWolf [ gear "Old Sword" ItemCategory.Weapon (Some "longsword") "wolf" ]

              Expect.stringContains (refusal laden (Equip(wolfId, ItemId "old-sword"))) "animal" "no sword"
              Expect.stringContains (refusal laden (ChangeGold(wolfId, 100))) "animal" "no coin"

              Expect.equal
                  (Sheet.attackWith laden (wolf laden) (Some(ItemId "old-sword"))).Name
                  "Bite"
                  "it bites with a sword on its back"
          }

          test "it leaves with what it came with; what it was given to carry goes back to a hero" {
              let collared, _ = apply world [ gear "Collar" ItemCategory.Gear None "wolf" ]
              let joined, _ = apply collared [ JoinParty(wolfId, "") ]
              let laden, _ = apply joined [ gear "Tent" ItemCategory.Gear None "wolf" ]
              let left, _ = apply laden [ LeaveParty(wolfId, Friendly) ]
              Expect.equal left.Items[ItemId "tent"].Holder (HeldBy mira) "the party's tent"
              Expect.equal left.Items[ItemId "collar"].Holder (HeldBy wolfId) "its collar"

              Expect.equal
                  ((wolf left).Kind, (wolf left).Attacks, (wolf left).StatBlock)
                  (NonPlayer, (wolf world).Attacks, Some "wolf")
                  "a wolf again"

              Expect.equal (Invariants.check laden left) [] "invariants"
          }

          test "the story is over when the heroes are dead, and none leaves the animal in charge" {
              let dead = joinedWolf |> change mira (fun who -> { who with Life = Dead })
              Expect.isFalse (World.partyDead dead) "Bram lives"

              Expect.isTrue
                  (World.partyDead (dead |> change bram (fun who -> { who with Life = Dead })))
                  "only the wolf"

              let tam, _ = apply joinedWolf [ JoinParty(stray, "fighter") ]

              let last =
                  tam
                  |> change mira (fun who -> { who with Life = Dead })
                  |> change bram (fun who -> { who with Life = Dead })

              Expect.stringContains (refusal last (LeaveParty(stray, Friendly))) "nobody else" "the last who can act"
          }

          test "a member of neither kind breaks the invariants" {
              for broken in
                  [ joinedWolf |> change wolfId (fun who -> { who with StatBlock = None })
                    joinedWolf |> change wolfId (fun who -> { who with Class = Some "fighter" }) ] do
                  Expect.isNonEmpty (Invariants.check world broken) "caught"
          }

          testList
              "winning one over"
              [ test "the rolls: food helps, and a friend with food comes for nothing" {
                    let free =
                        [ for attitude in [ Friendly; Indifferent; Hostile ] do
                              for food in [ true; false ] do
                                  if (Recruit.rollAnimal attitude food).IsNone then
                                      attitude, food ]

                    Expect.equal free [ Friendly, true ] "one case"
                    Expect.equal (Recruit.rollAnimal Indifferent true) (Some(Medium, Advantage)) "food"
                    Expect.equal (Recruit.rollAnimal Indifferent false) (Some(Medium, Normal)) "no food"
                }

                test "the action is Animal Handling whatever was asked with, and its dice decide" {
                    let action = Recruit.winning world (ask false)

                    match action.Kind with
                    | Check(_, skill, Medium, Normal, _) -> Expect.equal skill (SkillCheck AnimalHandling) "the skill"
                    | other -> failtestf "%A" other

                    let reply face =
                        (Mechanics.run (Rng.fixedRolls [ face ]) world [ action ]).Rolls |> Recruit.reply action

                    Expect.equal (reply 20) Recruit.Joins "won"
                    Expect.equal (reply 2) Recruit.Refuses "lost"
                    let friend = world |> change wolfId (fun who -> { who with Attitude = Friendly })
                    Expect.equal (Recruit.reply (Recruit.winning friend (ask true)) []) Recruit.Joins "gladly"
                }

                test "a person is never handled like an animal" {
                    let asked =
                        { ask true with
                            Who = stray
                            Skill = AnimalHandling }

                    match (Recruit.action world asked (Some Recruit.Persuadable)).Kind with
                    | Check(_, skill, _, _, _) -> Expect.equal skill (SkillCheck Persuasion) "asked in words"
                    | other -> failtestf "%A" other
                }

                test "the command: with food or a skill, never by an animal" {
                    let recruited = Commands.recruit world "/recruit wolf with food by bram"

                    Expect.equal
                        recruited
                        (Some
                            { Who = wolfId
                              By = bram
                              Skill = AnimalHandling
                              Food = true })
                        "food"

                    match Commands.parse joinedWolf wolfId "/say Old Tam \"woof\"" with
                    | Error reason -> Expect.stringContains reason "cannot talk" "nor talks"
                    | other -> failtestf "%A" other

                    // Its bite is no thing that it holds (#582). Nobody else here has one.
                    let hostile = Evolve.fold joinedWolf [ AttitudeChanged(CharacterId "old-tam", Hostile) ]

                    match Commands.parse hostile wolfId "/attack Old Tam with its bite" with
                    | Ok [ { Kind = Attack(target, None) } ] -> Expect.equal target (CharacterId "old-tam") "it bites"
                    | other -> failtestf "%A" other

                    Expect.isError (Commands.parse hostile wolfId "/attack Old Tam with a sword") "it holds no sword"
                    Expect.isError (Commands.parse hostile bram "/attack Old Tam with a bite") "a hero has none"

                    match Commands.ofInput joinedWolf "/recruit Old Tam by wolf" with
                    | Some(Error reason) -> Expect.stringContains reason "cannot ask" "a wolf asks nobody"
                    | other -> failtestf "%A" other
                }

                test "the words that name it, or a check to handle it, may ask it" {
                    let handle against =
                        { Actor = mira
                          Intent = "act"
                          Kind = Check("", SkillCheck AnimalHandling, Medium, Normal, against) }

                    let swayed input against =
                        Recruit.swayed world input [ handle against ] |> List.map (fun (animal, _) -> animal.Id)

                    Expect.equal (swayed "come here" (Some(ObstacleId "wolf"))) [ wolfId ] "aimed at it"
                    Expect.equal (swayed "I call the wolf" None) [ wolfId ] "named"
                    Expect.equal (swayed "come here" None) [ wolfId ] "the only animal"

                    let persuade =
                        { handle None with
                            Kind = Check("", SkillCheck Persuasion, Medium, Normal, None) }

                    let asked input = Recruit.swayed world input [ persuade ] |> List.map (fun (person, _) -> person.Id)

                    for input in
                        [ "Tam, come with us, away from the wolf"
                          "I beg the old fisherman to come with us, away from the wolf"
                          "Come with us, wolf" ] do
                        Expect.equal (asked input) [ stray; wolfId ] $"the one who talks, then the animal: {input}"

                    Expect.equal (asked "Come with us") [ stray ] "an animal nobody names is not spoken to"

                    let named input = Recruit.namedAnimal world input [] |> Option.map _.Id

                    let shot =
                        { handle None with
                            Kind = Attack(wolfId, None) }

                    Expect.isNone (Recruit.namedAnimal world "I shoot the wolf" [ shot ]) "struck at, not asked"
                    Expect.equal (named "I call the wolf to come along") (Some wolfId) "with no check"
                    Expect.equal (named "I call Old Tam") None "a person is no animal"
                    Expect.equal (Recruit.namedAnimal joinedWolf "I call the wolf" []) None "one of the party already"

                    let byWolf = { handle None with Actor = wolfId }

                    Expect.equal
                        (Recruit.typedAsk joinedWolf world.Characters[stray] (Some byWolf) [ byWolf ] |> Option.map _.By)
                        (Some mira)
                        "the wolf asks nobody"
                } ]

          testList
              "in a fight"
              [ test "Gentle's mercy is for the heroes" {
                    let current =
                        { withFight [ "old-tam" ] joinedWolf with
                            Mercy = true }

                    let blow who =
                        Harm.woundsRolled
                            (Rng.fixedRolls [ 1 ])
                            current
                            false
                            current.Characters[who]
                            [ current.Characters[who].Hp.Current, Slashing ]
                            "a blow"

                    Expect.contains (blow mira) (HeroSpared mira) "a hero"
                    Expect.isFalse (blow wolfId |> List.exists _.IsHeroSpared) "not used up on the wolf"
                }

                test "with no order it flees or yields with the heroes, biting nobody" {
                    let current = withFight [ "old-tam" ] joinedWolf
                    let combat = Expect.wantSome current.Combat "a fight"

                    for kind in [ Flee (Commands.exits current).Head.To; Yield "enough" ] do
                        let orders =
                            [ for who in [ mira; bram ] ->
                                  { Actor = who
                                    Intent = "acts"
                                    Kind = kind } ]

                        let full, _ = CombatOrders.withDefaults current combat [] orders
                        let rolls = (Round.round (fun _ -> Rng.fixedRolls [ 2; 2; 2 ]) Set.empty current full).Rolls
                        Expect.isFalse (rolls |> List.exists _.IsRefused) "the heroes' orders are enough"

                        Expect.isFalse
                            (rolls
                             |> List.exists (function
                                 | Attacked(actor, _, _, _, _, _, _, _) -> actor = wolfId
                                 | _ -> false))
                            "no bite"
                }

                test "with no order it goes for a standing foe; a hero still dodges" {
                    let current = withFight [ "old-tam" ] joinedWolf
                    let combat = Expect.wantSome current.Combat "a fight"
                    let orders, _ = CombatOrders.withDefaults current combat [] []
                    let kindOf who = (orders |> List.find (fun order -> order.Actor = who)).Kind
                    Expect.equal (kindOf wolfId) (Attack(stray, None)) "the wolf"
                    Expect.equal (kindOf mira) (Dodge "no order given") "Mira"
                } ] ]
