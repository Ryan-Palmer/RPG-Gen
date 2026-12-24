/// Everyone's pronouns (#311, docs/design/pronouns.md): what each reader does with them, and with none (an older log).
module RPGGen.Core.Tests.PronounsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId, bramId, tamId, wolfId =
    CharacterId "mira", CharacterId "bram", CharacterId "old-tam", CharacterId "wolf"

/// The fixture world with these pronouns in place of its own.
let private with' (changes: (CharacterId * Pronouns option) list) =
    { world with
        Characters =
            changes
            |> List.fold
                (fun all (id, pronouns) ->
                    all |> Map.change id (Option.map (fun who -> { who with Pronouns = pronouns })))
                world.Characters }

let private older = with' [ miraId, None; bramId, None; tamId, None; wolfId, None ]

let private act who intent =
    { Actor = who
      Intent = intent
      Kind = NoRoll "x" }

[<Tests>]
let tests =
    testList
        "pronouns (#311)"
        [ test "whose thing: a possessive marks a thing as the actor's only when it is their word" {
              let refusedIn world input words = (Objects.check world world.Characters[miraId] input (Some words)).IsSome

              let boat = "Mira haggles with Old Tam to buy his boat."
              Expect.isFalse (refusedIn world boat "his boat") "the ticket's line: the boat is Tam's, not hers"
              Expect.isFalse (Objects.otherOwnerNamed world miraId boat "boat") "so nothing to ask about"
              Expect.isFalse (refusedIn world "Mira opens the chest with its key." "key") "the chest's key"
              Expect.isTrue (refusedIn world "Mira fires her crossbow." "crossbow") "her own"

              let they = with' [ miraId, Some Pronouns.They ]
              Expect.isTrue (refusedIn they "Mira fires their crossbow." "crossbow") "their own"
              Expect.isTrue (refusedIn they "Mira lights the horn they carry." "horn") "they carry"

              Expect.isFalse
                  (refusedIn they "Mira haggles with Old Tam to buy his boat." "his boat")
                  "his is not theirs"

              Expect.isTrue (refusedIn world "Mira fires their crossbow." "crossbow") "the party's own is hers too"

              // A his or her that nobody else could be is still the actor's: no escape from the object check.
              let alone pronouns =
                  { with' [ miraId, pronouns ] with
                      Characters = (with' [ miraId, pronouns ]).Characters |> Map.filter (fun id _ -> id = miraId) }

              let theirs, hers = alone (Some Pronouns.They), alone (Some Pronouns.She)
              Expect.isTrue (refusedIn theirs "Mira opens the gate with her obsidian key." "key") "they, and 'her'"
              Expect.isTrue (refusedIn hers "Mira opens the gate with his obsidian key." "key") "she, and 'his'"
              Expect.isTrue (refusedIn hers "Mira sounds the horn he carries." "horn") "'he carries'"
              Expect.isFalse (refusedIn hers "Mira opens the chest with its key." "key") "its is still the chest's"

              let away =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.map (fun id who ->
                              if id = miraId then
                                  who
                              else
                                  { who with
                                      Location = LocationId "elsewhere" }) }

              Expect.isTrue (refusedIn away "Mira opens the gate with his obsidian key." "key") "no he is here"

              Expect.isFalse
                  (refusedIn away "Mira looks for Old Tam's boat and his lantern." "lantern")
                  "but he is named"

              Expect.isTrue (refusedIn older boat "his boat") "an older log: every word may be hers, as before"
              Expect.isTrue (Objects.otherOwnerNamed older miraId boat "boat") "and the owner question is asked"
          }

          test "the owner question is asked where one word fits both" {
              let borrows = "Mira asks Tam to lend her their boat hook."
              let theyTam = with' [ tamId, Some Pronouns.They ]
              Expect.isTrue (Objects.otherOwnerNamed theyTam miraId borrows "boat hook") "their: Tam's or the party's"
              let hers = with' [ tamId, Some Pronouns.She ]

              Expect.isTrue
                  (Objects.otherOwnerNamed hers miraId "Mira asks Tam about her boat." "boat")
                  "two who are she"

              Expect.isFalse (Objects.otherOwnerNamed world miraId "Mira asks Tam about her boat." "boat") "only Mira"
          }

          test "whose order: a pronoun keeps the order of the unnamed member it fits" {
              let ids world input =
                  Mechanics.dropUnasked world input [ act bramId "Bram swings"; act miraId "Mira shoots" ]
                  |> List.map _.Actor

              let shoots = "Bram swings at the wolf and she shoots it."
              Expect.equal (ids world shoots) [ bramId; miraId ] "the ticket's line"
              Expect.equal (ids world "Bram swings at the wolf and he shoots it.") [ bramId ] "he is Bram"
              Expect.equal (ids world "Bram swings at the wolf.") [ bramId ] "nobody else asked"

              Expect.equal
                  (ids (with' [ miraId, Some Pronouns.It ]) "Bram kicks the door and it falls.")
                  [ bramId ]
                  "it is the door, whoever is it"

              Expect.equal
                  (ids world "Bram says \"she shoots it\" and swings.")
                  [ bramId ]
                  "a quoted word is not the player's"

              Expect.equal
                  (ids (with' [ bramId, Some Pronouns.She ]) shoots)
                  [ bramId ]
                  "two who are she: the word may be Bram's, so nothing is added"

              Expect.equal
                  (ids (with' [ miraId, Some Pronouns.They ]) "Bram swings at the wolf and they shoot it.")
                  [ bramId; miraId ]
                  "they is Mira"

              for talkedAbout in
                  [ "Bram asks the ferryman whether she is coming."
                    "Bram threatens the guard unless she steps aside." ] do
                  Expect.equal (ids world talkedAbout) [ bramId ] talkedAbout

              Expect.equal
                  (ids (with' [ wolfId, None ]) shoots)
                  [ bramId ]
                  "the wolf's are not known, so she may be the wolf: nothing is added"

              Expect.equal (ids older shoots) [ bramId ] "an older log: only names count, as before"
          }

          test "they speaks for the group, a named hero who is they or not: no hero's order is lost" {
              let ids world input =
                  Mechanics.dropUnasked world input [ act bramId "Bram climbs"; act miraId "Mira climbs" ]
                  |> List.map _.Actor

              let climbs = "Bram climbs until they reach the ledge."

              for party in [ with' [ bramId, Some Pronouns.They ]; world; older ] do
                  Expect.equal (ids party climbs) [ bramId; miraId ] "Mira's order is kept"
          }

          test "whoever is made keeps the pronouns they are made with, and the arc's win" {
              let made world =
                  let after, _ = apply world [ npcAs (Some Pronouns.They) "Oriel" None ]
                  after.Characters[CharacterId "oriel"].Pronouns

              Expect.equal (made world) (Some Pronouns.They) "as the Resolver chose"

              let arcCasting pronouns =
                  let arc = PropertyTests.world.Arc.Value
                  let person = arc.Cast |> List.find _.Kind.IsCastPerson

                  { world with
                      Arc =
                          Some
                              { arc with
                                  Cast =
                                      [ { person with
                                            Name = "Oriel"
                                            Bound = None
                                            Pronouns = pronouns } ] } }

              Expect.equal (made (arcCasting (Some Pronouns.She))) (Some Pronouns.She) "as the arc cast her"
              Expect.equal (made (arcCasting None)) (Some Pronouns.They) "an older arc says nothing"
          }

          test "a hand of pronouns is nine people, always the same mix, in an order of its own (#323)" {
              let hands = [ for seed in 1UL .. 200UL -> Pronouns.deal (Rng.seeded seed) ]

              for hand in hands do
                  Expect.equal
                      (hand |> List.countBy id |> Map.ofList)
                      (Map [ Pronouns.She, 4; Pronouns.He, 4; Pronouns.They, 1 ])
                      "4 she, 4 he, 1 they"

              Expect.equal (Pronouns.deal (Rng.seeded 7UL)) hands[6] "the same seed deals the same hand"

              let first pronouns = hands |> List.filter (fun hand -> hand.Head = pronouns) |> List.length
              Expect.isGreaterThan (min (first Pronouns.She) (first Pronouns.He)) 60 "she and he are first alike"
              Expect.isGreaterThan (first Pronouns.They) 8 "and they now and then"
          } ]
