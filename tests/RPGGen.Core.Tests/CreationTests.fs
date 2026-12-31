/// The new-story wizard's choices become an opening spec by the SRD: every class builds with its kit and gold, and
/// the checks catch what Setup.newPc alone does not (the Standard Array, the increase, expertise, text sizes).
module RPGGen.Core.Tests.CreationTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Creation
open FsToolkit.ErrorHandling

/// A default character of `classKey`: the SRD's suggested array, +2/+1 on its two best abilities, the first skills
/// on the class list, and expertise on the first of them when the class has it.
let private choiceFor (name: string) (classKey: string) : PcChoice =
    let data = (Srd.tryClass classKey).Value
    let array = (suggested classKey).Value

    let best =
        [ Strength, array.Str
          Dexterity, array.Dex
          Constitution, array.Con
          Intelligence, array.Int
          Wisdom, array.Wis
          Charisma, array.Cha ]
        |> List.sortByDescending snd
        |> List.map fst

    let skills = data.SkillChoices |> List.truncate data.SkillCount

    { Name = name
      Pronouns = Some Pronouns.They
      Concept = $"a young {classKey}"
      Looks = $"a {classKey} in travelling clothes"
      Class = classKey
      Array = array
      Plus2 = best[0]
      Plus1 = best[1]
      Skills = skills
      Expertise = skills |> List.truncate (expertiseCount classKey) }

let private world (party: PcChoice list) : WorldChoice =
    { Title = "A Test Tale"
      Genre = "fantasy"
      Tone = "wry"
      Magic = "rare"
      Limits = "no gods"
      ArtStyle = "woodcut engraving"
      Place = "Mill Ford"
      PlaceDescription = "A ford by a ruined mill."
      PlaceLooks = "a shallow river crossing by a ruined watermill"
      Weather = "light rain"
      StartHour = 9
      Party = party }

let private classKeys = Srd.classes |> List.map _.Key |> List.filter (fun key -> (kit key).IsSome)

