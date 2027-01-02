module RPGGen.Core.Tests.PowersTests

open Expecto
open RPGGen.Core

/// Every spell that code can prepare for anybody.
let private preparable =
    [ for entry in Spells.casting do
          for level in 1..20 do
              yield! Spellcasting.prepared entry.Class level |> Option.defaultValue Set.empty ]
    |> List.distinct
    |> List.choose Spells.tryFind

let private heroOf (key: string) (level: int) : Character =
    let mira = Fixture.world.Characters[Fixture.world.Party.Head]

    let fresh =
        { mira with
            Class = Some key
            Level = 1
            Xp = 0
            Spells = Spellcasting.prepared key 1
            Resources = Map.foldBack Map.add (Spellcasting.pools key 1) (ClassFeatures.pools key 1 mira.Abilities) }

    let world =
        { Fixture.world with
            Characters = Fixture.world.Characters.Add(fresh.Id, fresh) }

    if level = 1 then
        fresh
    else
        (Xp.gain fresh Srd.xpForLevel[level - 1] |> Evolve.fold world).Characters[fresh.Id]

[<Tests>]
let tests =
    testList
        "powers"
        [ test "each narrated spell that code prepares has a line of its own, and no other has one (#595)" {
              let narrated = preparable |> List.filter _.Effect.IsNarrated |> List.map _.Key |> Set.ofList
              Expect.isEmpty (Set.difference narrated (Spells.told |> Map.keys |> Set.ofSeq)) "a line for each"

              for key in Spells.told.Keys do
                  Expect.isTrue
                      // Faerie Fire is a save, and what it does is told all the same (#610).
                      (key = "faerie-fire" || Spells.tryFind key |> Option.exists _.Effect.IsNarrated)
                      $"{key} is a spell that the story tells"
          }

          test "the sheet says what is a bonus action" {
              let isTold key level name =
                  let sheet = Powers.sheet (heroOf key level)

                  (sheet.Spells |> List.collect _.Spells) @ sheet.Features
                  |> List.find (fun power -> power.Name = name)
                  |> _.Told.Contains("bonus action")

              for key, level, name, expected in
                  [ "cleric", 1, "Healing Word", true
                    "cleric", 1, "Cure Wounds", false
                    "fighter", 1, "Second Wind", true
                    "barbarian", 1, "Rage", true
                    "fighter", 2, "Action Surge", false
                    "paladin", 3, "Channel Divinity", true
                    "cleric", 2, "Channel Divinity", false ] do
                  Expect.equal (isTold key level name) expected $"{key}: {name}"
          }

          test "how long a power lasts is told as it is played" {
              let user key =
                  { heroOf key 1 with
                      Id = CharacterId "user"
                      Life = Alive
                      Location = Fixture.world.PartyLocation }

              let friend = Fixture.world.Party.Head

              for key, power, feature, told, minutes in
                  [ "barbarian", UseFeature.FeatureUse.Rage, Features.Rage, "ten minutes", 10
                    "bard", UseFeature.FeatureUse.BardicInspiration friend, Features.BardicInspiration, "an hour", 60 ] do
                  let user = user key
                  let world = Evolve.evolve Fixture.world (CharacterCreated user)

                  let used =
                      UseFeature.useFeature
                          (Rng.seeded 1UL)
                          world
                          { UseFeature.UseFeature.User = user.Id
                            Use = power }
                      |> Result.defaultWith (failwithf "%A")

                  let ends =
                      used.Events
                      |> List.pick (function
                          | FeatureStarted(_, held) -> Some held.Ends
                          | _ -> None)

                  Expect.equal ends (Some(GameTime(World.startMinute world + minutes))) key
                  Expect.stringContains (snd (Features.told key 1 feature)) told key
          }

          test "a ritual's line says that it costs no slot outside a fight" {
              let lines =
                  (Powers.sheet
                      { heroOf "druid" 1 with
                          Spells = Some(set [ "speak-with-animals"; "goodberry" ]) })
                      .Spells
                  |> List.collect _.Spells
                  |> List.map _.Told

              Expect.equal
                  (lines |> List.filter _.EndsWith("Outside a fight it takes ten minutes and no slot.") |> List.length)
                  1
                  "one of the two"
          }

          test "no hero is given a spell that nobody can cast, and an older one loses it (#610)" {
              Expect.isEmpty
                  (preparable |> List.map _.Key |> List.filter (fun key -> key = "revivify" || key = "counterspell"))
                  "neither is prepared"

              let cleric =
                  { heroOf "cleric" 7 with
                      Id = CharacterId "old"
                      Spells = Some(set [ "cure-wounds"; "revivify" ]) }

              Expect.equal
                  (Evolve.evolve Fixture.world (CharacterCreated cleric)).Characters[cleric.Id].Spells
                  (Some(set [ "cure-wounds" ]))
                  "taken off the sheet"
          }

          test "a caster's sheet: spells by level with the slots left, and a cantrip as strong as the caster (#595)" {
              let wizard = heroOf "wizard" 5

              let wizard =
                  { wizard with
                      Resources =
                          wizard.Resources.Add(
                              Spellcasting.slotPool 1,
                              { wizard.Resources[Spellcasting.slotPool 1] with
                                  Current = 1 }
                          ) }

              let sheet = Powers.sheet wizard

              Expect.equal
                  (sheet.Spells |> List.map (fun level -> level.Title, level.Slots |> Option.bind _.Uses))
                  [ "Cantrips", None
                    "1st level", Some { Left = 1; Of = 4 }
                    "2nd level", Some { Left = 3; Of = 3 }
                    "3rd level", Some { Left = 2; Of = 2 } ]
                  "levels and slots"

              let fireBolt = sheet.Spells.Head.Spells |> List.find (fun spell -> spell.Name = "Fire Bolt")
              Expect.equal fireBolt.Told "A ranged spell attack: 2d10 fire damage on a hit." "two dice from level 5"
          }

          test "a warlock's pact slots stand once, with the features (#595)" {
              let sheet = Powers.sheet (heroOf "warlock" 3)
              Expect.isTrue (sheet.Spells |> List.forall _.Slots.IsNone) "none at the levels"
              let pact = sheet.Features |> List.find (fun power -> power.Name = "Pact Slots")
              Expect.equal pact.Uses (Some { Left = 2; Of = 2 }) "two"
              Expect.stringContains pact.Told "2nd level" "their level"
          }

          test "a feature with no rules here says so and shows no uses (#595)" {
              let features = (Powers.sheet (heroOf "fighter" 2)).Features
              let uses name = (features |> List.find (fun power -> power.Name = name)).Uses
              Expect.equal (uses "Second Wind") (Some { Left = 2; Of = 2 }) "Second Wind"
              Expect.equal (uses "Action Surge") (Some { Left = 1; Of = 1 }) "Action Surge"
              let druid = (Powers.sheet (heroOf "druid" 2)).Features
              let shape = druid |> List.find (fun power -> power.Name = "Wild Shape")
              Expect.equal (shape.Uses, shape.Told) (None, "This game has no rules for it.") "Wild Shape"
          }

          test "a level says what it brought (#595)" {
              let told key before after = Powers.brought (heroOf key before) (heroOf key after) |> Option.get
              let ending (text: string) = text.Substring(text.IndexOf ';' + 2)

              Expect.equal
                  (ending (told "wizard" 2 3))
                  "one more 1st-level spell slot; 2 more 2nd-level spell slots; the spells Hold Person, Scorching Ray."
                  "slots and spells"

              Expect.equal (ending (told "barbarian" 2 3)) "Rage up to 3." "another use"
              Expect.equal (ending (told "fighter" 1 2)) "Action Surge; Tactical Mind." "new features"
              Expect.isFalse ((told "druid" 1 2).Contains "Wild Shape") "not what the game does not play"
              Expect.stringContains (told "fighter" 4 5) "Extra Attack" "the second blow"
              Expect.equal (ending (told "rogue" 2 3)) "Steady Aim; a stronger Sneak Attack." "bigger dice"
              Expect.stringContains (told "wizard" 4 5) "stronger cantrips" "cantrips grow at 5"
              Expect.isFalse ((told "cleric" 5 9).Contains "Revivify") "no spell that nobody can cast"
              Expect.stringContains (told "warlock" 2 3) "spell slots of the 2nd level" "stronger pact slots"
              Expect.isNone (Powers.brought (heroOf "wizard" 3) (heroOf "wizard" 3)) "no level gained"
          } ]
