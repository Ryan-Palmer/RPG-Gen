/// Companions (#224, docs/design/companions.md): who may join, the sheet they join with, how they leave, and what the
/// rules for the party make of them, on the fixture story (Mira and Bram at Cliff Foot, Old Tam who may join).
module RPGGen.Core.Tests.CompanionTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private world = PropertyTests.world
let private tam = CharacterId "old-tam"
let private tamIn (current: World) = current.Characters[tam]
let private joinTam classKey (current: World) = apply current [ JoinParty(tam, classKey) ]
let private leaveTam attitude (current: World) = apply current [ LeaveParty(tam, attitude) ]

let private refusal (current: World) (op: Op) =
    match Decide.applyOps (ctx [ 4 ]) current [ op ] with
    | after, [], [ rejection ] ->
        Expect.equal after current "a refused op changes nothing"
        String.concat "; " rejection.Errors
    | _, events, rejected -> failtestf "not refused: %A %A" events rejected

let private change who (update: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Add(who, update current.Characters[who]) }

/// Tam as one of the guard: he has the whole kit of his class.
let private armed (current: World) = change tam (fun who -> { who with StatBlock = Some "guard" }) current

let private arcOf (update: Arc -> Arc) (current: World) =
    { current with
        Arc = current.Arc |> Option.map update }

let private wolfFight: Combat =
    { Round = 1
      Order =
        [ { Id = CharacterId "mira"
            Side = PartySide
            Initiative = 12
            Zone = None } ]
      Timers = []
      StartedOnPage = 1
      Fled = None
      Edges = None }

let private levelled =
    Evolve.fold world (Xp.gained world (mira' world) 2700 @ Xp.gained world (bram' world) 2700)