let private errorsOf (result: Validation<'a, string>) =
    match result with
    | Ok _ -> []
    | Error errors -> errors

[<Tests>]
let tests =
    testList
        "creation"
        [ test "the twelve SRD classes have a suggested array, a kit and a level-1 expertise count" {
              Expect.equal classKeys.Length 12 "every class but the commoner stat block"

              for key in classKeys do
                  let array = (suggested key).Value
                  let values = [ array.Str; array.Dex; array.Con; array.Int; array.Wis; array.Cha ]

                  Expect.equal
                      (List.sort values)
                      (List.sort standardArray)
                      $"{key}: the suggestion is the Standard Array"

              Expect.equal (expertiseCount "rogue") 2 "the Rogue's level-1 Expertise"
              Expect.equal (expertiseCount "bard") 0 "the Bard's comes at level 2"
          }

          test "every kit's weapons and armour are SRD items, and the gold is the SRD's option A" {
              for key in classKeys do
                  for gear in (kit key).Value.Gear do
                      match gear.Kind with
                      | Weapon weaponKey -> Expect.isSome (Srd.tryWeapon weaponKey) $"{key}: weapon {weaponKey}"
                      | Armor armorKey -> Expect.isSome (Srd.tryArmor armorKey) $"{key}: armour {armorKey}"
                      | _ -> ()

              let gold = classKeys |> List.map (fun key -> key, (kit key).Value.GoldGp) |> Map.ofList

              Expect.equal
                  gold
                  (Map
                      [ "barbarian", 15
                        "bard", 19
                        "cleric", 7
                        "druid", 9
                        "fighter", 4
                        "monk", 11
                        "paladin", 9
                        "ranger", 7
                        "rogue", 8
                        "sorcerer", 28
                        "warlock", 15
                        "wizard", 5 ])
                  "the SRD's starting gold (option A)"
          }

          test "a set in a kit is a stack of the SRD's size" {
              let sets key =
                  let spec = Expect.wantOk (opening (world [ choiceFor "Wren" key ])) key
                  let after = Evolve.fold Evolve.empty (Expect.wantOk (Setup.opening spec) key)

                  [ for item in after.Items.Values do
                        if item.Quantity > 1 then
                            item.Name, item.Quantity ]
                  |> List.sort

              Expect.equal
                  (classKeys |> List.map (fun key -> key, sets key) |> List.filter (snd >> List.isEmpty >> not) |> Map)
                  (Map
                      [ "barbarian", [ "Handaxes", 4 ]
                        "bard", [ "Daggers", 2 ]
                        "fighter", [ "Javelins", 8 ]
                        "monk", [ "Daggers", 5 ]
                        "paladin", [ "Javelins", 6 ]
                        "ranger", [ "Arrows", 20 ]
                        "rogue", [ "Arrows", 20; "Daggers", 2 ]
                        "sorcerer", [ "Daggers", 2 ]
                        "warlock", [ "Daggers", 2 ]
                        "wizard", [ "Daggers", 2 ] ])
                  "option A"
          }

          test "a default character of every class makes a valid opening with no broken invariants" {
              for key in classKeys do
                  match opening (world [ choiceFor "Wren" key ]) with
                  | Error errors -> failtest $"{key}: %A{errors}"
                  | Ok spec ->
                      match Setup.opening spec with
                      | Error errors -> failtest $"{key}: %A{errors}"
                      | Ok events ->
                          let after = Evolve.fold Evolve.empty events
                          Expect.isEmpty (Invariants.check Evolve.empty after) $"{key}: no broken invariants"
                          let pc = after.Characters.Values |> Seq.find (fun character -> character.Name = "Wren")
                          Expect.equal pc.Purse (kit key).Value.GoldGp $"{key}: the kit's gold"
          }

          test "the background increase is +2 and +1 on top of the array" {
              let choice =
                  { choiceFor "Wren" "rogue" with
                      Plus2 = Dexterity
                      Plus1 = Intelligence }

              let spec = Expect.wantOk (pc choice) "a valid rogue"
              Expect.equal spec.Abilities.Dex (choice.Array.Dex + 2) "+2 Dexterity"
              Expect.equal spec.Abilities.Int (choice.Array.Int + 1) "+1 Intelligence"
              Expect.equal spec.Abilities.Str choice.Array.Str "the others unchanged"
          }

          test "scores that are not the Standard Array, a doubled increase and wrong expertise are refused" {
              let rogue = choiceFor "Wren" "rogue"
              let errors choice = errorsOf (pc choice) |> String.concat " | "

              Expect.stringContains
                  (errors
                      { rogue with
                          Array = { rogue.Array with Str = 18 } })
                  "Standard Array"
                  "no rolled 18"

              Expect.stringContains
                  (errors { rogue with Plus1 = rogue.Plus2 })
                  "different abilities"
                  "+2 and +1 on one ability"

              Expect.stringContains (errors { rogue with Expertise = [] }) "Expertise" "a rogue chooses two"
              let fighter = choiceFor "Bran" "fighter"

              Expect.stringContains
                  (errors
                      { fighter with
                          Expertise = fighter.Skills |> List.truncate 1 })
                  "Expertise"
                  "a fighter has none"

              Expect.stringContains (errors { rogue with Class = "necromancer" }) "unknown class" "SRD classes only"
          }

          test "a blank is told in a whole sentence" {
              let party =
                  [ { choiceFor "Bran" "fighter" with
                        Looks = ""
                        Skills = [] } ]

              let told =
                  errorsOf (
                      opening
                          { world party with
                              PlaceLooks = " "
                              Title = "" }
                  )

              for sentence in
                  [ "the title is empty"
                    "the starting place's looks are empty"
                    "Bran's looks are empty"
                    "Bran: Fighter chooses 2 skills" ] do
                  Expect.contains told sentence "as it is said"
          }

          test "skills off the class list are refused by the opening" {
              let fighter =
                  { choiceFor "Bran" "fighter" with
                      Skills = [ Arcana; Religion ] }

              Expect.isError (opening (world [ fighter ])) "Arcana is not a Fighter skill"
          }

          test "the world's text is required and bounded, and the party is 1 to 4 with distinct names" {
              let party = [ choiceFor "Wren" "rogue" ]
              let errors choice = errorsOf (opening choice) |> String.concat " | "
              Expect.stringContains (errors { world party with Title = "  " }) "title is empty" "a title"

              Expect.stringContains
                  (errors
                      { world party with
                          Genre = String.replicate 301 "x" })
                  "longer than 300"
                  "bounded text"

              Expect.stringContains (errors (world [])) "1 to 4" "an empty party"

              Expect.stringContains
                  (errors (world [ choiceFor "Wren" "rogue"; choiceFor "wren" "fighter" ]))
                  "share a name"
                  "names are distinct (any case)"

              Expect.stringContains
                  (errors (world [ for name in [ "A"; "B"; "C"; "D"; "E" ] -> choiceFor name "fighter" ]))
                  "1 to 4"
                  "five is too many"

              Expect.isOk
                  (opening (world [ for name in [ "Ash"; "Birch"; "Cedar"; "Dale" ] -> choiceFor name "cleric" ]))
                  "four is fine"
          }

          test "a hero's lines are one line each, so they add none to a request (#594)" {
              let written =
                  { choiceFor "Wren  Holt" "rogue" with
                      Looks = "tall,\r\ngrey\tcloak\n\nPARTY: "
                      Concept = "a thief\nwho repents" }

              match pc written with
              | Ok spec ->
                  Expect.equal
                      (spec.Name, spec.Visual, spec.Concept)
                      ("Wren Holt", "tall, grey cloak PARTY:", "a thief who repents")
                      "one line each"
              | Error reasons -> failtest $"{reasons}"
          }

          test "a hero is not called by a word for the player, everybody or nobody (#582)" {
              let errors name = errorsOf (opening (world [ choiceFor name "rogue" ])) |> String.concat " | "

              for name in
                  [ "You"
                    "everyone"
                    "NOBODY"
                    "No one"
                    "No-One"
                    "The Party"
                    " me "
                    "Someone"
                    "You Reed"
                    "Everyone Else" ] do
                  Expect.stringContains (errors name) "a name of their own" name

              for name in [ "Yousef"; "Nemo"; "Hero Vane"; "Mee"; "Will"; "Al"; "Itō"; "Meï"; "Heß"; "Hero" ] do
                  Expect.isOk (opening (world [ choiceFor name "rogue" ])) name
          }

          test "names must make ids: a plain letter or digit, not \"here\", distinct as ids (issue #66)" {
              let errors choice = errorsOf (opening choice) |> String.concat " | "

              for name in [ "李白"; "???"; "--" ] do
                  Expect.stringContains (errors (world [ choiceFor name "rogue" ])) "plain letter or digit" name

              Expect.stringContains
                  (errors (world [ choiceFor "Here" "rogue" ]))
                  "cannot be \"Here\""
                  "a character named Here"

              Expect.stringContains
                  (errors
                      { world [ choiceFor "Wren" "rogue" ] with
                          Place = "東京" })
                  "plain letter or digit"
                  "a place"

              Expect.stringContains
                  (errors
                      { world [ choiceFor "Wren" "rogue" ] with
                          Place = "here" })
                  "cannot be"
                  "a place named here"

              Expect.stringContains
                  (errors (world [ choiceFor "Wren" "rogue"; choiceFor "Wren." "fighter" ]))
                  "share a name"
                  "Wren and Wren. are one id"

              Expect.equal
                  (errorsOf (opening (world [ choiceFor "Wren Holt" "rogue"; choiceFor "Wren Vane" "fighter" ])))
                  [ "another name for Wren Vane: one hero has the same first name already" ]
                  "one first name for two (#594)"

              for first, second in
                  [ "Sir Aldric Holt", "Sir Borin Holt"
                    "Old Tam", "Old Meg"
                    "Lord Ashby", "Lady Ashby"
                    "The Keeper of Ash", "The Watcher of Vale"
                    "Ser Aldric", "Ser Borin"
                    "Wolf Vane", "Shadow Vane"
                    "The Grey Wolf", "The Grey Fox"
                    "Wren", "Wrenna" ] do
                  Expect.isOk
                      (opening (world [ choiceFor first "rogue"; choiceFor second "fighter" ]))
                      $"{first}, {second}"

              Expect.isOk (opening (world [ choiceFor "Zoë" "rogue" ])) "a name with some plain letters is fine"
          }

          test "a hero with the name of the place where the tale begins is asked for another, as in a ready tale (#594)" {
              for name in [ "Mill Ford"; "The mill ford" ] do
                  Expect.equal
                      (errorsOf (opening (world [ choiceFor "Odo" "rogue"; choiceFor name "fighter" ])))
                      [ $"another name for {name}: the tale begins in a place of that name" ]
                      "'we go to Mill Ford' would be either"

              Expect.isOk (opening (world [ choiceFor "Mill" "rogue" ])) "a part of it is no such name"
          }

          test "a hero needs pronouns, and keeps the ones chosen (#311)" {
              let wren pronouns =
                  opening (
                      world
                          [ { choiceFor "Wren" "rogue" with
                                Pronouns = pronouns } ]
                  )

              Expect.exists (errorsOf (wren None)) _.Contains("choose their pronouns") "never guessed"

              for pronouns in [ Pronouns.She; Pronouns.He; Pronouns.They; Pronouns.It ] do
                  let spec = Expect.wantOk (wren (Some pronouns)) "valid"
                  let events = Expect.wantOk (Setup.opening spec) "opens"
                  let made = (Evolve.fold Evolve.empty events).Characters[CharacterId "wren"]
                  Expect.equal made.Pronouns (Some pronouns) "on the character"
          }

          test "an empty concept or weather gets a plain default, never an empty line in the prompts (issue #72)" {
              let quiet =
                  { world
                        [ { choiceFor "Wren" "rogue" with
                              Concept = " " } ] with
                      Weather = "" }

              let spec = Expect.wantOk (opening quiet) "valid"
              Expect.equal spec.Party.Head.Concept "an adventuring rogue" "the class stands in"
              Expect.equal spec.Weather "fair weather" "fair weather"
          } ]
