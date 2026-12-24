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

          testCase "the better hero rolls wherever they stand in the plan, and the helper comes next"
          <| fun () ->
              let search = act mira "searches the wet sand" (check Investigation Easy Normal)

              Expect.equal
                  (Helping.joined world [ asking[1]; asking[0]; search ])
                  [ { asking[0] with
                        Kind = check Persuasion Easy Advantage }
                    { asking[1] with Kind = Help mira }
                    search ]
                  "Bram's help stands beside the check it helps"

          testCase "the better hero is the one with the better chances today"
          <| fun () ->
              let roller hero change =
                  Helping.joined (changed hero change) asking |> List.find _.Kind.IsCheck |> _.Actor

              Expect.equal (roller mira (fun hero -> { hero with Exhaustion = 3 })) bram "Mira is worn out"

              Expect.equal
                  (roller mira (fun hero ->
                      { hero with
                          Conditions = world.Characters[bram].Conditions.Add(Poisoned, None) }))
                  bram
                  "Mira is poisoned, and Bram's help would only cancel that"

          testCase "the helper has won what the roller won"
          <| fun () ->
              let won dice =
                  let outcome = Mechanics.run (Rng.fixedRolls dice) world (Helping.joined world asking)
                  (Denials.ofPage world outcome.Played).WonBy

              Expect.equal (won [ 4; 15 ]) (Set [ mira; bram ]) "both"
              Expect.isEmpty (won [ 2; 3 ]) "neither"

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
              | [ Checked(who, _, _, roll, true); Helped(helper, whom, true) ] ->
                  Expect.equal (who, helper, whom) (mira, bram, mira) "Mira rolls, Bram helps"
                  Expect.equal roll.Kept 15 "the higher die"
              | other -> failtest $"{other}"

          stays "one says more than the other" (both "asks Old Tam" "asks Old Tam about the bell" ask)

          stays
              "each has a pack of their own"
              (both "searches her pack for a key" "searches his pack for a key" (check Investigation Easy Normal))

          stays
              "a check at Disadvantage"
              (both "asks Tam about the bell" "asks Tam about the bell" (check Persuasion Easy Disadvantage))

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
