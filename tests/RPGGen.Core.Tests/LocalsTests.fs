/// The people of the library whose home a land is (#640). All the names are made up.
module RPGGen.Core.Tests.LocalsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.CharacterLibrary
open RPGGen.Core.Tests.Fixture

let private place name safe : Setup.KnownPlace =
    { Name = name
      Safe = safe
      Hub = false
      Kind = PlaceKind.Building }

let private land: Setup.KnownLand =
    { Name = "The Vale"
      World = "Tamsin's world"
      Places =
        [ place "The Mill" true
          place "Old Mill Yard" true
          place "The Warren" false
          place "Élan House" true
          place "The Market" true
          place "Ash" true ]
      Residents = []
      Cards = [] }

let private local (name: string) (home: string) : LibraryCharacter =
    { Hero =
        { Name = name
          Pronouns = Some Pronouns.She
          Concept = "a ferrywoman who lost her boat"
          Looks = "a broad woman in an oilskin coat"
          Class = "rogue"
          Array = (Creation.suggested "rogue").Value
          Plus2 = Dexterity
          Plus1 = Charisma
          Skills = [ Stealth; Perception; Acrobatics; Investigation ]
          Expertise = [ Stealth; Perception ] }
      Talk = Some "slowly"
      Voice = None
      Meet = Some true
      Portrait = None
      From =
        Some
            { Home = home
              Work = None
              Died = None } }

let private at (home: string) = Locals.fitting land (Some 100) [ local "Orla Quill" home ] |> List.map snd

let private died (year: int option) (death: int) =
    let one = local "Orla Quill" "The Vale"

    let one =
        { one with
            From = one.From |> Option.map (fun from -> { from with Died = Some death }) }

    (Locals.fitting land year [ one ]).Length

let private names (cards: GivenPerson list) = cards |> List.map _.Name

let private resident name trade place : Resident =
    { Name = name
      People = None
      Pronouns = Some Pronouns.She
      Trade = trade
      At = place
      Land = "The Vale" }

let private here = world.Locations[world.PartyLocation].Name

let private living residents = Evolve.fold world [ ResidentsKnown residents; PlaceJudged(world.PartyLocation, true) ]

let private near page said residents = Residents.near page said (living residents) |> List.map _.Name

let private crowd =
    [ for number in 1..14 -> resident $"Person{number}" "carter" (Some "The Far Mill") ]
    @ [ resident "Rowan Pell" "blacksmith" (Some "The Far Mill")
        resident "Ilse Marrow" "baker" (Some here) ]

let private opening: Setup.OpeningSpec =
    { Bible = world.Bible
      StartName = "The Mill"
      StartDescription = "A mill."
      StartVisual = "a mill"
      Nearby = []
      Party =
        [ { Name = "Bram"
            Pronouns = Some Pronouns.He
            Concept = "a guard"
            Visual = "a tall man"
            Description = "a tall man"
            Class = "fighter"
            Abilities = (Creation.suggested "fighter").Value
            Skills = [ Athletics; Perception ]
            Expertise = []
            Gear = []
            GoldGp = 0 } ]
      Weather = "rain"
      StartMinutes = 600
      Brief = None
      Given = []
      Land = Some land }

let private town =
    [ local "Orla Quill" "The Vale"
      local "Sefa Brand" "The Mill, The Vale"
      local "Neve Thorne" "The Vale"
      local "Petra Lune" "The Mill"
      local "Bram" "The Vale" ]

