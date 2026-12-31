/// Bands (docs/design/gangs.md): several people under one name, who are several once they fight.
module RPGGen.Core.Tests.BandTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private band name role : CastEntry =
    { Key = CastKey "band"
      Name = name
      Kind = CastPerson
      Role = role
      Wants = None
      Bound = None
      Safe = false
      Hub = None
      Pronouns = None }

let private words =
    [ "The Toll-Takers", "A gang that robs whoever crosses the bridge", Some "bandit"
      "The Black Tide", "A ruthless band of coastal raiders.", Some "bandit"
      "The Debt Collectors", "Thugs working for local creditors", Some "bandit"
      "The Canal Watch", "The law enforcement of the city, in heavy gondolas.", Some "guard"
      "The Low Tide Gang", "A crew who operate outside the city's law.", Some "bandit"
      "The Dredge-Kin", "A gang of starving goblins.", Some "goblin-warrior"
      // Nobody's enemies, and nobody of flesh.
      "The Canal Rats", "A gang of street urchins and pickpockets", None
      "The Berry-Pickers", "A group of frantic labourers trying to save the harvest", None
      "The Rattle-Bones", "A pack of animated, starving skeletons.", None
      // One person.
      "Silas Vane", "A ruthless smuggler with a collection of charms.", None
      "Scavenger Leader", "The leader of a trio of scavengers.", None
      "Old Silas", "A thief who sees too much.", None ]

// ---------- a band in a fight ----------

let private takers = CharacterId "the-toll-takers"

