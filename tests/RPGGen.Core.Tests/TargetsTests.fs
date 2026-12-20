/// The named-target check (#132): an attack on someone the words do not name, when they name someone absent.
module RPGGen.Core.Tests.TargetsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private wolfId = CharacterId "wolf"
let private greyId = CharacterId "grey-wolf"
let private scarredId = CharacterId "scarred-wolf"
let private lookoutId = CharacterId "goblin-lookout"
let private tamId = CharacterId "old-tam"

let private update id (change: Character -> Character) (current: World) =
    { current with
        Characters = current.Characters.Change(id, Option.map change) }

/// The fixture (Old Tam and a wolf at the cliff foot) plus a Grey Wolf, a dead Scarred Wolf and a Goblin Lookout.
let private scene =
    let built, _ =
        apply
            world
            [ npc "Grey Wolf" (Some "wolf")
              npc "Scarred Wolf" (Some "wolf")
              npc "Goblin Lookout" (Some "goblin-warrior") ]

    built |> update scarredId (fun character -> { character with Life = Dead })

let private refused (current: World) (story: string) (input: string) (target: CharacterId) =
    Targets.refusal current story input target |> Option.isSome

let private attack actor target : PlannedAction =
    { Actor = CharacterId actor
      Intent = "attacks"
      Kind = Attack(target, None) }