[<Tests>]
let tests =
    testList
        "people of a land from the library (#640)"
        [ test "a home names a safe place, or the land; a place that is not safe leaves them out" {
              Expect.equal (at "the mill") [ Some "The Mill" ] "the place, with no article"
              Expect.equal (at "Old Mill Yard") [ Some "Old Mill Yard" ] "the longest that matches"
              Expect.equal (at "Somewhere; The Vale") [ None ] "the land at large"
              Expect.equal (at "elan house") [ Some "Élan House" ] "no accents"
              Expect.isEmpty (at "The Warren, The Vale") "not safe"
              Expect.isEmpty (at "The Market") "too plain a name"
              Expect.isEmpty (at "Ash") "too short a name"
              Expect.isEmpty (at "The Valley") "whole words"
              Expect.isEmpty (at "Elsewhere") "no home here"
          }

          test "a land of two names is named by either, and a region file's foe is left out" {
              let two =
                  { land with
                      Name = "Brightwell and the Long Moor" }

              let found home = (Locals.fitting two None [ local "Orla Quill" home ]).Length
              Expect.equal (found "Brightwell", found "Long Moor", found "Moorside") (1, 1, 0) "either"
              let library = [ local "Orla Quill" "The Vale"; local "Neve Thorne" "The Vale" ]
              let kept = Locals.without [ "Orla" ] library
              Expect.equal (kept |> List.map _.Hero.Name) [ "Neve Thorne" ] "the foe is out"
          }

          test "a short word asks for nothing" {
              let pair = [ resident "Bo" "cooper" None; resident "Ada" "keeps a net" None ]
              Expect.equal (near 0 "Is the net dry?" pair) [ "Bo"; "Ada" ] "as listed"
          }

          test "only somebody to meet with a sound file, and one entry for one person" {
              let one = local "Orla Quill" "The Vale"
              let hero = { one with Meet = None }
              let faulty = { one with Hero.Class = "jester" }
              let nowhere = { one with From = None }
              Expect.isEmpty (Locals.fitting land None [ hero; faulty; nowhere ]) "none of them"
              Expect.equal (Locals.fitting land None [ one; local "Orla" "The Mill" ]).Length 1 "one person"
          }

          test "only the known dead are left out" {
              Expect.equal (died (Some 100) 99) 0 "dead before"
              Expect.equal (died (Some 100) 100) 1 "not yet"
              Expect.equal (died None 99) 1 "no year to judge by"
          }

          test "a trade is their work, or their concept cut at a word" {
              let long =
                  { local "Orla Quill" "The Vale" with
                      Hero.Concept = String.replicate 20 "ferries " }

              let worked =
                  { local "Sefa Brand" "The Vale" with
                      From =
                          Some
                              { Home = "The Vale"
                                Work = Some "eel\ncatcher"
                                Died = None } }

              let residents, _ = Locals.join land None [] [] [ long; worked ]
              Expect.isTrue (residents[0].Trade.Length <= 90 && residents[0].Trade.EndsWith "ferries") "whole words"
              Expect.equal residents[1].Trade "eel catcher" "their work"
              Expect.equal residents[1].People None "no people is said"
          }

          test "the file's own row says where and what, and a hero's name is left out" {
              let rows = [ resident "Orla" "miller" (Some "The Warren"); resident "Mabry" "tinker" None ]
              let library = [ local "Orla Quill" "The Mill"; local "Bram" "The Vale"; local "Neve Thorne" "The Vale" ]
              let residents, cards = Locals.join land None [ "Bram" ] rows library

              Expect.equal
                  (residents |> List.map (fun one -> one.Name, one.Trade, one.At))
                  [ "Orla Quill", "miller", Some "The Warren"
                    "Mabry", "tinker", None
                    "Neve Thorne", "a ferrywoman who lost her boat", None ]
                  "one entry each"

              Expect.equal (names cards) [ "Orla Quill"; "Neve Thorne" ] "the library's cards"
          }

          test "a plan gets two at most, the same for the same seed, those at the start place first" {
              let settled = Locals.settle 7UL None town opening
              let again = Locals.settle 7UL None town opening
              Expect.equal settled again "the same"
              Expect.equal (names settled.Given |> List.sort) [ "Petra Lune"; "Sefa Brand" ] "at the start place"
              let cards = settled.Land.Value.Cards
              Expect.equal (names cards |> List.sort) [ "Neve Thorne"; "Orla Quill" ] "the others, and no hero's name"

              let events = Expect.wantOk (Setup.opening settled) "it opens"
              let begun = Evolve.fold Evolve.empty events
              Expect.equal (names begun.Given) (names settled.Given) "given"
              Expect.equal (names begun.KeptPeople) (names cards) "kept"
              Expect.equal begun.Residents.Length 4 "all who may be met"

              let more = { cards.Head with Name = "Wanda Fell" }
              let later = Evolve.fold begun [ PeopleKept [ more; cards.Head ] ]
              Expect.equal (names later.KeptPeople) (names cards @ [ "Wanda Fell" ]) "joined, not replaced"
          }

          test "a name that clashes is passed over, and nobody who fits changes nothing" {
              let found = Locals.fitting land None [ local "Tamsin Reed" "The Mill"; local "Orla Quill" "The Vale" ]
              let chosen = Locals.choose 1UL "The Mill" [ "Tamsin Vale" ] [] found
              Expect.equal (names chosen) [ "Orla Quill" ] "the first name is taken"
              Expect.equal (Locals.settle 1UL None [ local "Orla Quill" "Elsewhere" ] opening) opening "as it was"
          }

          test "a made person looks, talks and is called as their card says" {
              let card = asGiven (local "Orla Quill" "The Vale")
              let made, _ = apply (Evolve.fold world [ PeopleKept [ card ] ]) [ npc "Orla Quill" (Some "commoner") ]
              let orla = made.Characters.Values |> Seq.find (fun one -> one.Name = "Orla Quill")
              Expect.equal orla.Visual "a broad woman in an oilskin coat" "look"
              Expect.equal orla.Concept card.Role "concept"
              Expect.equal orla.Pronouns (Some Pronouns.She) "pronouns"
          }

          test "six at most: whom the words name, then the work they ask for" {
              Expect.equal (near 0 "" crowd).Head "Ilse Marrow" "this place's first"
              Expect.isFalse (near 0 "" crowd |> List.contains "Rowan Pell") "far down the list"

              Expect.equal
                  (near 0 "We look for a blacksmith." crowd |> List.truncate 2)
                  [ "Ilse Marrow"; "Rowan Pell" ]
                  "here, then asked for elsewhere"

              Expect.equal (near 0 "Are there smiths here?" crowd).[1] "Rowan Pell" "a plural, and a kin word"
              Expect.equal (near 0 "To the smithy." crowd).[1] "Rowan Pell" "the shop"
              Expect.equal (near 0 "Where is Pell?" crowd).Head "Rowan Pell" "by name, before all"
          }

          test "other pages offer other people, and six or fewer stay in order" {
              let seen = [ for page in 0..2 -> near page "" crowd ] |> List.concat |> Set.ofList
              Expect.equal seen.Count crowd.Length "everybody within three pages"
              Expect.equal (near 4 "" crowd) (near 4 "" crowd) "the same page, the same people"
              let few = List.truncate 5 crowd @ [ List.last crowd ]
              Expect.equal (near 3 "" few) (near 0 "" few) "no turning"

              Expect.equal
                  (near 0 "" few)
                  [ "Ilse Marrow"; "Person1"; "Person2"; "Person3"; "Person4"; "Person5" ]
                  "order"
          } ]
