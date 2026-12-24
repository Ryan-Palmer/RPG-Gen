/// A blow a round page tells that nobody rolled (#400, docs/design/round-pages.md section 6).
module RPGGen.Core.Tests.ToldBlowsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private bramId = CharacterId "bram"
let private miraId = CharacterId "mira"
let private banditId = CharacterId "wolf"

let private d20 face =
    { Faces = [ face ]
      Kept = face
      Modifier = 0
      Total = face
      Advantage = Normal }

/// The fixture's foe as someone who talks, and is "he".
let private start =
    { world with
        Characters =
            world.Characters
            |> Map.change
                banditId
                (Option.map (fun foe ->
                    { foe with
                        Name = "Knife Bandit"
                        StatBlock = Some "bandit" })) }

let private fight =
    let combatant id side =
        { Id = id
          Side = side
          Initiative = 10
          Zone = None }

    { Round = 1
      Order = [ combatant miraId PartySide; combatant bramId PartySide; combatant banditId FoeSide ]
      Timers = []
      StartedOnPage = 1
      Fled = None
      Edges = None }

let private slash = Attacked(banditId, bramId, "Scimitar", d20 4, 13, false, false, 0)

/// Who the text writes as striking in a round where Mira made a check, Bram did nothing and the bandit struck at him.
let private told (text: string) =
    ToldBlows.withoutDice start fight [ Checked(miraId, SkillCheck Athletics, 10, d20 15, true); slash ] [] text

[<Tests>]
let toldBlows =
    testList
        "a told blow nobody rolled (#400)"
        [ test "a blow is told by its weapon as well as by who strikes it" {
              for text in
                  [ "Mira found her footing. Her strike found only empty air."
                    "Mira lunged forward, her dagger swinging in a desperate arc."
                    "Mira lunged forward with her dagger, but the man danced away."
                    "Mira lunged forward, thrusting her blade toward the man in the lead."
                    "Mira scrambled up; she managed to strike, yet drew no blood."
                    "Mira's dagger whistled through the damp air."
                    "The halfling lunged, and her shortsword found only mist." ] do
                  Expect.equal (told text) [ miraId ] text
          }

          test "a weapon held, a foe's blow and a blow only meant are none" {
              for text in
                  [ "Mira drew her dagger and held it low."
                    "A bandit lunged at Mira, his scimitar whistling through the fog."
                    "The bandit moved to stop the halfling. His blade hissed through the rain."
                    "A second man lunged at Mira, his blade biting deep."
                    "His notched blade was aimed at Mira's chest, but the strike went wide."
                    "Mira stood ready to strike, her blade raised."
                    "Before Mira could strike, the bandit's scimitar bit deep." ] do
                  Expect.isEmpty (told text) text
          }

          test "beside a contest a weapon's blow is one, unless the order was a blow" {
              let shoved intent text =
                  let order =
                      { Actor = bramId
                        Intent = intent
                        Kind = Contest(SkillCheck Athletics, banditId, SkillCheck Athletics) }

                  ToldBlows.withoutDice
                      start
                      fight
                      [ Contested(bramId, d20 9, banditId, d20 12, false); slash ]
                      [ order ]
                      text

              Expect.isEmpty
                  (shoved "Bram shoves the bandit" "Bram swung his shoulder into the man.")
                  "the shove itself"

              Expect.equal
                  (shoved "Bram shoves the bandit" "Bram lunged forward, but his longsword found only empty air.")
                  [ bramId ]
                  "a blow beside it"

              Expect.isEmpty
                  (shoved "Bram swings his longsword wide to push the bandit back" "Bram's longsword swung wide.")
                  "the order's own words"
          }

          test "it says where the blow is told" {
              let text = "Mira stood up. Her strike found only empty air."

              match ToldBlows.find start fight [ slash ] [] text with
              | [ blow ] -> Expect.equal blow.At (text.IndexOf "Her strike") "the place"
              | other -> failtest $"one blow: {other}"
          } ]