let private hostile name look block : Op =
    CreateCharacter
        { Name = name
          Pronouns = None
          Concept = look
          Visual = look
          Description = look
          StatBlock = Some block
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// A party of `count` heroes of this level at the fixture's beach.
let private partyOf classKey count level =
    let member' index =
        { mira with
            Name = [ "Una"; "Bram"; "Cora"; "Kell"; "Dag"; "Eda" ][index]
            Class = classKey
            Abilities = (Creation.suggested classKey).Value
            Skills = []
            Expertise = []
            Gear = (Creation.kit classKey).Value.Gear }

    let members = List.init count member'

    let spec =
        { opening with
            Party =
                members
                |> List.map (fun one ->
                    let classData = Srd.classes |> List.find (fun data -> data.Key = classKey)

                    { one with
                        Skills = classData.SkillChoices |> List.truncate classData.SkillCount
                        Expertise = classData.SkillChoices |> List.truncate (Creation.expertiseCount classKey) }) }

    let begun = Evolve.fold Evolve.empty (Expect.wantOk (Setup.opening spec) "a valid party")

    World.heroes begun
    |> List.fold (fun world one -> Evolve.fold world (Xp.gained world one (Srd.xpForLevel[level - 1] - one.Xp))) begun

let private foesIn (world: World) = Encounter.foesAt world world.PartyLocation |> List.map _.Id

let private gather difficulty (world: World) = Bands.gather difficulty 7UL 1 [] "" world (foesIn world)

/// The world with this one foe, then as the fight with it begins.
let private meeting difficulty party foe =
    let met, _ = apply party [ foe ]
    let events = gather difficulty met
    met, events, Evolve.fold met events

let private toll = hostile "The Toll-Takers" "Rough-looking men in leather aprons" "bandit"

/// Four fighters against three Toll-Takers, the fight begun.
let private fighting () =
    let _, _, world = meeting (Some StoryDifficulty.Normal) (partyOf "fighter" 4 1) toll

    Evolve.fold world (fst (Combat.ambush 7UL 1 world [ StartFight(foesIn world, false, "they come") ]))

let private felled id = LifeChanged(id, Dead)

/// The names of those who stand there once four fighters strike at a monster that only this page has (docs/design/real-monsters.md).
let private newOnes (change: World -> World) name block text =
    let page =
        { NotebookTests.blank with
            Narration = text }

    let before = partyOf "fighter" 4 1 |> change

    let blow: PlannedAction =
        { Actor = before.Party.Head
          Intent = "strikes at it"
          Kind = Attack(CharacterId "nobody", None) }

    let spec =
        { WhomBlow.made WhomBlow.NewCreature name (WhomBlow.lookFrom text "" name) Pronouns.It with
            StatBlock = Some block }

    let events, acts =
        WhomBlow.bringNew 7UL 1 Moderate [ page ] before [ 0, blow ] [ blow ] (CreateCharacter spec)
        |> Option.defaultWith (fun () -> failtest $"{name} is not made")

    let made = Evolve.fold before events

    let after =
        Evolve.fold made (Combat.gathering (Some StoryDifficulty.Normal) 7UL 1 [ page ] true made acts)

    Encounter.foesAt after after.PartyLocation |> List.map _.Name

[<Tests>]
let tests =
    testList
        "bands"
        [ testList
              "a planned band's stat block"
              [ for name, role, block in words do
                    test $"{name}: {role}" { Expect.equal (BandWords.block name role) block "its block" } ]

          testList
              "a name for several"
              [ for name, isSeveral in
                    [ "The Toll-Takers", true
                      "Vane's Men", true
                      "Blackwood Thugs", true
                      "Pack of Wolves", true
                      "Goblins", true
                      "Silt-Rat Gang", true
                      "Jon Banks", false
                      "Father Giles", false
                      "Mara Rivers", false
                      "Silas", false
                      "Captain Voss", false
                      "Hooded Smuggler", false ] do
                    test name { Expect.equal (BandWords.isName name) isSeveral "several?" } ]

          test "the plan makes a gang as bandits, and one man as before" {
              let made name role = CastMade.made 1UL world [ band name role ] |> Evolve.fold world
              let gang = (made "The Toll-Takers" "A gang of robbers").Characters[CharacterId "the-toll-takers"]
              let bandit = (Srd.tryStatBlock "bandit").Value

              Expect.equal gang.StatBlock (Some "bandit") "its block"
              Expect.equal gang.Hp.Max (Srd.average bandit.Hp) "its hit points"
              Expect.equal gang.Attitude Indifferent "no enemy yet"

              let man = (made "Old Silas" "A thief").Characters[CharacterId "old-silas"]
              Expect.equal man.StatBlock (Some "commoner") "as before"
          }

          test "how many stand, by the heroes and the difficulty" {
              let size classKey heroes difficulty block =
                  let _, _, world =
                      meeting (Some difficulty) (partyOf classKey heroes 1) (hostile "The Toll-Takers" "a gang" block)

                  (foesIn world).Length

              let row classKey heroes block =
                  [ StoryDifficulty.Gentle; StoryDifficulty.Normal; StoryDifficulty.Hard ]
                  |> List.map (fun difficulty -> size classKey heroes difficulty block)

              Expect.equal (row "fighter" 2 "bandit") [ 2; 2; 2 ] "two heroes, bandits"
              Expect.equal (row "fighter" 4 "bandit") [ 2; 3; 4 ] "four heroes, bandits"

              for block, atHard in [ "guard", 3; "goblin-warrior", 3; "wolf", 2 ] do
                  Expect.equal (row "fighter" 2 block) [ 1; 1; 1 ] $"two heroes, {block}"
                  Expect.equal (row "fighter" 4 block) [ 2; 2; atHard ] $"four heroes, {block}"

              Expect.equal (row "wizard" 2 "bandit") [ 1; 1; 1 ] "a pair of casters"
          }

          test "never more than the heroes, the difficulty's most or a full fight, and no name twice" {
              for heroes in 1..6 do
                  for level in 1..5 do
                      let party = partyOf "fighter" heroes level

                      for block in Srd.offeredBlocks |> List.filter (fun block -> block.Xp > 0) do
                          for difficulty, most in
                              [ Some StoryDifficulty.Gentle, 2
                                Some StoryDifficulty.Normal, 3
                                Some StoryDifficulty.Hard, 4
                                None, 3 ] do
                              let what = $"{heroes} heroes of level {level}, {block.Key}, {difficulty}"

                              let _, _, world = meeting difficulty party (hostile "The Toll-Takers" "a gang" block.Key)

                              let foes = foesIn world

                              if foes.Length > List.min [ heroes; most; 8 - heroes ] then
                                  failtest $"{what}: {foes.Length} foes"

                              let names = foes |> List.map (fun id -> Names.nameKey world.Characters[id].Name)

                              if names <> List.distinct names then
                                  failtest $"{what}: {names}"
          }

          test "the others are of the block and no more: their own names and looks, and its gear alone" {
              let met, events, world = meeting (Some StoryDifficulty.Normal) (partyOf "fighter" 4 1) toll

              let leader = world.Characters[takers]
              let others = Bands.joining events |> List.map (fun id -> world.Characters[id])

              Expect.equal leader.Name "Toll-Taker Leader" "a name of their own"
              Expect.equal { leader with Name = "The Toll-Takers" } met.Characters[takers] "else the one who was there"
              Expect.equal others.Length 2 "two more"
              Expect.all others (fun one -> one.Name.EndsWith " Toll-Taker") "named as the band is"
              Expect.equal (others |> List.map _.Visual |> List.distinct |> List.length) 2 "looks of their own"
              Expect.all others _.Visual.Contains("leather aprons") "clothes as the band's"

              let gear id = World.itemsHeldBy id world |> List.map _.Name |> List.sort

              let block = (Srd.tryStatBlock "bandit").Value

              for one in others do
                  Expect.equal one.Hp.Max leader.Hp.Max "the same hit points"
                  Expect.equal (gear one.Id).Length block.Gear.Length $"{one.Name}'s gear"
                  Expect.equal one.Purse 0 "no coins of their own"

              let said = Bands.told world events
              Expect.equal said.Length 1 "one sentence"
              Expect.stringStarts said.Head "Two more stand with Toll-Taker Leader: " "code's words"
          }

          test "a page that tells of more than stand says that the rest are gone" {
              let _, events, world =
                  meeting
                      (Some StoryDifficulty.Gentle)
                      (partyOf "fighter" 4 1)
                      (hostile "Hooded Smuggler" "five men in dark cloaks" "bandit")

              Expect.equal world.Characters[CharacterId "hooded-smuggler"].Name "Hooded Smuggler" "one's name is kept"
              Expect.equal (Bands.joining events).Length 1 "one more"

              Expect.stringContains
                  (Bands.told world events |> String.concat " ")
                  "hang back, and are soon gone"
                  "the rest"
          }

          test "one creature that is a pair of something, or is told beside others, is one" {
              for look in
                  [ "a pair of glowing eyes in the dark brush"
                    "a pair of worn leather boots under the curtain"
                    "a rattling collection of bones"
                    "a line of shadow along the wall"
                    "Taller than most men, with a broken nose"
                    "One of the guards, half asleep"
                    "Captain of the guards"
                    "Leader of the raiders"
                    "Broad as two men, bald" ] do
                  Expect.isFalse (BandWords.isLook look) look

              for look in
                  [ "a pair of hooded men"
                    "a cluster of small, ragged goblins"
                    "A group of three men in leather aprons"
                    "a pack of lean wolves"
                    "two broad-shouldered men with clubs"
                    "Rough-looking men with notched blades" ] do
                  Expect.isTrue (BandWords.isLook look) look

              let told name block page = (BandWords.told name [ "a thin man" ] (Some block) page).IsMany

              for name, block, page in
                  [ "Hooded Man", "bandit", "Two of the men at the bar look up."
                    "Scarred Man", "bandit", "He blocks the way of the two men."
                    "Hooded Bandit", "bandit", "Two days after the bandits came, one is back."
                    "Wounded Guard", "guard", "He is alone. The other five guards are dead."
                    "Grey Wolf", "wolf", "Four hours of wolves howling, and one steps out." ] do
                  Expect.isFalse (told name block page) page

              Expect.isTrue (told "Hooded Bandit" "bandit" "Three hooded bandits step out.") "three"

              for name, look in
                  [ "Sour Pike", "taller than most men, with a broken nose"; "Harl Voss", "captain of the guards" ] do
                  let met, _ = apply (partyOf "fighter" 4 1) [ hostile name look "bandit" ]
                  Expect.isEmpty (gather None met) $"{name} is one"
          }

          test "whom a planned group fears or serves does not make it a gang" {
              for role in
                  [ "A group of merchants robbed by bandits"
                    "A band of healers who tend raiders and soldiers alike"
                    "A crew who hide from the bandits"
                    "A group of art collectors who fund the museum"
                    "A group of weavers who fear the city guard" ] do
                  Expect.isNone (BandWords.block "The Lantern Company" role) role

              Expect.equal (BandWords.block "The Wardens" "A patrol that hunts smugglers") (Some "guard") "a patrol"
          }

          test "a band that fled comes back whole, and is still found by its name" {
              let before = fighting ()

              let cave: Op =
                  CreateLocation
                      { Name = "Ledge Cave"
                        Description = "a dry cave"
                        Visual = "dark cave mouth"
                        ConnectTo = Some(Place "here")
                        WayThere = "up"
                        WayBack = "down"
                        PartyEntersNow = false }

              let world, _ = apply { before with Combat = None } [ cave ]
              let foes = World.bandMembers world.Bands.Head

              let fled = Evolve.fold world (foes |> List.map (fun id -> CharacterMoved(id, LocationId "ledge-cave")))

              let back, _ = apply fled [ MoveCharacter(takers, Place "here") ]
              Expect.equal (List.sort (foesIn back)) (List.sort foes) "all of them"
              Expect.isTrue (Names.answersTo back back.Characters[takers] "The Toll-Takers") "by the old name"

              // The page makes them again by their name.
              let called, _ = apply fled [ toll ]
              Expect.equal called.Characters.Count fled.Characters.Count "no second band"
              Expect.equal (List.sort (foesIn called)) (List.sort foes) "all of them come"

              let entry: CastEntry =
                  { Key = CastKey "k9"
                    Kind = CastPerson
                    Name = "The Toll-Takers"
                    Role = "a gang"
                    Wants = None
                    Bound = None
                    Safe = false
                    Hub = None
                    Pronouns = None }

              Expect.equal
                  (StoryArc.namesake called entry)
                  (Some(EntityRef.Character takers))
                  "a plan written afterwards finds the leader"
          }

          test "a prisoner who lies there takes no place in the fight" {
              let party = partyOf "fighter" 4 1
              let tied, _ = apply party [ hostile "Bound Man" "a man in ropes" "bandit" ]
              let tied = Evolve.fold tied [ TagSet(EntityRef.Character(CharacterId "bound-man"), "captive") ]
              let met, _ = apply tied [ toll ]

              let count =
                  Bands.gather (Some StoryDifficulty.Hard) 7UL 1 [] "" met [ takers ] |> Bands.joining |> List.length

              Expect.equal count 3 "four of them, as without him"
          }

          test "when the leader is dead and others live, the band is not made anew" {
              let world = Evolve.fold { fighting () with Combat = None } [ felled takers ]

              let _, _, rejected = Decide.applyOps (ctx [ 4 ]) world [ npc "The Toll-Takers" (Some "bandit") ]

              Expect.stringContains
                  (rejected |> List.collect _.Errors |> String.concat " ")
                  "still live"
                  "the page is told who is left"
          }

          test "the number that the page tells is the most there are" {
              let met, _ = apply (partyOf "fighter" 4 1) [ hostile "The Toll-Takers" "a gang" "bandit" ]

              let told narration =
                  Bands.gather (Some StoryDifficulty.Hard) 7UL 1 [] narration met [ takers ]
                  |> Bands.joining
                  |> List.length

              Expect.equal (told "Two men step out of the rain.") 1 "two"
              Expect.equal (told "The Toll-Takers step out of the rain.") 3 "no number"
          }

          test
              "one foe stays one: alone, a swarm, children, hurt, a prisoner, with another of its kind, or after a fight" {
              let party = partyOf "fighter" 4 1
              let none (world: World) why = Expect.isEmpty (gather None world) why

              let met foes = apply party foes |> fst
              none (met [ hostile "Hooded Smuggler" "a thin man in a hood" "bandit" ]) "one man"
              none (met [ hostile "Jon Banks" "a man with two knives" "bandit" ]) "a name that ends in s"
              none (met [ hostile "The Rats" "a carpet of rats" "swarm-of-rats" ]) "a swarm"
              none (met [ hostile "The Canal Rats" "a gang of street urchins" "commoner" ]) "children"

              none
                  (met
                      [ hostile "Goblins" "small and quick" "goblin-warrior"
                        hostile "Grash" "a goblin" "goblin-warrior" ])
                  "the page made them one by one"

              let band = met [ toll ]
              let after events = Evolve.fold band events

              none
                  (after
                      [ Damaged(
                            takers,
                            1,
                            Slashing,
                            "a cut",
                            { band.Characters[takers].Hp with
                                Current = 10 }
                        ) ])
                  "hurt"

              none (after [ TagSet(EntityRef.Character takers, "captive") ]) "a prisoner"

              let fought: Page =
                  { ArcTests.blank with
                      Number = 1
                      Events = fst (Combat.ambush 7UL 1 band [ StartFight([ takers ], false, "") ]) }

              Expect.isEmpty (Bands.gather None 7UL 2 [ fought ] "" band [ takers ]) "they have fought as one"
              none (Evolve.fold band fought.Events) "in the middle of such a fight, from an older story"
          }

          test "what the leader is brought to, all are; and the leader takes them along" {
              let _, _, world = meeting (Some StoryDifficulty.Normal) (partyOf "fighter" 4 1) toll

              let won, _ = apply world [ SetAttitude(takers, Friendly) ]
              Expect.isEmpty (foesIn won) "none of them is an enemy"

              let cave: Op =
                  CreateLocation
                      { Name = "Ledge Cave"
                        Description = "a dry cave"
                        Visual = "dark cave mouth"
                        ConnectTo = Some(Place "here")
                        WayThere = "up"
                        WayBack = "down"
                        PartyEntersNow = false }

              let gone, _ = apply won [ cave; MoveCharacter(takers, Place "ledge-cave") ]
              let band = gone.Bands.Head

              Expect.all
                  (World.bandMembers band)
                  (fun id -> gone.Characters[id].Location = LocationId "ledge-cave")
                  "all of them go"
          }

          test "when the leader falls one of them saves for all, and they go the same way" {
              let before = fighting ()
              let after = Evolve.fold before [ felled takers ]
              let others = before.Bands.Head.Others

              let morale roll = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ roll ]) [] before after

              let saves, broke = morale 1
              Expect.equal saves.Length 1 "one save"
              let now = Evolve.fold after broke

              Expect.all
                  others
                  (fun id -> now.Characters[id].Attitude <> Hostile || now.Characters[id].Location <> now.PartyLocation)
                  "none of them fights on"

              Expect.isEmpty (snd (morale 20)) "a passed save holds them all"
              Expect.equal (Combat.ending now now.Combat.Value).IsSome true "the fight is over"
          }

          test "a scratch on one of them breaks nobody; half of them down does" {
              let before = fighting ()
              let one, other = before.Bands.Head.Others.Head, before.Bands.Head.Others[1]
              let hp = before.Characters[one].Hp

              let morale world = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ 1 ]) [] before world |> fst

              Expect.isEmpty
                  (morale (Evolve.fold before [ Damaged(one, 9, Slashing, "a cut", { hp with Current = 2 }) ]))
                  "one is badly hurt"

              Expect.isEmpty (morale (Evolve.fold before [ felled one ])) "one of three is down"
              Expect.equal (morale (Evolve.fold before [ felled one; felled other ])).Length 1 "two of three"
          }

          test "a demand to give up is met or refused by all" {
              let fight = fighting ()
              let one, other = fight.Bands.Head.Others.Head, fight.Bands.Head.Others[1]
              let before = Evolve.fold fight [ felled one ]
              let hp = before.Characters[other].Hp
              let hurt = Evolve.fold before [ Damaged(other, 9, Slashing, "a cut", { hp with Current = 2 }) ]

              let held roll = FoeAi.moraleWith None (fun _ -> Rng.fixedRolls [ roll ]) [ other ] before hurt |> snd

              let steeled =
                  held 20
                  |> List.choose (function
                      | EdgeWon edge when edge.Kind = EdgeKind.Steeled -> Some edge.On
                      | _ -> None)

              Expect.equal (List.sort steeled) (List.sort [ takers; other ]) "both hold"
              let now = Evolve.fold hurt (held 1)
              Expect.isEmpty (foesIn now) "both give up or go"
          }

          test "a demand for gold is one, and the leader makes it" {
              let world = fighting ()

              let _, way =
                  apply
                      { world with Combat = None }
                      [ CreateLocation
                            { Name = "Ledge Cave"
                              Description = "a dry cave"
                              Visual = "dark cave mouth"
                              ConnectTo = Some(Place "here")
                              WayThere = "up"
                              WayBack = "down"
                              PartyEntersNow = false } ]

              let robbing =
                  Evolve.fold
                      (Evolve.fold world way)
                      [ yield! World.bandMembers world.Bands.Head |> List.map (fun id -> FoeAimed(id, FoeAim.Rob))
                        GoldChanged(world.Party.Head, 100) ]

              match Ransom.asked robbing with
              | [ RansomAsked(by, _) ] -> Expect.equal by takers "the leader"
              | other -> failtest $"{other}"
          }

          test "experience comes for each of them, as the rules give it" {
              let world = fighting ()
              let foes = World.bandMembers world.Bands.Head
              let dead = Evolve.fold world (foes |> List.map felled)

              let gained =
                  Combat.close dead
                  |> List.sumBy (function
                      | XpGained(_, amount) -> amount
                      | _ -> 0)

              Expect.equal gained (4 * (3 * 25 / 4)) "three bandits, shared by four"
          }

          test "the band's name still finds its leader, and a beaten band does not come again" {
              let world = Evolve.fold (fighting ()) []

              let again (world: World) =
                  let _, _, rejected =
                      Decide.applyOps (ctx [ 4 ]) { world with Combat = None } [ npc "The Toll-Takers" (Some "bandit") ]

                  rejected |> List.map (fun one -> one.Errors |> String.concat " ") |> String.concat " "

              Expect.stringContains (again world) "'the-toll-takers'" "they are here"
              let foes = World.bandMembers world.Bands.Head
              Expect.stringContains (again (Evolve.fold world (foes |> List.map felled))) "are dead" "they are beaten"
          }

          testList
              "a monster that only the page has"
              [ for name, block, text in
                    [ "Pale Lizard", "wolf", "People scream and run as the pale lizard drops from the roof."
                      "Bloated Thing", "wolf", "Rats scatter as the bloated thing climbs out of the well."
                      "Masked Duellist", "bandit", "The guards laugh and make way for the masked duellist."
                      "Pale Lizard", "wolf", "Two wolves howl far away. The pale lizard drops on Una."
                      "Yellow Eyes", "wolf", "Two yellow eyes open in the dark, and the thing behind them springs." ] do
                    test $"one: {text}" { Expect.equal (newOnes id name block text) [ name ] "alone" }

                test "the page's own number of it counts, wherever it stands" {
                    let bulls =
                        newOnes
                            id
                            "Black Bull"
                            "wolf"
                            "Dust rose. Down the lane came two black bulls. One lowered its head."

                    Expect.equal bulls.Length 2 "two"
                    Expect.isTrue (bulls |> List.forall _.EndsWith("Bull")) $"bulls, not wolves: {bulls}"

                    let robbers = newOnes id "Two Robbers with Cudgels" "bandit" "Two robbers with cudgels step out."
                    Expect.equal robbers.Length 2 "two"
                    Expect.contains robbers "Robber Leader" "a name to say"
                    let dogs = newOnes id "Wild Dogs" "wolf" "Three wild dogs come over the snow."
                    Expect.contains dogs "Largest Dog" "one of them, not all"
                }

                test "a companion and a prisoner beside the heroes are no part of it" {
                    let beside (world: World) =
                        let tam = CharacterId "old-tam"

                        let made, _ =
                            apply world [ npc "Old Tam" (Some "bandit"); hostile "Bound Man" "a man in ropes" "bandit" ]

                        let made = Evolve.fold made [ TagSet(EntityRef.Character(CharacterId "bound-man"), "captive") ]

                        { made with
                            Party = made.Party @ [ tam ]
                            Characters =
                                made.Characters.Change(
                                    tam,
                                    Option.map (fun one ->
                                        { one with
                                            Attitude = Friendly
                                            Joined = Some made.Clock })
                                ) }

                    let robbers =
                        newOnes beside "Hooded Robber" "bandit" "From the ditch rise three hooded robbers, and swing."

                    Expect.equal (robbers |> List.except [ "Bound Man" ]).Length 3 $"three robbers: {robbers}"
                } ]

          test "an area spell at the band reaches those who have just come, a blow or a single spell does not" {
              let _, events, world = meeting (Some StoryDifficulty.Normal) (partyOf "fighter" 4 1) toll

              let after kind =
                  (Combat.atGathered
                      events
                      { Actor = world.Party.Head
                        Intent = "at them"
                        Kind = kind })
                      .Kind

              Expect.equal
                  (after (Cast(SpellId "burning-hands", [ takers ])))
                  (Cast(SpellId "burning-hands", World.bandMembers world.Bands.Head))
                  "all of them"

              for kind in
                  [ Cast(SpellId "fire-bolt", [ takers ])
                    Attack(takers, None)
                    Cast(SpellId "burning-hands", [ CharacterId "somebody-else" ]) ] do
                  Expect.equal (after kind) kind "as it was"
          }

          test "a blow at a prisoner of the band stays on the prisoner, when the words mean a prisoner" {
              let world =
                  Evolve.fold
                      (fighting ())
                      [ AttitudeChanged(takers, Indifferent)
                        BoundSet(takers, true)
                        ConditionAdded(takers, Restrained, None) ]

              let after input kind =
                  (RightTarget.settle
                      world
                      []
                      input
                      [ { Actor = world.Party.Head
                          Intent = input
                          Kind = kind } ])
                      .Head.Kind

              let bolt = Cast(SpellId "fire-bolt", [ takers ])

              for input, kind in
                  [ "Bram cuts the prisoner's throat.", Attack(takers, None)
                    "I stab the bound man.", Attack(takers, None)
                    "I cast Fire Bolt at the captive.", bolt ] do
                  Expect.equal (after input kind) kind input

              match after "I hit the nearest raider." (Attack(takers, None)) with
              | Attack(target, _) -> Expect.contains world.Bands.Head.Others target "a raider who stands"
              | other -> failtest $"{other}"
          }

          testList
              "blows that the words set apart, on the page where a band gathers"
              [ let _, events, world = meeting (Some StoryDifficulty.Normal) (partyOf "fighter" 4 1) toll
                let members = World.bandMembers world.Bands.Head

                /// The place in the band of each hero's target.
                let targets input intents =
                    intents
                    |> List.mapi (fun index intent ->
                        { Actor = world.Party[index]
                          Intent = intent
                          Kind = Attack(takers, None) })
                    |> Bands.spread world input events
                    |> List.map (fun action ->
                        match action.Kind with
                        | Attack(target, _) -> members |> List.findIndex ((=) target)
                        | _ -> failtest "a blow")

                for input, intents, wanted in
                    [ "Bram swings his longsword at the nearest raider, and Mira stabs at the one beside him.",
                      [ "stab at the raider beside him"; "swing his longsword at the nearest raider" ],
                      [ 0; 1 ]
                      "Bram strikes at the nearest watchman, Mira at the one behind him.",
                      [ "strikes at the watchman behind him with her shortsword"
                        "strikes at the nearest watchman with his longsword" ],
                      [ 0; 1 ]
                      "Mira shoots at the other one, Bram hits the first raider.",
                      [ "fires an arrow at the other one"; "hits the first raider with his sword" ],
                      [ 1; 0 ]
                      "Bram goes for the nearest and Mira for their leader.",
                      [ "strikes the nearest raider"; "strikes their leader"; "strikes at the leader" ],
                      [ 1; 0; 0 ]
                      "I hit the first, Mira the second, Tove the third and Kester the fourth.",
                      [ "hits the first raider"
                        "hits the second raider"
                        "hits the third raider"
                        "hits the fourth raider" ],
                      [ 0; 1; 2; 0 ]
                      // Nobody is set apart.
                      "We attack the raiders.",
                      [ "charges to strike a raider"
                        "fires a shot at the approaching raiders"
                        "strikes at the nearest raider" ],
                      [ 0; 0; 0 ]
                      "We both strike the nearest raider.",
                      [ "strikes the nearest raider"; "strikes at the nearest raider with her dagger" ],
                      [ 0; 0 ]
                      "Bram strikes the nearest raider, Mira stabs the same raider in the leg.",
                      [ "strikes the nearest raider"; "stabs the same raider in the leg" ],
                      [ 0; 0 ]
                      "Bram strikes the nearest raider. Mira shoots an arrow at the raider too.",
                      [ "strikes the nearest raider"; "shoots an arrow at the raider" ],
                      [ 0; 0 ]
                      // One creature under two names, its parts, and another blow (saved lines of real play).
                      "Bram swings at the creature's torso, while Mira aims at the zombie's head.",
                      [ "swings at the creature's torso"; "aims at the zombie's head" ],
                      [ 0; 0 ]
                      "Bram swings his sword at the staggering lurker, while Mira delivers another heavy strike.",
                      [ "swings his sword at the staggering lurker"; "delivers another heavy strike" ],
                      [ 0; 0 ]
                      "I strike the other one.", [ "strikes the other one" ], [ 0 ] ] do
                    test input { Expect.equal (targets input intents) wanted "each at their own" }

                test "a spell at one goes as a blow does, and a foe's own order stays" {
                    let bolt = SpellId "fire-bolt"

                    let acts =
                        [ { Actor = world.Party[0]
                            Intent = "strikes the nearest raider"
                            Kind = Attack(takers, None) }
                          { Actor = world.Party[1]
                            Intent = "casts at the one behind him"
                            Kind = Cast(bolt, [ takers ]) } ]

                    let spread =
                        Bands.spread
                            world
                            "Bram strikes the nearest raider, Mira casts at the one behind him"
                            events
                            acts

                    Expect.equal spread[1].Kind (Cast(bolt, [ members[1] ])) "the one behind"

                    Expect.equal
                        (Bands.spread world "the nearest, the one behind him" [] acts)
                        acts
                        "no band has gathered"
                } ]

          testList
              "a hero strikes one of a band that has given up"
              [ let gaveUp () =
                    let _, _, world = meeting (Some StoryDifficulty.Normal) (partyOf "fighter" 4 1) toll
                    let ids = World.bandMembers world.Bands.Head

                    let world =
                        Evolve.fold
                            world
                            [ for id in ids do
                                  AttitudeChanged(id, Indifferent)
                              FoesPaid ids ]

                    world, ids

                let strike (world: World) target =
                    let blow: PlannedAction =
                        { Actor = world.Party.Head
                          Intent = $"strikes {world.Characters[target].Name}"
                          Kind = Attack(target, None) }

                    let foes = Combat.partyAttacks 7UL 3 world [ blow ] |> Combat.startingFoes world

                    let play =
                        Combat.playRoundWith (Some StoryDifficulty.Normal) 7UL 3 world foes [] [ blow ]
                        |> Option.defaultWith (fun () -> failtest "a round")

                    play, Evolve.fold play.Outcome.World (Combat.close play.Outcome.World)

                let isHostile (world: World) id = world.Characters[id].Attitude = Hostile

                test "the others take up the fight, from the next round on" {
                    let world, ids = gaveUp ()
                    let play, after = strike world ids[1]
                    Expect.all ids (isHostile after) "all of them"
                    Expect.isSome after.Combat "the fight goes on"

                    let order = after.Combat.Value.Order
                    Expect.all ids (CombatOrders.inOrder after.Combat.Value) "in the order"

                    Expect.equal
                        (order |> List.distinctBy (fun (one: Combatant) -> one.Id)).Length
                        order.Length
                        "once each"

                    for id in [ ids[0]; ids[2] ] do
                        Expect.isFalse (play.Orders |> List.exists (fun one -> one.Actor = id)) "no act this round"

                    let next =
                        Combat.playRoundWith (Some StoryDifficulty.Normal) 7UL 4 after [] play.Orders []
                        |> Option.defaultWith (fun () -> failtest "a round")

                    Expect.isTrue (next.Orders |> List.exists (fun one -> one.Actor = ids[0])) "and one in the next"
                    Expect.isEmpty (Invariants.check world after) "a sound world"

                    let told = Bands.toldRoused world after play.Outcome.Events
                    Expect.equal told.Length 1 "one sentence"
                    Expect.stringContains told.Head "take up the fight again" "code's words"
                    Expect.stringContains told.Head world.Characters[ids[2]].Name "who"
                }

                test "wounds stay, and nobody pays twice" {
                    let world, ids = gaveUp ()
                    let foe = world.Characters[ids[0]]

                    let world =
                        Evolve.fold
                            world
                            [ Damaged(foe.Id, 5, Slashing, "a blow", { foe.Hp with Current = foe.Hp.Max - 5 }) ]

                    let _, after = strike world ids[1]
                    Expect.isTrue (isHostile after ids[0]) "hurt, and an enemy again"
                    Expect.equal after.Characters[ids[0]].Hp.Current (foe.Hp.Max - 5) "as they were"

                    let over = Evolve.fold after (ids |> List.map (fun id -> LifeChanged(id, Dead)))

                    Expect.isFalse
                        (Combat.close over
                         |> List.exists (function
                             | XpGained _ -> true
                             | _ -> false))
                        "no XP"
                }

                test "not one who is bound, out cold, fallen or gone" {
                    let world, ids = gaveUp ()


                    for keptOut in
                        [ [ BoundSet(ids[2], true); ConditionAdded(ids[2], Restrained, None) ]
                          [ ConditionAdded(ids[2], Unconscious, None) ]
                          [ LifeChanged(ids[2], Dead) ]
                          [ CharacterMoved(ids[2], LocationId "far-away") ] ] do
                        let world = Evolve.fold world keptOut
                        let _, after = strike world ids[1]
                        Expect.isTrue (isHostile after ids[0]) "one of them stands"
                        Expect.isFalse (isHostile after ids[2]) $"{keptOut}"
                }

                test "in a fight that still runs too" {
                    let world = fighting ()
                    let ids = World.bandMembers world.Bands.Head

                    let world, _ = apply world [ hostile "Grim Hound" "a black hound" "wolf" ]

                    let world =
                        Evolve.fold
                            world
                            [ CombatantJoined
                                  { world.Combat.Value.Order.Head with
                                      Id = CharacterId "grim-hound"
                                      Side = FoeSide }
                              for id in ids do
                                  AttitudeChanged(id, Indifferent) ]

                    let play, after = strike world ids[0]
                    Expect.all ids.Tail (isHostile after) "the others"

                    for id in ids.Tail do
                        Expect.isFalse (play.Orders |> List.exists (fun one -> one.Actor = id)) "no act this round"
                } ]

          test "a blow at a fallen one of the band is meant for one who stands, unless the words name the fallen" {
              let world = Evolve.fold (fighting ()) [ felled takers ]

              let blow: PlannedAction =
                  { Actor = world.Party.Head
                    Intent = "strikes the nearest raider"
                    Kind = Attack(takers, None) }

              let struck input =
                  match (RightTarget.settle world [] input [ blow ]).Head.Kind with
                  | Attack(target, _) -> target
                  | _ -> failtest "a blow"

              Expect.contains world.Bands.Head.Others (struck "I hit the nearest raider") "one who stands"
              Expect.equal (struck "I kick the Toll-Taker Leader's body") takers "as the words have it"
              Expect.equal (struck "I kick their dead leader") takers "a body is a body"
              Expect.equal (struck "I kick the body") takers "a body is a body"

              for line in
                  [ "I attack the raiders"
                    "I strike the raider dead"
                    "I step over the body and hit the nearest raider"
                    "I step past the dead leader and hit the nearest one" ] do
                  Expect.contains world.Bands.Head.Others (struck line) line
          } ]