[<Tests>]
let tests =
    testList
        "companions (#224)"
        [ testList
              "joining"
              [ test "a cast person who may join becomes a full member, friendly, marked with the clock" {
                    let after, _ = joinTam "fighter" world
                    let tam' = tamIn after
                    Expect.equal after.Party [ CharacterId "mira"; CharacterId "bram"; tam ] "last in the party"
                    Expect.equal tam'.Kind PlayerCharacter "a member like the others"
                    Expect.equal tam'.Joined (Some world.Clock) "marked"
                    Expect.equal tam'.Attitude Friendly "friendly"
                    Expect.equal (Invariants.check world after) [] "invariants"
                }

                test "at level 1 the sheet is the class's own: full hit points, its kit worn, no coin" {
                    let after, _ = joinTam "fighter" (armed world)
                    let tam' = tamIn after
                    Expect.equal (tam'.Class, tam'.Level, tam'.Xp) (Some "fighter", 1, 0) "class and level"
                    Expect.equal tam'.Hp { Current = 11; Max = 11; Temp = 0 } "10 + Con 1"
                    Expect.equal tam'.ArmorClass 16 "chain mail"
                    Expect.equal tam'.Purse 0 "a kit, never coin"
                    Expect.equal tam'.SkillProficiencies.Count 2 "the class's number of skills"
                    Expect.equal (tam'.Attacks, tam'.StatBlock) ([], None) "no stat block left"
                }

                test "every class makes a sheet at the party's level that keeps the invariants" {
                    for classData in Srd.classes do
                        let after, _ = joinTam classData.Key levelled
                        let tam' = tamIn after
                        Expect.equal (tam'.Level, tam'.Xp) (4, 2700) $"{classData.Key}: level and its XP floor"
                        Expect.equal tam'.HitDice.Max 4 $"{classData.Key}: Hit Dice"
                        Expect.equal tam'.Hp.Current tam'.Hp.Max $"{classData.Key}: unhurt"
                        Expect.equal (Invariants.check levelled after) [] classData.Key
                }

                test "they level up beside the party from then on" {
                    let after, _ = joinTam "fighter" levelled
                    let later = Evolve.fold after (Xp.awardFightXp after [])
                    let gained = Evolve.fold later (Xp.gained later (tamIn later) 3800)
                    Expect.equal (tamIn gained).Level 5 "6500 XP"
                }

                test "joining is one event with the finished sheet: no XP or level lines" {
                    let _, events = joinTam "wizard" levelled
                    Expect.isTrue events.Head.IsCompanionJoined "the sheet first"

                    Expect.isFalse
                        (events
                         |> List.exists (fun event -> event.IsXpGained || event.IsLevelGained || event.IsArmorClassSet))
                        "nothing told as news"
                }

                test "their secret role is not on the sheet the players read, before or after they leave (#238)" {
                    let secret =
                        change
                            tam
                            (fun who ->
                                { who with
                                    Concept = "the smuggler's eyes" })
                            world

                    let joined, _ = joinTam "rogue" secret
                    let left, _ = leaveTam Friendly joined
                    Expect.equal (tamIn joined).Concept "the smuggler's eyes" "the log keeps who he is (#582)"
                    Expect.equal (tamIn left).Concept "the smuggler's eyes" "still"

                    for current in [ joined; left ] do
                        Expect.equal
                            (PlayersView.asKnown current [] (tamIn current)).Concept
                            PlayersView.joined
                            "but no player reads it"

                    Expect.equal joined.Arc secret.Arc "the arc keeps the role"

                    let unbound =
                        secret
                        |> arcOf (fun arc ->
                            { arc with
                                Cast = arc.Cast |> List.map (fun entry -> { entry with Bound = None }) })

                    let joined, _ = joinTam "rogue" unbound

                    Expect.equal
                        (PlayersView.asKnown joined [] (tamIn joined)).Concept
                        "someone who joined the party"
                        "nor before a plot step has bound them"
                }

                test
                    "a person with a trade keeps it: their own clothes, a simple weapon and what their work taught them (#582)" {
                    let as' concept current = current |> change tam (fun who -> { who with Concept = concept })
                    let reader = "A hull reader who has gone deaf to all but the ship"
                    let after, _ = world |> as' reader |> joinTam "cleric"
                    let tam' = tamIn after

                    let made =
                        World.itemsHeldBy tam after |> List.filter (fun item -> not (world.Items.ContainsKey item.Id))

                    Expect.equal tam'.Concept reader "who he is"
                    Expect.equal tam'.Class (Some "cleric") "with a class beside it"
                    Expect.equal (made |> List.map _.Name) [ "Quarterstaff" ] "no mail, no shield, no holy symbol"
                    Expect.equal tam'.Equipped (made |> List.map _.Id |> Set.ofList) "in his hand"
                    Expect.equal tam'.ArmorClass 9 "his own clothes"

                    Expect.equal
                        tam'.SkillProficiencies
                        (set [ History; Investigation ])
                        "one skill of his work, one of the class"

                    Expect.equal (Invariants.check world after) [] "invariants"

                    let kitOf concept =
                        let after, _ = world |> as' concept |> joinTam "fighter"
                        World.itemsHeldBy tam after |> List.exists _.Kind.IsArmor

                    Expect.isTrue (kitOf "a retired soldier with a limp") "a soldier has a soldier's gear"
                    Expect.isFalse (kitOf "a baker who hates the guard") "a baker has not"
                    Expect.isFalse (kitOf "the guard's sister") "nor has a guard's sister"

                    // A secret work is on no sheet, and neither is somebody else's.
                    for concept in
                        [ "a spy of the Reed Hand"; "a smuggler posing as a priest"; "a widow who fears the hunter" ] do
                        let plain, _ = joinTam "fighter" world
                        let after, _ = world |> as' concept |> joinTam "fighter"
                        Expect.equal (tamIn after).SkillProficiencies (tamIn plain).SkillProficiencies concept

                    let own =
                        Evolve.fold
                            world
                            [ ItemCreated
                                  { Id = ItemId "boat-hook"
                                    Name = "Boat Hook"
                                    Kind = Weapon "spear"
                                    Description = ""
                                    Holder = HeldBy tam
                                    Quantity = 1
                                    Tags = Set.empty } ]

                    let after, _ = own |> as' "a ferryman" |> joinTam "fighter"
                    Expect.equal (tamIn after).Equipped (set [ ItemId "boat-hook" ]) "his own thing, and no staff"
                }

                test "somebody the arc did not make stays who they are, whatever class they get (#494)" {
                    let tinker = "a travelling tinker who mends pots"

                    let known =
                        world
                        |> arcOf (fun arc -> { arc with Cast = [] })
                        |> change tam (fun who -> { who with Concept = tinker })

                    let joined, _ = joinTam "bard" known
                    Expect.equal (tamIn joined).Class (Some "bard") "a bard to the rules"
                    Expect.equal (tamIn joined).Concept tinker "a tinker to everybody else"
                }

                test "wounds, conditions, name and looks come along" {
                    let hurt =
                        world
                        |> change tam (fun who ->
                            { who with
                                Hp = { who.Hp with Current = 1 }
                                Conditions = Map.ofList [ Poisoned, None ]
                                Exhaustion = 2 })

                    let before = tamIn hurt
                    let after = tamIn (fst (joinTam "fighter" hurt))
                    Expect.equal (after.Hp.Max - after.Hp.Current) (before.Hp.Max - 1) "the same wounds"
                    Expect.equal (after.Conditions, after.Exhaustion) (before.Conditions, 2) "conditions"
                    Expect.equal (after.Name, after.Visual) (before.Name, before.Visual) "the same person"
                    Expect.equal after.Pronouns before.Pronouns "their pronouns (#311)"
                }

                test "a spell that was on them is on them still, whatever class they take up (#582)" {
                    let shielded: ActiveFeature =
                        { Feature = Spelled("shield-of-faith", CharacterId "bram")
                          Ends = Some(GameTime(World.minutes world.Clock + 10))
                          EndsAfterRound = None }

                    let after, _ =
                        world |> change tam (fun who -> { who with Active = Some [ shielded ] }) |> joinTam "cleric"

                    let tam' = tamIn after
                    Expect.equal tam'.Active (Some [ shielded ]) "the hero's spell is not lost"
                    Expect.equal (Checks.armorClass after tam') (tam'.ArmorClass + 2) "it counts on the new sheet"
                    Expect.equal (Invariants.check world after) [] "invariants"
                }

                test "somebody from the library joins with the scores and skills of their file (#582)" {
                    let sheet: GivenSheet =
                        { Class = "fighter"
                          Abilities =
                            { Str = 8
                              Dex = 17
                              Con = 13
                              Int = 10
                              Wis = 14
                              Cha = 13 }
                          Skills = [ Survival; Perception ]
                          Expertise = [] }

                    let given: GivenPerson =
                        { Name = "Old Tam"
                          Pronouns = Some Pronouns.He
                          Role = "a ferryman (a fighter)"
                          Look = None
                          Talk = None
                          Sheet = Some sheet }

                    let after, _ = { world with Given = [ given ] } |> joinTam "fighter"
                    let tam' = tamIn after
                    Expect.equal tam'.Abilities sheet.Abilities "their own scores"
                    Expect.equal tam'.SkillProficiencies (Set.ofList sheet.Skills) "their own skills"
                    Expect.equal tam'.Hp.Max 11 "10 + Con 1"

                    Expect.equal
                        (Companions.classOf { world with Given = [ given ] } (tamIn world))
                        (Some "fighter")
                        "nobody picks it"

                    Expect.isNone (Companions.classOf world (tamIn world)) "of anybody else it is asked"

                    let after, _ = { world with Given = [ given ] } |> joinTam "wizard"
                    Expect.isFalse ((tamIn after).Abilities = sheet.Abilities) "another class is another sheet"
                }

                test "what they hold already is not made a second time, and is what they wear and wield (#582)" {
                    let holding name kind =
                        ItemCreated
                            { Id = ItemId(Slug.ofName name)
                              Name = name
                              Kind = kind
                              Description = "worn with use"
                              Holder = HeldBy tam
                              Quantity = 1
                              Tags = Set.empty }

                    let own =
                        Evolve.fold
                            world
                            [ holding "Old Mace" (Weapon "mace")
                              holding "Chain Shirt" (Armor "chain-shirt")
                              holding "Holy Symbol" Gear ]

                    let after, _ = joinTam "cleric" own
                    let tam' = tamIn after

                    let names = World.itemsHeldBy tam after |> List.map _.Name |> List.sort

                    Expect.equal
                        names
                        [ "Chain Shirt"; "Holy Symbol"; "Old Mace"; "Priest's Pack"; "Shield" ]
                        "one of each"

                    Expect.isTrue (tam'.Equipped.Contains(ItemId "old-mace")) "their own mace in hand"
                    Expect.isTrue (tam'.Equipped.Contains(ItemId "chain-shirt")) "their own shirt on"
                    let alone, _ = joinTam "cleric" (armed world)
                    Expect.equal tam'.ArmorClass (tamIn alone).ArmorClass "as good as the kit's"
                    Expect.equal (Invariants.check own after) [] "invariants"

                    let broken = Evolve.fold own [ TagSet(Item(ItemId "old-mace"), "broken") ]
                    let after, _ = joinTam "cleric" broken
                    Expect.isFalse ((tamIn after).Equipped.Contains(ItemId "old-mace")) "a broken one takes no place"
                }

                test "what they held stays theirs, and what they promised the party is still owed" {
                    let promised, _ =
                        apply
                            world
                            [ CreateItem
                                  { Name = "Ferry Pole"
                                    Description = ""
                                    Category = ItemCategory.Gear
                                    SrdKey = None
                                    Worth = None
                                    Destination = Destination "old-tam"
                                    Quantity = 1 }
                              PromiseReward(tam, 5, None, "finding the bell") ]

                    let after, _ = joinTam "fighter" promised
                    Expect.equal after.Items[ItemId "ferry-pole"].Holder (HeldBy tam) "his pole"
                    let owed = Expect.wantSome (Promises.opened after |> List.tryHead) "still owed"

                    Expect.stringContains
                        (refusal after (PayPromise(owed.Id, tam, 5, [])))
                        "to themselves"
                        "he cannot pocket it"

                    let paid, _ = apply after [ PayPromise(owed.Id, CharacterId "mira", 5, []) ]
                    Expect.equal ((mira' paid).Purse - (mira' after).Purse) 5 "paid as usual"
                    Expect.isEmpty (Promises.opened paid) "once"

                    // His purse is on show now: he pays out of it, as far as it goes (#324).
                    let left (purse: int) =
                        let having = after |> change tam (fun who -> { who with Purse = purse })
                        let paid, _ = apply having [ PayPromise(owed.Id, CharacterId "mira", 5, []) ]
                        Expect.equal ((mira' paid).Purse - (mira' after).Purse) 5 "the whole debt"
                        (tamIn paid).Purse

                    Expect.equal (left 8, left 2) (3, 0) "from his purse"

                    // The same coin written beside it is the payment again, not a second one.
                    let having = after |> change tam (fun who -> { who with Purse = 20 })
                    let pay = PayPromise(owed.Id, CharacterId "mira", 5, [])
                    let debit, supper = ChangeGold(tam, -5), ChangeGold(tam, -1)

                    let twice =
                        Decide.applyInOrder
                            { ctx [ 4 ] with
                                Denials = Some(Denials.ofPage having []) }
                            having
                            [ pay; debit; supper ]

                    Expect.equal (twice.Rejected |> List.map _.Op) [ debit ] "taken once"
                    Expect.equal (tamIn twice.World).Purse 14 "and he may still buy his supper"

                    Expect.stringContains
                        (refusal after (PromiseReward(tam, 5, None, "nothing")))
                        "does not promise itself"
                        "and he promises no more while he is one of them"
                }

                test "who leaves takes back what they brought and the party still has, and keeps what they were given" {
                    let gear name destination =
                        CreateItem
                            { Name = name
                              Description = ""
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination destination
                              Quantity = 1 }

                    let arrived, _ =
                        apply world [ for name in [ "Pole"; "Net"; "Lamp"; "Pipe" ] -> gear name "old-tam" ]

                    let joined, _ = joinTam "fighter" (armed arrived)

                    let idOf (current: World) name =
                        (current.Items.Values |> Seq.find (fun item -> item.Name = name)).Id

                    // His own sword of the class's kit, in Mira's hand, and her gift to him.
                    let sword =
                        World.itemsHeldBy tam joined
                        |> List.find (fun item -> item.Kind.IsWeapon && not (arrived.Items.ContainsKey item.Id))

                    let armour = World.itemsHeldBy tam joined |> List.find (fun item -> item.Kind.IsArmor)

                    let toMira = Destination "mira"

                    let shared, _ =
                        apply
                            joined
                            [ gear "Mira's Ring" "old-tam"
                              gear "Bag" "mira"
                              TransferItem(sword.Id, toMira)
                              Equip(CharacterId "mira", sword.Id)
                              TransferItem(armour.Id, Destination "bram")
                              TransferItem(idOf joined "Pole", toMira)
                              TransferItem(idOf joined "Net", toMira)
                              DestroyItem(idOf joined "Net", "burnt")
                              TransferItem(idOf joined "Lamp", Destination "here") ]

                    let bagged, _ = apply shared [ TransferItem(idOf shared "Pole", Destination "bag") ]
                    let left, _ = leaveTam Hostile bagged
                    let holder name = left.Items[idOf left name].Holder

                    Expect.equal left.Items[sword.Id].Holder (HeldBy tam) "his sword, out of Mira's hand"
                    Expect.isFalse ((mira' left).Equipped.Contains sword.Id) "she wields it no more"
                    Expect.exists (tamIn left).Attacks (fun line -> line.Name = sword.Name) "he may strike with it"
                    Expect.equal left.Items[armour.Id].Holder (HeldBy tam) "his armour"
                    Expect.equal (holder "Pole") (HeldBy tam) "his pole, out of her bag"
                    Expect.equal (holder "Pipe") (HeldBy tam) "what he held all along"
                    Expect.equal (holder "Mira's Ring") (HeldBy tam) "her gift"
                    Expect.equal (holder "Bag") (HeldBy(CharacterId "mira")) "her own things stay hers"
                    Expect.equal (holder "Net") (HeldBy(CharacterId "mira")) "what is gone is gone"
                    Expect.equal (holder "Lamp") (InLocation world.PartyLocation) "what was left lies where it is"
                    Expect.equal (tamIn left).Brought None "and he owes nothing on"
                    Expect.isEmpty (Invariants.check bagged left) "invariants"
                }

                test "what the party put in a lent bag stays with whoever had it, also from a bag inside the bag" {
                    let gear name destination =
                        CreateItem
                            { Name = name
                              Description = ""
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination destination
                              Quantity = 1 }

                    let arrived, _ = apply world [ gear "Pack" "old-tam"; gear "Pouch" "old-tam" ]
                    let joined, _ = joinTam "fighter" arrived
                    let mira = HeldBy(CharacterId "mira")

                    let lent, _ =
                        apply
                            joined
                            [ TransferItem(ItemId "pack", Destination "mira")
                              TransferItem(ItemId "pouch", Destination "pack")
                              gear "Moonstone" "pack"
                              gear "Pearl" "pouch"
                              gear "Sack" "pack"
                              gear "Coin" "sack" ]

                    let left, _ = leaveTam Friendly lent
                    let holder id = left.Items[ItemId id].Holder
                    Expect.equal (holder "pack") (HeldBy tam) "his pack"
                    Expect.equal (World.keeperOf left left.Items[ItemId "pouch"]) (Some tam) "and his pouch"

                    for id in [ "moonstone"; "pearl"; "sack" ] do
                        Expect.equal (holder id) mira $"{id} is the party's"

                    Expect.equal (holder "coin") (InContainer(ItemId "sack")) "still in the party's own bag"
                    Expect.isEmpty (Invariants.check lent left) "invariants"
                }

                test "armour taken back lowers its wearer's Armour Class, and a sold thing stays sold" {
                    let joined, _ = joinTam "fighter" (armed world)

                    let armour = World.itemsHeldBy tam joined |> List.find (fun item -> item.Kind.IsArmor)

                    let bare = joined |> change (CharacterId "mira") (fun who -> { who with Equipped = Set.empty })

                    let worn, _ =
                        apply bare [ TransferItem(armour.Id, Destination "mira"); Equip(CharacterId "mira", armour.Id) ]

                    let left, _ = leaveTam Friendly worn
                    Expect.equal (mira' left).ArmorClass (Sheet.armorClass left (mira' left)) "her own again"
                    Expect.notEqual (mira' left).ArmorClass (mira' worn).ArmorClass "changed"

                    let sold, _ = apply joined [ TransferItem(armour.Id, Destination "wolf") ]
                    let parted, _ = leaveTam Friendly sold
                    Expect.equal parted.Items[armour.Id].Holder (HeldBy(CharacterId "wolf")) "not the party's"
                }

                test "what they sold to a member or gave as a promised reward stays; a loan goes back (#324)" {
                    let gear name : Op =
                        CreateItem
                            { Name = name
                              Description = ""
                              Category = ItemCategory.Gear
                              SrdKey = None
                              Worth = None
                              Destination = Destination "old-tam"
                              Quantity = 1 }

                    let locket, pack, pipe, pole = ItemId "locket", ItemId "pack", ItemId "pipe", ItemId "pole"
                    let net = ItemId "net"
                    let mira, toMira = CharacterId "mira", Destination "mira"

                    let arrived, _ = apply world [ gear "Locket"; gear "Pack"; gear "Pipe"; gear "Pole"; gear "Net" ]

                    let packed, _ =
                        apply
                            arrived
                            [ TransferItem(pipe, Destination "pack")
                              PromiseReward(tam, 0, Some locket, "bringing his boat back") ]

                    let joined, _ = joinTam "fighter" packed
                    let promise = (Promises.opened joined).Head.Id
                    let paid, _ = apply joined [ PayPromise(promise, mira, 0, [ locket ]) ]

                    let sold, _ = apply paid [ TransferItem(pack, toMira); ChangeGold(mira, -5); ChangeGold(tam, 5) ]

                    // Bram pays somebody for something else on the page of the loan.
                    let lent, _ = apply sold [ TransferItem(pole, toMira); ChangeGold(CharacterId "bram", -1) ]

                    // So does Mira, and he lends her his net.
                    let netted, _ =
                        apply
                            lent
                            [ TransferItem(net, toMira); ChangeGold(mira, -1); ChangeGold(CharacterId "bram", 1) ]

                    let left, _ = leaveTam Friendly netted
                    let keeper id = World.keeperOf left left.Items[id]
                    Expect.equal (keeper locket) (Some mira) "the reward she earned"
                    Expect.equal (keeper pack) (Some mira) "the pack she bought"
                    Expect.equal (keeper pipe) (Some mira) "with what was in it"
                    Expect.equal (keeper pole) (Some tam) "the pole he lent"
                    Expect.equal (keeper net) (Some tam) "the net he lent while she paid another"
                    Expect.equal (mira' left).Purse ((mira' joined).Purse - 6) "she paid once"

                    // The promised thing handed over without its PayPromise is the reward all the same.
                    let handed, _ = apply joined [ TransferItem(locket, toMira) ]
                    let parted, _ = leaveTam Friendly handed
                    Expect.equal parted.Items[locket].Holder (HeldBy mira) "still the reward"
                } ]

          testList
              "refusals"
              [ test "who may not join" {
                    let refused (reason: string) current =
                        Expect.stringContains (refusal current (JoinParty(tam, "fighter"))) reason reason

                    let elsewhere =
                        world
                        |> change tam (fun who ->
                            { who with
                                Location = LocationId "ledge-cave" })

                    refused "not here" elsewhere
                    refused "not here" (world |> change tam (fun who -> { who with Life = Dead }))

                    refused
                        "hidden"
                        (world
                         |> change tam (fun who ->
                             { who with
                                 Tags = Set.ofList [ "hidden" ] }))

                    refused "during a fight" { world with Combat = Some wolfFight }
                    refused "already" (fst (joinTam "fighter" world))
                }

                test "anyone else may: with no arc, and someone hostile who was won over" {
                    for start in
                        [ { world with Arc = None }; world |> change tam (fun who -> { who with Attitude = Hostile }) ] do
                        let joined, _ = joinTam "fighter" start
                        Expect.equal joined.Party.Length 3 "one of them"
                        Expect.equal (tamIn joined).Attitude Friendly "and a friend"
                }

                test "an unknown class is refused" {
                    Expect.stringContains (refusal world (JoinParty(tam, "pirate"))) "unknown class" "no such class"
                }

                test "the owner of a front joins only once its act has ended" {
                    let act ended : Act =
                        { Number = 1
                          Question = ""
                          Front =
                            { Name = "The bell leaves"
                              Owner = Some(CastKey "k1")
                              Wants = ""
                              Steps = [ "gone" ] }
                          Began = Some 0
                          Ended = ended
                          Detailed = true
                          Before = None
                          Land = None }

                    let withAct ended = world |> arcOf (fun arc -> { arc with Acts = [ act ended ] })
                    refusal (withAct None) (JoinParty(tam, "fighter")) |> ignore
                    Expect.equal (fst (joinTam "fighter" (withAct (Some 3)))).Party.Length 3 "the villain no more"
                }

                test "a party of five living members takes nobody; a dead member leaves room" {
                    let copy name =
                        { mira' world with
                            Id = CharacterId name
                            Name = name
                            Equipped = Set.empty }

                    let full =
                        Evolve.fold
                            world
                            [ CharacterCreated(copy "a"); CharacterCreated(copy "b"); CharacterCreated(copy "c") ]

                    Expect.stringContains (refusal full (JoinParty(tam, "fighter"))) "full" "five living"
                    let mourning = full |> change (CharacterId "a") (fun who -> { who with Life = Dead })
                    Expect.equal (fst (joinTam "fighter" mourning)).Party.Length 6 "four living, and one of the dead"
                }

                test "a creature that cannot talk, and a character of the story's own" {
                    let raised, _ = apply world [ npc "Bone Man" (Some "skeleton") ]

                    Expect.stringContains
                        (refusal raised (JoinParty(CharacterId "bone-man", "fighter")))
                        "cannot be asked"
                        "the undead"

                    Expect.stringContains
                        (refusal world (LeaveParty(CharacterId "mira", Friendly)))
                        "not a companion"
                        "Mira"

                    Expect.stringContains (refusal world (LeaveParty(tam, Friendly))) "not a companion" "not joined yet"
                }

                test "nobody leaves during a fight, while Down or dead, or as the last one living" {
                    let joined, _ = joinTam "fighter" world

                    let refused (reason: string) current =
                        Expect.stringContains (refusal current (LeaveParty(tam, Friendly))) reason reason

                    refused "during a fight" { joined with Combat = Some wolfFight }
                    let downed = Evolve.fold joined (Harm.damage (tamIn joined) (tamIn joined).Hp.Max Fire "fire")
                    Expect.equal (tamIn downed).Life Down "a member goes Down, not dead"
                    refused "stays with the party" downed

                    let alone =
                        joined
                        |> change (CharacterId "mira") (fun who -> { who with Life = Dead })
                        |> change (CharacterId "bram") (fun who -> { who with Life = Dead })

                    refused "nobody else" alone

                    let left =
                        joined
                        |> change (CharacterId "mira") (fun who -> { who with Life = Dead })
                        |> change (CharacterId "bram") (fun who -> { who with Life = Down })

                    refused "nobody else" left
                    Expect.isFalse (World.partyDead alone) "and the story goes on with him"
                } ]

          testList
              "leaving"
              [ test "a companion who leaves is a non-player again, with what they hold" {
                    let joined, _ = joinTam "fighter" world
                    let held = World.itemsHeldBy tam joined |> List.map _.Id
                    let left, events = leaveTam Indifferent joined
                    let tam' = tamIn left
                    Expect.equal events.Length 1 "one event"
                    Expect.equal left.Party world.Party "the party as it was"

                    Expect.equal
                        (tam'.Kind, tam'.Joined, tam'.Attitude)
                        (NonPlayer, None, Indifferent)
                        "one of the people"

                    Expect.equal (World.itemsHeldBy tam left |> List.map _.Id) held "their things go with them"
                    Expect.equal tam'.Location left.PartyLocation "still here until the story moves them"
                    Expect.equal (Invariants.check joined left) [] "invariants"
                }

                test "a betrayer is a hostile foe who strikes with their own weapons" {
                    let joined, _ = joinTam "fighter" (armed world)
                    let betrayed, _ = leaveTam Hostile joined
                    let tam' = tamIn betrayed
                    let lines = tam'.Attacks |> List.map _.Name
                    Expect.equal lines.Head "Greatsword" "the equipped one first"
                    Expect.equal (List.distinct lines) lines "each kind once"
                    Expect.equal (Sheet.turnAttacks betrayed tam') [ tam'.Attacks.Head ] "and it can be played"
                    apply betrayed [ StartFight([ tam ], true, "betrayal") ] |> ignore
                }

                test "with no weapon left they fight unarmed" {
                    let joined, _ = joinTam "fighter" world
                    let weapons = World.itemsHeldBy tam joined |> List.filter _.Kind.IsWeapon

                    let disarmed, _ =
                        apply joined [ for weapon in weapons -> TransferItem(weapon.Id, Destination "here") ]

                    let left, _ = leaveTam Friendly disarmed
                    Expect.equal ((tamIn left).Attacks |> List.map _.Name) [ "Unarmed Strike" ] "fists"
                }

                test "who comes back keeps their class and gets no second kit, and catches the party up" {
                    let joined, _ = joinTam "fighter" world
                    let left, _ = leaveTam Friendly joined
                    let later = Evolve.fold left (Xp.gained left (mira' left) 2700 @ Xp.gained left (bram' left) 2700)
                    let back, events = joinTam "wizard" later
                    let tam' = tamIn back
                    Expect.equal (tam'.Class, tam'.Level, tam'.Xp) (Some "fighter", 4, 2700) "a fighter still, level 4"
                    Expect.equal back.Items left.Items "no new things"
                    Expect.equal events.Length 1 "one event"
                    Expect.equal (Invariants.check later back) [] "invariants"
                }

                test "who was away over a night has their spells, uses and Hit Dice again, not their hit points" {
                    let member', _ =
                        joinTam
                            "cleric"
                            (Evolve.fold
                                world
                                [ TimeAdvanced((1440 + 20 * 60 - World.minutes world.Clock % 1440) % 1440) ])

                    let slots = Spellcasting.slotPool 1
                    let hurt = { (tamIn member').Hp with Current = 2 }

                    let spent =
                        Evolve.fold
                            member'
                            [ ResourceSet(tam, slots, 0); HitDiceSet(tam, 0); Damaged(tam, 1, Cold, "the sea", hurt) ]

                    let left, _ = leaveTam Friendly spent

                    for hours, isRested in [ 3, false; 9, false; 10, true; 72, true ] do
                        let back, _ = joinTam "cleric" (Evolve.fold left [ TimeAdvanced(hours * 60) ])
                        let tam' = tamIn back

                        Expect.equal
                            (tam'.Resources[slots].Current = tam'.Resources[slots].Max)
                            isRested
                            $"slots after {hours} hours"

                        Expect.equal (tam'.HitDice.Current = tam'.HitDice.Max) isRested $"Hit Dice after {hours} hours"
                        Expect.equal tam'.Hp.Current 2 "joining heals nobody"

                    // From one in the morning to seven: no night's sleep.
                    let late, _ = leaveTam Friendly (Evolve.fold spent [ TimeAdvanced(5 * 60) ])
                    let early, _ = joinTam "cleric" (Evolve.fold late [ TimeAdvanced(6 * 60) ])
                    Expect.equal (tamIn early).Resources[slots].Current 0 "six hours"
                }

                test "leaving and coming back refills nothing" {
                    let joined, _ = joinTam "wizard" world
                    let slot = "spell-slots-1"
                    let spent = Evolve.fold joined [ ResourceSet(tam, slot, 0) ]
                    let back, _ = joinTam "wizard" (fst (leaveTam Friendly spent))
                    Expect.equal (tamIn back).Resources[slot] (tamIn spent).Resources[slot] "the slot stays spent"
                } ]

          testList
              "the party's rules hold for a companion"
              [ test "they go where the party goes" {
                    let joined, _ = joinTam "fighter" world
                    let moved, _ = apply joined [ MoveParty(LocationId "ledge-cave") ]
                    Expect.equal (tamIn moved).Location (LocationId "ledge-cave") "with them"

                    Expect.stringContains
                        (refusal joined (MoveCharacter(tam, Place "ledge-cave")))
                        "in the party"
                        "never alone"
                }

                test "they share XP and raise the encounter budget" {
                    let joined, _ = joinTam "fighter" world
                    let after, _ = apply joined [ AwardXp("deeds", Low) ]
                    Expect.equal (tamIn after).Xp (mira' after).Xp "a full share"
                    Expect.equal (Encounter.budget High joined * 2) (Encounter.budget High world * 3) "three to two"
                } ]

          testList
              "the log"
              [ test "the world is the fold of the events, and taking them away takes the companion away" {
                    let joined, joining = joinTam "cleric" world
                    let left, leaving = leaveTam Hostile joined
                    Expect.equal (Evolve.fold world joining) joined "joined"
                    Expect.equal (Evolve.fold world (joining @ leaving)) left "left"
                }

                test "an own character leaving the party breaks the invariants" {
                    let broken = Evolve.fold world [ CompanionLeft(CharacterId "bram", Friendly, []) ]
                    Expect.isNonEmpty (Invariants.check world broken) "Bram never leaves"
                }

                test "a member who is not a player character breaks the invariants" {
                    Expect.isNonEmpty
                        (Invariants.check
                            world
                            { world with
                                Party = world.Party @ [ tam ] })
                        "one without the other"
                } ]

          test "a companion who knows a link joins and leaves, and the web stays whole (#226)" {
              let ask (current: World) request =
                  Evolve.fold current (Expect.wantOk (Links.change current request) "the request is taken")

              let person id = Node.Entity(Character(CharacterId id))
              let guild = Node.Faction(FactionId "the-quiet-hand")

              let serves: Link =
                  { From = person "old-tam"
                    Kind = LinkKind.Serves
                    To = guild }

              // From before he joined: whom he serves, which only he knows.
              let before =
                  [ Links.Request.Found "The Quiet Hand"; Links.Request.Make(serves, []) ] |> List.fold ask world

              let joined, _ = joinTam "ranger" before
              Expect.isEmpty (Links.broken joined) "joined"
              Expect.equal joined.Links before.Links "joining rewrites no record"

              // As a member he tells Mira, so the party knows.
              let told = ask joined (Links.Request.Tell(serves, tam, [ CharacterId "mira" ], []))
              Expect.isEmpty (Links.broken told) "told"

              for attitude in [ Friendly; Indifferent; Hostile ] do
                  let left, _ = leaveTam attitude told
                  Expect.isEmpty (Links.broken left) $"left {attitude}"
                  Expect.equal left.Links told.Links "leaving rewrites no record"
                  Expect.isEmpty (Invariants.check told left) $"invariants, left {attitude}"
          } ]
