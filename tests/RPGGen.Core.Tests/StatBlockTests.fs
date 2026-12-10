/// Stat-block strikes and fight XP (#97, docs/combat-rounds.md §6 and §7), pinned to the SRD 5.2.1 text.
module RPGGen.Core.Tests.StatBlockTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

/// The fixture world plus one NPC of each given stat block (ids: the block key).
let private withFoes keys =
    let foes = keys |> List.map (fun (key: string) -> npc key (Some key))
    fst (apply world foes)

let private foe (built: World) key = built.Characters[CharacterId key]

let private names (strike: Sheet.Strike) = strike.Lines |> List.map _.Name

[<Tests>]
let multiattackData =
    testList
        "multiattack data"
        [ test "only the bandit captain, the scout and the brown bear have a Multiattack (SRD 5.2.1)" {
              let found =
                  Srd.statBlocks
                  |> List.choose (fun block -> block.Multiattack |> Option.map (fun rule -> block.Key, rule))

              Expect.equal
                  found
                  [ "bandit-captain", Srd.AnyOf(2, [ "Scimitar"; "Pistol" ])
                    "scout", Srd.AnyOf(2, [ "Shortsword"; "Longbow" ])
                    "brown-bear", Srd.Sequence [ "Bite"; "Claw" ] ]
                  "two attacks in any combination; one Bite and one Claw"
          }

          test "every Multiattack names lines the stat block has" {
              for block in Srd.statBlocks do
                  match block.Multiattack with
                  | None -> ()
                  | Some(Srd.Sequence lines)
                  | Some(Srd.AnyOf(_, lines)) ->
                      for line in lines do
                          Expect.isTrue
                              (block.Attacks |> List.exists (fun attack -> attack.Name = line))
                              $"{block.Key} has a {line} line"
          }

          test "XP values match the SRD" {
              let xp = Srd.statBlocks |> List.map (fun block -> block.Key, block.Xp) |> Map.ofList

              Expect.equal xp["commoner"] 10 ""
              Expect.equal xp["wolf"] 50 ""
              Expect.equal xp["brown-bear"] 200 ""
              Expect.equal xp["ogre"] 450 ""
              Expect.equal xp["bandit-captain"] 450 ""
              Expect.equal xp["scout"] 100 ""
          } ]

