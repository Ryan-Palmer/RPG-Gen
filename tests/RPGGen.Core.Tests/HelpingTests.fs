/// #440: an act two heroes share is rolled once, by the better one, with Advantage (docs/design/one-roll.md).
module RPGGen.Core.Tests.HelpingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private act actor intent kind =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private check skill dc advantage = Check("to find out", SkillCheck skill, dc, advantage, None)

/// Both heroes make this check, each in these words.
let private both miraSays bramSays kind = [ act mira miraSays kind; act bram bramSays kind ]

let private ask = check Persuasion Easy Normal

let private asking =
    both "Mira asks Old Tam about the missing bell." "Bram asks Old Tam about the missing bell." ask

let private stays name actions =
    testCase name
    <| fun () -> Expect.equal (Helping.joined world actions) actions "both roll, as planned"

let private changed (id: CharacterId) change =
    { world with
        Characters = world.Characters.Add(id, change world.Characters[id]) }

[<Tests>]
let tests =
    testList
        "one roll for a shared act (#440)"
        [ testCase "the better hero rolls with Advantage and the other helps"
          <| fun () ->
              Expect.equal
                  (Helping.joined world asking)
                  [ { asking[0] with
                        Kind = check Persuasion Easy Advantage }
                    { asking[1] with Kind = Help mira } ]
                  "Mira has the better Charisma"

          testCase "the better hero rolls wherever they stand in the plan"
          <| fun () ->
              Expect.equal
                  (Helping.joined world (List.rev asking) |> List.map _.Kind)
                  [ Help mira; check Persuasion Easy Advantage ]
                  "Bram, first in the plan, helps"

          testCase "help and a Disadvantage cancel"
          <| fun () ->
              let hard = both "asks Tam about the bell" "asks Tam about the bell" (check Persuasion Easy Disadvantage)
              Expect.equal (Helping.joined world hard).Head.Kind (check Persuasion Easy Normal) "a plain roll"

          testCase "two shared acts on one line are two rolls"
          <| fun () ->
              let search = both "searches the wet sand" "searches the wet sand" (check Investigation Easy Normal)

              let helps =
                  Helping.joined world [ asking[0]; search[0]; asking[1]; search[1] ] |> List.filter _.Kind.IsHelp

              Expect.equal (helps |> List.map _.Actor) [ bram; bram ] "each act has one roll and one helper"

          testCase "the one roll is the only one, and the helper's line says so"
          <| fun () ->
              let outcome = Mechanics.run (Rng.fixedRolls [ 4; 15 ]) world (Helping.joined world asking)

              match outcome.Rolls with
              | [ Checked(who, _, _, roll, true); Helped(helper, whom) ] ->
                  Expect.equal (who, helper, whom) (mira, bram, mira) "Mira rolls, Bram helps"
                  Expect.equal roll.Kept 15 "the higher die"
              | other -> failtest $"{other}"

          testCase "one says more, but nothing else"
          <| fun () ->
              let more = both "Mira offers a coin to Old Tam" "Bram tries to offer Old Tam a coin for his trouble" ask

              Expect.equal (Helping.joined world more |> List.map _.Kind |> List.last) (Help mira) "one act"

          stays "other people are other acts" (both "asks Old Tam about the bell" "asks Marta about the bell" ask)

          stays
              "other things are other acts"
              (both "searches the wet crates" "searches the wet barrels" (check Investigation Easy Normal))

          stays "one word is too little to go by" (both "looks" "looks" (check Perception Easy Normal))

          for skill in [ Stealth; Athletics; Acrobatics ] do
              stays
                  $"{skill} is a roll each"
                  (both "goes along the slick ledge" "goes along the slick ledge" (check skill Medium Normal))

          stays
              "another DC is another task"
              [ asking[0]
                { asking[1] with
                    Kind = check Persuasion Medium Normal } ]

          stays
              "another skill is another way"
              [ asking[0]
                { asking[1] with
                    Kind = check Intimidation Easy Normal } ]

          stays
              "a saving throw is a roll each"
              (both
                  "resists the foul smoke"
                  "resists the foul smoke"
                  (Check("", SavingThrow Constitution, Easy, Normal, None)))

          stays "one hero's two tries are theirs" [ asking[0]; asking[0] ]

          testCase "nobody helps from the floor"
          <| fun () ->
              let down = changed bram (fun hero -> { hero with Life = Down })
              Expect.equal (Helping.joined down asking) asking "as planned"

          testCase "two who tend the dying both roll"
          <| fun () ->
              let third =
                  { world.Characters[bram] with
                      Id = CharacterId "wren"
                      Name = "Wren"
                      Life = Down }

              let dying =
                  { world with
                      Characters = world.Characters.Add(third.Id, third)
                      Party = world.Party @ [ third.Id ] }

              let tending = both "binds Wren's wounds" "binds Wren's wounds" (check Medicine Easy Normal)
              Expect.isNonEmpty (Harm.dyingNear dying dying.Characters[mira]) "Wren is dying"
              Expect.equal (Helping.joined dying tending) tending "two chances to save a life" ]
