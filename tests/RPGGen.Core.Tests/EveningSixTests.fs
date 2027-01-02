/// The small finds of evening six (docs/design/evening6-small.md).
module RPGGen.Core.Tests.EveningSixTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = world.Characters[CharacterId "mira"]
let private bram = world.Characters[CharacterId "bram"]

/// Nobody is here but the party.
let private alone =
    { world with
        Characters = world.Characters |> Map.filter (fun id _ -> List.contains id world.Party) }

/// The world with one more thing in Bram's hands.
let private with' name =
    let pack =
        { Id = ItemId "packed"
          Name = name
          Kind = Gear
          Quantity = 1
          Holder = HeldBy bram.Id
          Description = ""
          Tags = Set.empty }

    { world with
        Items = world.Items.Add(pack.Id, pack) }

let private refusals input acts =
    let actions =
        acts
        |> List.map (fun (who, intent) ->
            { Actor = who
              Intent = intent
              Kind = Impossible(AttackChoice.nobodyReason intent) })

    actions
    |> List.map (fun action -> Refused(action.Actor, AttackChoice.nobodyReason action.Intent))
    |> Refusals.told alone input actions
    |> List.map (function
        | Refused(who, _) -> who
        | roll -> failtestf "not a refusal: %A" roll)

[<Tests>]
let tests =
    testList
        "the small finds of evening six"
        [ test "a pack holds what the rules put in it" {
              let lacks world (thing: string) =
                  Objects.check world bram $"Bram ties his {thing} to the rail." (Some $"his {thing}")

              Expect.isSome (lacks world "crowbar") "none without a pack"
              Expect.isNone (lacks (with' "Burglar's Pack") "crowbar") "in a Burglar's Pack"
              Expect.isNone (lacks (with' "Burglar’s Pack") "hooded lantern") "with a curly apostrophe"
              Expect.isNone (lacks (with' "Burglar's Pack") "light") "a lantern is a light"
              Expect.isSome (lacks (with' "Priest's Pack") "crowbar") "none in a Priest's Pack"
              Expect.isSome (lacks (with' "Fur Pack") "crowbar") "an ordinary pack is as it was"
              Expect.isNone (lacks (with' "Explorer's Pack") "torch") "one of the torches"
              Expect.isSome (lacks (with' "Burglar's Pack") "silver ring") "a bearing is no ring"
              Expect.isSome (lacks (with' "Priest's Pack") "holy avenger") "nor holy water a sword"
              Expect.isSome (lacks (with' "Burglar's Pack") "enchanted crowbar") "nor anything more than ordinary"

              match Commands.parse (with' "Burglar's Pack") bram.Id "/use crowbar" with
              | Ok [ used ] -> Expect.equal used.Intent "Bram uses the crowbar from the Burglar's Pack" "a command"
              | other -> failtestf "%A" other
          }

          test "every pack that a class begins with has contents" {
              for data in Srd.classes do
                  for gear in Creation.kit data.Key |> Option.map _.Gear |> Option.defaultValue [] do
                      if gear.Name.EndsWith "Pack" then
                          Expect.isNonEmpty (Srd.packContents gear.Name) gear.Name
          }

          test "an act that hangs on an if, with nobody there, is no act" {
              let guards =
                  "Mira whispers back what she sees. If there are guards, we attack together: Mira throws her dagger, Bram goes for the biggest one."

              Expect.isEmpty
                  (refusals
                      guards
                      [ bram.Id, "strike the largest guard with a longsword"; mira.Id, "throw a dagger at the guards" ])
                  "both"

              Expect.isEmpty
                  (refusals
                      "Bram lifts the lantern: what is it? If it attacks, he cuts it down with his longsword."
                      [ bram.Id, "Bram swings his longsword to strike the creature" ])
                  "he"

          }

          test "an act outside the if keeps its reason" {
              Expect.equal
                  (refusals
                      "Bram strikes the guard with his longsword. If there are more, Mira throws her dagger."
                      [ bram.Id, "Bram strikes the guard with his longsword"; mira.Id, "Mira throws her dagger" ])
                  [ bram.Id ]
                  "Bram's blow was ordered, Mira's hangs"

              Expect.equal
                  (refusals "Bram strikes the guard as if he had never slept." [ bram.Id, "Bram strikes the guard" ])
                  [ bram.Id ]
                  "as if"

              for line in
                  [ "Bram strikes with his longsword, if anybody comes."
                    "Bram strikes the ogre with his longsword, and if it falls Mira throws her dagger"
                    "If he will not talk, Bram strikes him with his longsword." ] do
                  Expect.equal (refusals line [ bram.Id, "Bram strikes with his longsword" ]) [ bram.Id ] line
          }

          test "with somebody there the reason stays: the if may have come true" {
              let act = "Bram strikes the guard with his longsword"
              let reason = AttackChoice.nobodyReason act
              let line = "If there are guards, Bram strikes one with his longsword."
              let told world = Refusals.told world line [] [ Refused(bram.Id, reason) ]
              Expect.isEmpty (told alone) "nobody"
              Expect.isNonEmpty (told world) "somebody"
          }

          test "the dead whom the Interpreter had act have no ✕, and a dead hero keeps theirs" {
              let brute = CharacterId "brute"
              let dead = Refused(brute, "The Brute is dead")

              let order =
                  { Actor = brute
                    Intent = "The party finds the way out."
                    Kind = Impossible Commands.onlyTheParty }

              Expect.isEmpty (Refusals.told alone "We go back up." [ order ] [ dead ]) "not the player's act"

              let heroes = Refused(bram.Id, "Bram is dead")

              Expect.equal
                  (Refusals.told alone "We go back up." [ order ] [ heroes; dead ])
                  [ heroes ]
                  "the hero's stays"
          }

          test "the same of one who is named and not here" {
              let act intent =
                  { Actor = bram.Id
                    Intent = intent
                    Kind = NoRoll "" }

              let told input actions =
                  Refusals.told alone input actions [ Refused(bram.Id, "the opponent is not here") ]

              let trips = act "Bram trips the nearest robber"
              Expect.isEmpty (told "Bram waits. If they run, Bram trips the nearest one." [ trips ]) "hangs"
              Expect.isNonEmpty (told "Bram trips the nearest one." [ trips ]) "ordered"
              Expect.isNonEmpty (told "If they run, Bram trips the nearest one." [ trips; act "waits" ]) "which act?"
          } ]
