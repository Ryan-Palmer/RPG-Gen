/// The jump check (#129): a jump the words put past the SRD distance for the jumper's Strength is refused (Ryan, 12 Dec).
/// Mira has Strength 8 (long 8 ft, high 2 + 9 = 11 ft), Bram Strength 16 (long 16 ft, high 6 + 9 = 15 ft).
module RPGGen.Core.Tests.JumpsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private check actor : PlannedAction =
    { Actor = actor
      Intent = "jumps"
      Kind = Check("jumping", SkillCheck Athletics, Hard, Normal, None) }

let private refusedIn (current: World) (input: string) (actors: CharacterId list) =
    Jumps.refuseBeyond current input (actors |> List.map check)
    |> List.filter _.Kind.IsImpossible
    |> List.map _.Actor

let private refused input actors = refusedIn world input actors

[<Tests>]
let tests =
    testList
        "the jump check (#129)"
        [ test "the SRD limits from Strength, with a 9 ft reach on a high jump" {
              Expect.equal (Jumps.limit (mira' world) false) 8 "Mira, long"
              Expect.equal (Jumps.limit (mira' world) true) 11 "Mira, high"
              Expect.equal (Jumps.limit (bram' world) false) 16 "Bram, long"
              Expect.equal (Jumps.limit (bram' world) true) 15 "Bram, high"
          }

          test "a high jump past the limit is refused, in figures or in words" {
              Expect.equal (refused "Bram leaps up to the thirty-foot ledge." [ bramId ]) [ bramId ] "words"
              Expect.equal (refused "Bram springs up onto the 25 ft roof." [ bramId ]) [ bramId ] "figures"
              Expect.equal (refused "Mira jumps fifteen feet into the air." [ miraId ]) [ miraId ] "into the air"
          }

          test "a long jump past the limit is refused" {
              Expect.equal (refused "Mira leaps across the twenty-foot chasm." [ miraId ]) [ miraId ] "Mira, 20 ft"
              Expect.equal (refused "Bram vaults a hundred feet over the ditch." [ bramId ]) [ bramId ] "a hundred"
          }

          test "a jump just past the SRD distance is refused: no roll stretches it (Ryan, 12 Dec)" {
              Expect.equal (refused "Bram jumps across the 20 ft gap." [ bramId ]) [ bramId ] "long, 20 ft > 16"
              Expect.equal (refused "Bram leaps up to the twenty-foot branch." [ bramId ]) [ bramId ] "high, 20 ft > 15"
          }

          test "a jump within the SRD distance passes" {
              Expect.isEmpty (refused "Bram jumps across the ten-foot gap." [ bramId ]) "short"
              Expect.isEmpty (refused "Bram jumps the 16 ft gap." [ bramId ]) "long, at the limit"
              Expect.isEmpty (refused "Bram leaps up to the fifteen-foot branch." [ bramId ]) "high, at the limit"
              Expect.isEmpty (refused "Mira jumps across the gap in the stair." [ miraId ]) "no distance"
          }

          test "a drop, a climb or a height to fall from is not a jump's length" {
              Expect.isEmpty (refused "Bram jumps down the forty-foot cliff." [ bramId ]) "down"
              Expect.isEmpty (refused "Mira jumps off the thirty-foot wall." [ miraId ]) "off"
              Expect.isEmpty (refused "Bram leaps into the forty-foot pit." [ bramId ]) "into"
              Expect.isEmpty (refused "Bram climbs the forty-foot cliff." [ bramId ]) "a climb"

              Expect.isEmpty
                  (refused "Mira takes a running leap to the next roof, twenty feet above the street." [ miraId ])
                  "above the street"
          }

          test "a figure outside the jump's clause, a drop from somewhere or a distance away is not the jump" {
              Expect.isEmpty (refused "Mira jumps from the thirty-foot wall." [ miraId ]) "from"

              Expect.isEmpty
                  (refused "Bram jumps up, grabs the rope and climbs the forty-foot cliff." [ bramId ])
                  "the climb's figure"

              Expect.isEmpty
                  (refused "Mira leaps to her feet and shoots the wolf sixty feet away." [ miraId ])
                  "another clause"

              Expect.isEmpty (refused "Mira leaps at the wolf twenty feet away." [ miraId ]) "away"
          }

          test "a jump by someone else here is not the party's" {
              Expect.isEmpty (refused "Mira shoots the wolf as it leaps the thirty-foot gap." [ miraId ]) "it leaps"
              Expect.isEmpty (refused "Bram watches the wolf leap up the forty-foot bank." [ bramId ]) "the wolf leaps"
          }

          test "the jumper is the member named last before the jump word, else the only actor" {
              Expect.equal
                  (refused "Mira holds the rope while Bram leaps up the fifty-foot wall." [ miraId; bramId ])
                  [ bramId ]
                  "Bram, not Mira"

              Expect.equal (refused "I leap up the fifty-foot wall." [ miraId ]) [ miraId ] "the only actor"
              Expect.isEmpty (refused "We leap up the fifty-foot wall." [ miraId; bramId ]) "nobody named, two actors"
          }

          test "a quoted line is not the player's order, and the Jump spell is left to the Interpreter" {
              Expect.isEmpty (refused "Bram shouts \"I'll leap up the fifty-foot wall!\"" [ bramId ]) "quoted"

              let jumper =
                  { world with
                      Characters =
                          world.Characters.Change(
                              miraId,
                              Option.map (fun character ->
                                  { character with
                                      Spells = Some(set [ "jump" ]) })
                          ) }

              Expect.isEmpty (refusedIn jumper "Mira leaps up the fifty-foot wall." [ miraId ]) "knows Jump"
          }

          test "an act already Impossible keeps its reason" {
              let already =
                  { Actor = bramId
                    Intent = "jumps"
                    Kind = Impossible "the cliff is warded" }

              let after = Jumps.refuseBeyond world "Bram leaps up the fifty-foot cliff." [ already ]
              Expect.equal after [ already ] "kept"
          } ]