[<Tests>]
let strikes =
    let built = withFoes [ "wolf"; "brown-bear"; "bandit-captain"; "scout"; "ogre"; "commoner" ]

    testList
        "strike by attack-line name"
        [ test "attackLine finds a line by name, ignoring case" {
              let bear = foe built "brown-bear"
              Expect.equal (Sheet.attackLine bear "claw" |> Option.map _.Name) (Some "Claw") ""
              Expect.isNone (Sheet.attackLine bear "Tail") "no such line"
              Expect.isNone (Sheet.attackLine (mira' built) "Bite") "a PC has no stat-block lines"
          }

          test "a single-attack foe rolls its one line" {
              let wolfStrike = Sheet.strike (foe built "wolf") Close "Bite"
              Expect.equal (names wolfStrike) [ "Bite" ] ""
              Expect.isFalse wolfStrike.Fallback ""
          }

          test "a Strike with any line of the bear's Multiattack rolls Bite then Claw" {
              for asked in [ "Bite"; "Claw" ] do
                  let strike = Sheet.strike (foe built "brown-bear") Close asked
                  Expect.equal (names strike) [ "Bite"; "Claw" ] $"asking for {asked}"
                  Expect.isFalse strike.Fallback ""
          }

          test "the captain makes two attacks with the line asked for" {
              Expect.equal
                  (names (Sheet.strike (foe built "bandit-captain") Close "Scimitar"))
                  [ "Scimitar"; "Scimitar" ]
                  ""

              Expect.equal (names (Sheet.strike (foe built "bandit-captain") Near "Pistol")) [ "Pistol"; "Pistol" ] ""
          }

          test "an unknown line falls back to the first one that works, and is flagged" {
              let strike = Sheet.strike (foe built "scout") Close "Claws"
              Expect.equal (names strike) [ "Shortsword"; "Shortsword" ] "the first line, as a Multiattack"
              Expect.isTrue strike.Fallback ""
          }

          test "a melee line at Far falls back to the ranged line" {
              let strike = Sheet.strike (foe built "bandit-captain") Far "Scimitar"
              Expect.equal (names strike) [ "Pistol"; "Pistol" ] ""
              Expect.isTrue strike.Fallback ""

              let ogre = Sheet.strike (foe built "ogre") Far "Greatclub"
              Expect.equal (names ogre) [ "Javelin" ] "the ogre throws a javelin"
          }

          test "a foe with only melee lines has no strike at Far" {
              for key in [ "wolf"; "brown-bear"; "commoner" ] do
                  let strike = Sheet.strike (foe built key) Far (foe built key).Attacks.Head.Name
                  Expect.isEmpty strike.Lines $"{key} cannot reach"
          }

          test "Near and Close allow every line" {
              for zone in [ Close; Near ] do
                  Expect.equal (names (Sheet.strike (foe built "ogre") zone "Javelin")) [ "Javelin" ] ""
          }

          test "an NPC with no recorded stat block makes a plain strike" {
              let legacy =
                  { foe built "wolf" with
                      StatBlock = None }

              Expect.equal (names (Sheet.strike legacy Close "Bite")) [ "Bite" ] ""
          } ]

[<Tests>]
let fightXp =
    testList
        "fight XP"
        [ test "a foe is worth its stat block's XP; a missing stat block is a commoner; a PC nothing" {
              let built = withFoes [ "ogre"; "wolf" ]
              Expect.equal (Decide.foeXp built (CharacterId "ogre")) 450 ""
              Expect.equal (Decide.foeXp built (CharacterId "old-tam")) 10 "Tam is a commoner"
              Expect.equal (Decide.foeXp built (CharacterId "mira")) 0 "a PC"
              Expect.equal (Decide.foeXp built (CharacterId "nobody")) 0 "unknown"
          }

          test "the XP of the defeated is shared among the living party, rounded down" {
              let built = withFoes [ "wolf"; "goblin-warrior" ]
              let defeated = [ CharacterId "wolf"; CharacterId "goblin-warrior" ]
              Expect.equal (Decide.fightXpEach built defeated) 50 "(50 + 50) / 2"
              Expect.equal (Decide.fightXpEach built [ CharacterId "wolf"; CharacterId "old-tam" ]) 30 "(50 + 10) / 2"
              Expect.equal (Decide.fightXpEach built [ CharacterId "old-tam" ]) 5 "10 / 2"
              Expect.equal (Decide.fightXpEach built [ CharacterId "wolf"; CharacterId "wolf" ]) 25 "counted once"
          }

          test "a dead party member takes no share" {
              let built = withFoes [ "wolf" ]

              let dead =
                  { built with
                      Characters = built.Characters.Add(CharacterId "bram", { bram' built with Life = Dead }) }

              Expect.equal (Decide.fightXpEach dead [ CharacterId "wolf" ]) 50 "Mira alone"
          }

          test "awardFightXp emits XpGained for each living member, and level-ups" {
              let built = withFoes [ "ogre"; "brown-bear" ]
              let events = Decide.awardFightXp built [ CharacterId "ogre"; CharacterId "brown-bear" ]

              Expect.equal
                  (events
                   |> List.choose (function
                       | XpGained(who, amount) -> Some(who, amount)
                       | _ -> None))
                  [ CharacterId "mira", 325; CharacterId "bram", 325 ]
                  "650 shared by two"

              Expect.equal (events |> List.filter _.IsLevelGained |> List.length) 2 "325 passes level 2 at 300"
          }

          test "nothing defeated, or less than one XP each, awards nothing" {
              let built = withFoes [ "wolf" ]
              Expect.isEmpty (Decide.awardFightXp built []) ""
              Expect.isEmpty (Decide.awardFightXp built [ CharacterId "mira" ]) "a PC is not a foe"
          } ]