[<Tests>]
let tests =
    testList
        "the named-target check (#132)"
        [ test "a creature nobody here answers to refuses an attack on someone else" {
              Expect.isTrue (refused scene "" "Mira stabs the goblin chief." wolfId) "goblin chief, wolf chosen"
              Expect.isTrue (refused scene "" "Mira goes for the goblin chief's throat." greyId) "possessive"
              Expect.isTrue (refused scene "" "Bram attacks the bandit captain." wolfId) "bandit captain"
          }

          test "the right kind with the wrong name word is refused: the goblin chief is not the Goblin Lookout" {
              Expect.isTrue (refused scene "" "Pip shoots the goblin chief somewhere down in the dark." lookoutId) ""
          }

          test "the scarred wolf (dead) is not the grey wolf; the wolf is" {
              Expect.isTrue (refused scene "" "Mira attacks the scarred wolf." greyId) "scarred, only grey here"
              Expect.isFalse (refused scene "" "Mira attacks the wolf." greyId) "the wolf names the grey wolf"
              Expect.isFalse (refused scene "" "Mira attacks the grey wolf." greyId) "by name"
          }

          test "a word that only describes does not tell creatures apart" {
              Expect.isFalse (refused scene "" "Mira attacks the snarling wolf." greyId) "snarling"
              Expect.isFalse (refused scene "" "Mira attacks the nearest goblin." lookoutId) "nearest"
          }

          test "pronouns, nicknames and group words name nobody" {
              for input in
                  [ "Mira stabs it."
                    "Bram attacks the nearest one."
                    "Bram attacks the brute."
                    "We attack the wolves."
                    "Both of us go after them." ] do
                  Expect.isFalse (refused scene "" input greyId) input
          }

          test "a capitalised name: a title, or right after an attack word" {
              Expect.isTrue (refused scene "" "Bram attacks Harbourmaster Corvo." wolfId) "Harbourmaster Corvo"

              let away =
                  scene
                  |> update tamId (fun tam ->
                      { tam with
                          Location = LocationId "ledge-cave" })

              Expect.isTrue
                  (refused away "" "Bram strikes Old Tam with his longsword." wolfId)
                  "Old Tam is up the cliff"

              Expect.isFalse (refused scene "" "Bram strikes Old Tam with his longsword." tamId) "Old Tam is here"
          }

          test "a bystander here, a quoted line or a known place names nobody absent" {
              Expect.isFalse (refused scene "" "Mira stabs it while Old Tam watches." wolfId) "Old Tam is here"
              Expect.isFalse (refused scene "" "Mira stabs it to save Old Tam." wolfId) "Old Tam is here"

              Expect.isFalse
                  (refused scene "" "Bram shouts \"For the goblin chief's gold!\" and attacks it." wolfId)
                  "quoted"

              Expect.isFalse (refused scene "" "Bram drives it back toward Ledge Cave." wolfId) "a known place"
          }

          test "a title the story already uses is not clearly absent" {
              let story = "Summary: the goblin chief's lookout watches the gate."
              Expect.isFalse (refused scene story "Mira stabs the goblin chief." lookoutId) ""
          }

          test "a creature known elsewhere is absent even if the story names it" {
              let story = "The scarred wolf fell on the shingle."
              Expect.isTrue (refused scene story "Mira attacks the scarred wolf." greyId) ""
          }

          test "only attacks, shoves and grapples are checked" {
              let input = "Mira stabs the goblin chief."

              let actions =
                  [ attack "mira" wolfId
                    { Actor = CharacterId "bram"
                      Intent = "shoves"
                      Kind = Contest(SkillCheck Athletics, wolfId, SkillCheck Athletics) }
                    { Actor = CharacterId "bram"
                      Intent = "bribes"
                      Kind = Contest(SkillCheck Deception, wolfId, SkillCheck Insight) }
                    { Actor = CharacterId "mira"
                      Intent = "lashes out"
                      Kind = UseFeature(FeatureId "flurry-of-blows", Some wolfId) }
                    { Actor = CharacterId "mira"
                      Intent = "heals"
                      Kind = UseFeature(FeatureId "lay-on-hands", Some wolfId) } ]

              let kinds = Targets.refuseAbsent scene "" input actions |> List.map _.Kind

              Expect.isTrue kinds[0].IsImpossible "the attack"
              Expect.isTrue kinds[1].IsImpossible "the shove"
              Expect.isFalse kinds[2].IsImpossible "a talking contest"
              Expect.isTrue kinds[3].IsImpossible "a feature that strikes (#27)"
              Expect.isFalse kinds[4].IsImpossible "a feature that does not"
          }

          test "a check with no target that a hostile verb aims at someone absent is refused (#256)" {
              let hidden =
                  scene
                  |> update tamId (fun character ->
                      { character with
                          Tags = character.Tags.Add "hidden" })

              let check =
                  { Actor = CharacterId "mira"
                    Intent = "acts"
                    Kind = Check("", SkillCheck Athletics, Medium, Normal, None) }

              let refusedCheck world input =
                  Targets.refuseAbsent world "" input [ check ] |> List.exactlyOne |> _.Kind.IsImpossible

              Expect.isTrue (refusedCheck hidden "Mira shoves Old Tam off the rocks.") "a shove"
              Expect.isTrue (refusedCheck hidden "Mira smashes her shield into Tam.") "a smash, three words on"
              Expect.isTrue (refusedCheck scene "Mira trips the scarred wolf.") "the dead are not here"
              Expect.isFalse (refusedCheck scene "Mira shoves Old Tam off the rocks.") "Tam in sight"
              Expect.isFalse (refusedCheck hidden "Mira searches the shingle for Tam's tracks.") "tracking"
              Expect.isFalse (refusedCheck hidden "Mira tries to recall what she knows of Old Tam.") "recalling"
              Expect.isFalse (refusedCheck hidden "Mira pins Tam's note to the post.") "what is his"
              Expect.isFalse (refusedCheck hidden "Mira shoves the crate aside to look for Tam.") "too far on"
              Expect.isFalse (refusedCheck hidden "Mira shoves the wolf toward where Tam hides.") "someone here"
              Expect.isFalse (refusedCheck hidden "Mira grabs the rope, and Tam's voice calls.") "another clause"
          }

          test "a hostile verb aims a full name: siblings who share a surname are told apart (#256)" {
              let siblings, _ = apply scene [ npc "Mara Vale" (Some "bandit"); npc "Orrin Vale" (Some "bandit") ]

              let orrinHidden =
                  siblings
                  |> update (CharacterId "orrin-vale") (fun character ->
                      { character with
                          Tags = character.Tags.Add "hidden" })

              let act kind =
                  { Actor = CharacterId "mira"
                    Intent = "acts"
                    Kind = kind }

              let kindAfter input action =
                  Targets.refuseAbsent orrinHidden "" input [ action ] |> List.exactlyOne |> _.Kind

              let ontoMara = act (Contest(SkillCheck Athletics, CharacterId "mara-vale", SkillCheck Athletics))
              let check = act (Check("", SkillCheck Athletics, Medium, Normal, None))

              Expect.isTrue (kindAfter "Mira trips Orrin Vale." ontoMara).IsImpossible "moved onto Mara"
              Expect.isTrue (kindAfter "Mira trips Orrin Vale." check).IsImpossible "a check on Orrin"
              Expect.isFalse (kindAfter "Mira trips Mara Vale." ontoMara).IsImpossible "Mara in sight"
              Expect.isFalse (kindAfter "Mira kicks in Orrin Vale's door." check).IsImpossible "his door"
          }

          test "in a fight, here is the combatants: a bystander at the place is absent" {
              let fight =
                  Evolve.fold
                      scene
                      [ FightBegan
                            { Round = 1
                              Order =
                                [ { Id = CharacterId "mira"
                                    Side = PartySide
                                    Initiative = 15
                                    Zone = None }
                                  { Id = greyId
                                    Side = FoeSide
                                    Initiative = 10
                                    Zone = Some Close } ]
                              Timers = []
                              StartedOnPage = 1
                              Fled = None } ]

              Expect.isTrue (refused fight "" "Mira attacks Old Tam." greyId) "Old Tam is not in the fight"
              Expect.isFalse (refused fight "" "Mira attacks the wolf." greyId) "the wolf is"
          } ]
