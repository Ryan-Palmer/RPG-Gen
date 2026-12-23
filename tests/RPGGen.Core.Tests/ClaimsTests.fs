/// Why an act was refused, in plain words, and the things a line says a hero has (#382, #392).
module RPGGen.Core.Tests.ClaimsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bramId = CharacterId "bram"
let private miraId = CharacterId "mira"
let private wolfId = CharacterId "wolf"
let private bram = world.Characters[bramId]

let private claim actor words : Claims.Claim = { Actor = actor; Words = words }

let private asked input claims = Claims.doubtful world input [] claims

/// A Dagger held by `holder`, with these tags on whoever holds it.
let private withDagger (holder: Holder) (hidden: CharacterId option) =
    let dagger =
        { (world.Items.Values |> Seq.head) with
            Id = ItemId "dagger-x"
            Name = "Dagger"
            Holder = holder
            Tags = Set.empty }

    { world with
        Items = world.Items.Add(dagger.Id, dagger)
        Characters =
            world.Characters
            |> Map.map (fun id character ->
                if Some id = hidden then
                    { character with
                        Tags = character.Tags.Add "hidden" }
                else
                    character) }

let private factIn world = Claims.fact (PlayersView.seen [] "" world) (claim bramId "his dagger")

[<Tests>]
let refusals =
    testList
        "refusals in plain words (#382)"
        [ test "a blow at nobody near is no failure, however the rules say it" {
              for reason in
                  [ AttackChoice.nobodyReason "Bram strikes the shadow"
                    "there is no such foe here (Old Tam is not hostile)"
                    "the opponent is not here"
                    "no such target"
                    "Bram has no one here to attack"
                    "no Eldritch Blast is cast: there is no such foe here (Old Tam is not hostile)" ] do
                  Expect.equal (Refusals.why bram reason) Refusals.NobodyNear reason
          }

          test "the rules' shorthand becomes a cause a story can tell" {
              let because reason said = Expect.equal (Refusals.why bram reason) (Refusals.Because said) reason

              because "no Second Wind is used: Bram has none left" "Bram has no Second Wind left until they have rested"

              because
                  "no Bless is cast: Bram has no level 1 spell slot left"
                  "Bram has no strength left to cast Bless until they have rested"

              because "Bram cannot cast Fireball yet (a level 3 spell)" "Fireball is still beyond Bram's skill"
              because "Bram has no dagger" "Bram has no dagger"
              because "The dead stay dead." "The dead stay dead"
              because "Bram has no Rage" "Bram has no Rage"
          }

          test "a refusal about somebody says nothing of what the hero carries" {
              for reason in
                  [ "Kaelen is not here"
                    "Wolf is already dead"
                    "Bram will not attack Mira, a companion"
                    "only the party acts on the player's word" ] do
                  Expect.isTrue (Refusals.why bram reason).IsAboutSomeone reason
          } ]

[<Tests>]
let claims =
    testList
        "claims (#392)"
        [ test "the sheet, custom and the body vouch: nothing is asked about a true claim" {
              let vouched input actor words = Expect.isEmpty (asked input [ claim actor words ]) $"{input} [{words}]"

              vouched "Mira draws her sword." miraId "her sword"
              vouched "Mira ties her rope to a rock." miraId "her rope"
              vouched "Bram raises his weapon." bramId "his weapon"
              vouched "Bram wraps his cloak round her." bramId "his cloak"
              vouched "Bram lights it with his flint." bramId "his flint"
              vouched "Bram wipes his brow." bramId "his brow"
              vouched "Bram counts his coins." bramId "his coins"
          }

          test "a hero's own weapon or blade is the one on the sheet" {
              for thing in [ "his own weapon"; "own blade" ] do
                  Expect.isEmpty (asked $"Bram draws {thing}." [ claim bramId thing ]) thing
          }

          test "a thing no sheet has is asked about, whoever holds one, and only when the line says it" {
              let dagger = claim bramId "his dagger"
              Expect.equal (asked "Bram draws his dagger." [ dagger; dagger ]) [ dagger ] "once"
              Expect.isEmpty (asked "Bram looks about." [ dagger ]) "not the line's words"

              let rope = claim bramId "his rope"
              Expect.equal (asked "Bram throws down his rope." [ rope ]) [ rope ] "Mira's rope is not Bram's"
          }

          test "a claim the refusal already gives is not told twice, and nobody outside the party is asked about" {
              let dagger = claim bramId "his dagger"

              Expect.isEmpty
                  (Claims.doubtful world "Bram draws his dagger." [ bramId, "Bram has no dagger" ] [ dagger ])
                  "refused for it"

              Expect.isEmpty (asked "The wolf draws its dagger." [ claim wolfId "its dagger" ]) "not of the party"
          }

          test "only a clear FALSE in both orders counts" {
              let odds no has = Some(Map [ "FALSE", no; "HAS", has; "OTHER", 0.0 ])
              Expect.isTrue (Claims.isFalse [ odds 0.9 0.1; odds 0.85 0.15 ]) "clear"
              Expect.isFalse (Claims.isFalse [ odds 0.9 0.1; odds 0.7 0.3 ]) "one order in doubt"
              Expect.isFalse (Claims.isFalse [ odds 0.9 0.1; None ]) "no answer"
          }

          test "the fact names who has the thing when the players can see them" {
              Expect.equal (factIn world) "Bram has no dagger" "nobody has one"

              Expect.equal
                  (factIn (withDagger (HeldBy miraId) None))
                  "Bram has no dagger; Mira has the Dagger"
                  "in the party"

              Expect.equal
                  (factIn (withDagger (InLocation world.PartyLocation) None))
                  "Bram has no dagger; the Dagger lies here"
                  "on the ground"
          }

          test "a hidden person who has the thing is never named" {
              Expect.stringContains
                  (factIn (withDagger (HeldBy wolfId) None))
                  world.Characters[wolfId].Name
                  "in sight, so named"

              Expect.equal
                  (factIn (withDagger (HeldBy wolfId) (Some wolfId)))
                  "Bram has no dagger"
                  "hidden: the note must not tell the player who has it"

              Expect.equal
                  (Claims.fact
                      (PlayersView.seen [] "" (withDagger (HeldBy wolfId) (Some wolfId)))
                      (claim bramId "his dagger"))
                  "Bram has no dagger"
                  "nor by any other way in"
          }

          test "the story's own words for the thing are found, the hero's look too" {
              let words = Claims.told [] world.Characters[bramId] "his shield"
              Expect.equal words.Length 1 "Bram's look names a shield"
              Expect.isEmpty (Claims.told [] world.Characters[bramId] "his dagger") "nothing names a dagger"
          } ]
