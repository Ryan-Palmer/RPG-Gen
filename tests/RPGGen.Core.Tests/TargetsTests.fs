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

let private hide id (current: World) =
    current
    |> update id (fun character ->
        { character with
            Tags = character.Tags.Add "hidden" })

/// #256 worlds: Old Tam hidden; Orrin Vale hidden beside Mara Vale in sight; a hidden Thomas.
let private hiddenTam = scene |> hide tamId

let private siblings =
    apply scene [ npc "Mara Vale" (Some "bandit"); npc "Orrin Vale" (Some "bandit") ]
    |> fst
    |> hide (CharacterId "orrin-vale")

let private hiddenThomas =
    apply scene [ npc "Thomas" (Some "bandit") ] |> fst |> hide (CharacterId "thomas")

/// A check with no target by `actor`.
let private by actor check : PlannedAction =
    { Actor = CharacterId actor
      Intent = "acts"
      Kind = Check("", check, Medium, Normal, None) }

let private athletics = by "mira" (SkillCheck Athletics)

let private refusedCheck (current: World) (input: string) (action: PlannedAction) =
    Targets.refuseAbsent current "" input [ action ] |> List.exactlyOne |> _.Kind.IsImpossible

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

          test "somebody who stands beside the fight is here, though a blow at them is not one at a foe" {
              let fight =
                  { scene with
                      Combat =
                          Some
                              { Round = 1
                                Order =
                                  [ { Id = greyId
                                      Side = FoeSide
                                      Initiative = 10
                                      Zone = Some Close } ]
                                Timers = []
                                StartedOnPage = 1
                                Fled = None
                                Edges = None } }

              for input in
                  [ "Bram covers us, and we all run down to the landing with Old Tam."
                    "Mira shouts to Tam to get back." ] do
                  Expect.isFalse (refused fight "" input greyId) input

              Expect.isTrue (refused fight "" "Bram strikes Old Tam with his longsword." greyId) "not the wolf"
              Expect.isTrue (refused fight "" "Bram grabs Tam by the collar." greyId) "nor seized in his place"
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

          test
              "#256 a strength or agility check with no target, on a hidden person the verb takes as its object, is refused" {
              Expect.isTrue (refusedCheck hiddenTam "Mira shoves Old Tam off the rocks." athletics) "a shove"
              Expect.isTrue (refusedCheck hiddenTam "Mira smashes her shield into Tam." athletics) "driven into him"

              Expect.isTrue
                  (refusedCheck hiddenTam "Mira pushes Tam into the surf." (by "mira" (AbilityCheck Strength)))
                  "Strength"

              Expect.isTrue
                  (refusedCheck hiddenTam "Mira trips Tam." (by "mira" (SkillCheck Acrobatics)))
                  "Acrobatics, name at the end"

              Expect.isTrue
                  (refusedCheck hiddenTam "mira tackles Tam" (by "mira" (AbilityCheck Dexterity)))
                  "Dexterity; the member in any case"

              Expect.isTrue (refusedCheck scene "Mira trips the scarred wolf." athletics) "the dead are not here"
          }

          test "#256 the refusal names the person as the world writes it" {
              let kind =
                  Targets.refuseAbsent hiddenTam "" "Mira trips Tam." [ athletics ] |> List.exactlyOne |> _.Kind

              Expect.equal kind (Impossible "Old Tam is not here") "the reason"
          }

          test "#256 someone in sight, or a check that is not strength or agility, goes ahead" {
              Expect.isFalse (refusedCheck scene "Mira shoves Old Tam off the rocks." athletics) "Tam in sight"

              Expect.isFalse
                  (refusedCheck hiddenTam "Mira trips Tam." (by "mira" (SkillCheck SleightOfHand)))
                  "Sleight of Hand"
          }

          test "#256 words about someone absent that aim nothing at them go ahead" {
              Expect.isFalse (refusedCheck hiddenTam "Mira searches the shingle for Tam's tracks." athletics) "tracking"
              Expect.isFalse (refusedCheck hiddenTam "Mira grabs a coat for Tam." athletics) "a thing for him"
              Expect.isFalse (refusedCheck hiddenTam "Mira plans the trip to Tam." athletics) "a noun"

              Expect.isFalse
                  (refusedCheck hiddenTam "Mira shoves the wolf toward Tam." athletics)
                  "the wolf is the object"

              Expect.isFalse (refusedCheck hiddenTam "Mira cuts the rope at Tam." athletics) "a thing cut, then at him"
          }

          test "#256 only the forms an actor uses: attacked and attacker tell of another's act" {
              Expect.isFalse
                  (refusedCheck hiddenTam "Mira scrambles up the rocks to see who attacked Tam." athletics)
                  "attacked"

              Expect.isFalse (refusedCheck hiddenTam "Mira climbs after the attacker Tam." athletics) "attacker"
              Expect.isTrue (refusedCheck hiddenTam "Mira is attacking Tam." athletics) "attacking"
          }

          test "#256 only a person the world knows: an unknown capitalised thing is nobody" {
              Expect.isFalse (refusedCheck hiddenTam "Mira hurls Sunstone into the sea." athletics) "Sunstone"
              Expect.isFalse (refusedCheck hiddenTam "Mira seizes Excalibur." athletics) "Excalibur"
          }

          test "#256 a possessive of the whole name goes ahead" {
              Expect.isFalse (refusedCheck hiddenTam "Mira pins Tam's note to the post." athletics) "Tam's"
              Expect.isFalse (refusedCheck hiddenTam "Mira grabs Old Tam's satchel." athletics) "Old Tam's"
              Expect.isFalse (refusedCheck siblings "Mira kicks in Orrin Vale's door." athletics) "Orrin Vale's"
              Expect.isFalse (refusedCheck hiddenThomas "Mira grabs Thomas' purse." athletics) "Thomas'"
              Expect.isTrue (refusedCheck hiddenThomas "Mira grabs Thomas." athletics) "Thomas himself"
          }

          test "#256 a full name tells apart siblings who share a surname" {
              Expect.isTrue (refusedCheck siblings "Mira trips Orrin Vale." athletics) "Orrin, hidden"
              Expect.isFalse (refusedCheck siblings "Mira trips Mara Vale." athletics) "Mara, in sight"
          }

          test "#256 only the check of the member whose words aim the verb" {
              let bram = by "bram" (SkillCheck Athletics)

              Expect.isFalse
                  (refusedCheck hiddenTam "Mira trips Tam while Bram climbs the rocks." bram)
                  "another member's act"

              Expect.isFalse
                  (refusedCheck hiddenTam "BRAM trips Tam while Mira climbs." athletics)
                  "any case: Bram's act"

              Expect.isTrue (refusedCheck hiddenTam "BRAM trips Tam while Mira climbs." bram) "Bram's own"
              Expect.isFalse (refusedCheck hiddenTam "She trips Tam." athletics) "no member named: no refusal"
          }

          test "#256 the attack check is unchanged: a thing after a hostile verb names nobody" {
              Expect.isFalse (refused scene "" "Mira grabs Sunstone." wolfId) "no attack refused for a thing"
              Expect.isTrue (refused scene "" "Mira strikes Goblin Chief Grak." wolfId) "an attack word still aims"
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
                              Fled = None
                              Edges = None } ]

              Expect.isTrue (refused fight "" "Mira attacks Old Tam." greyId) "Old Tam is not in the fight"
              Expect.isFalse (refused fight "" "Mira attacks the wolf." greyId) "the wolf is"
          } ]
