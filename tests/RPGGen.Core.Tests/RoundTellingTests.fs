/// What a round took and whether its page says so, and the rules' refusals in story words (#400).
module RPGGen.Core.Tests.RoundTellingTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private miraId = CharacterId "mira"

let private fell page = Losses.tells page [ "Bram" ] "Mira" false Losses.Fell

let private lossTests =
    testList
        "a round's losses (#400)"
        [ test "a fall is told near the name, or in the sentences that go on about her" {
              for page in
                  [ "Mira slumped against the wall."
                    "The blade found Mira. She gasped. The rain went on. Then the world went dark." ] do
                  Expect.isTrue (fell page) page

              for page in
                  [ "Mira lunged and missed."; "The wolf collapsed."; "Mira cried out. Bram slumped to his knees." ] do
                  Expect.isFalse (fell page) page
          }

          test "a foe goes by its name or by a word for any foe" {
              let died page = Losses.tells page [ "Mira"; "Bram" ] "Grey Wolf" true Losses.Died
              Expect.isTrue (died "The beast crumpled.") "the beast"
              Expect.isTrue (died "The wolf gave one last breath.") "part of its name"
              Expect.isFalse (died "Bram drew breath.") "nobody named"
          }

          test "giving up is not told by a wound or a step back" {
              let yielded page = Losses.tells page [ "Mira" ] "Goblin Cutter" true Losses.Yielded
              Expect.isFalse (yielded "The goblin reeled, blood on its arm.") "hurt"
              Expect.isTrue (yielded "The goblin cutter dropped its blade.") "gave up"
          }

          test "a word that only looks like a loss tells none" {
              let told loss page = Losses.tells page [ "Mira"; "Bram" ] "Goblin" true loss
              Expect.isFalse (told Losses.Yielded "The goblin snarled. The rain began to fall.") "began"
              Expect.isTrue (told Losses.Yielded "The goblin begged for its life.") "begged"
              Expect.isFalse (told Losses.Died "The goblin still snarled.") "still, but not at rest"
              Expect.isTrue (told Losses.Died "The goblin lay still.") "lay still"
              Expect.isFalse (told Losses.Fled "The crossbow bolt struck the goblin.") "a bolt"
              Expect.isTrue (told Losses.Fled "The goblin bolted into the trees.") "bolted"
          }

          test "two foes who die alike need a telling each" {
              let named (id: string) name =
                  { world.Characters[CharacterId "old-tam"] with
                      Id = CharacterId id
                      Name = name
                      Kind = NonPlayer }

              let cutter, archer = named "goblin-cutter" "Goblin Cutter", named "goblin-archer" "Goblin Archer"
              let losses = [ cutter, Losses.Died; archer, Losses.Died ]
              let untold page = Losses.untold world page losses |> List.map (fun (who, _) -> who.Name)

              Expect.equal
                  (untold "The goblin crumpled. It lay still.")
                  [ "Goblin Cutter"; "Goblin Archer" ]
                  "one telling"

              Expect.equal (untold "The cutter crumpled into the mud.") [ "Goblin Archer" ] "the cutter's own"

              for page in
                  [ "The cutter fell, and the archer dropped beside it."
                    "One goblin crumpled. Bram turned and a second goblin fell."
                    "Both goblins lay dead." ] do
                  Expect.isEmpty (untold page) page

              Expect.isEmpty
                  (Losses.untold world "The creature crumpled." [ cutter, Losses.Died ])
                  "one foe, one telling"
          }

          test "each loss is read from the worlds around the round, one for each combatant" {
              let fighter id side : Combatant =
                  { Id = id
                    Side = side
                    Initiative = 1
                    Zone = None }

              let foe = CharacterId "old-tam"

              let fight: Combat =
                  { Round = 1
                    Order = [ fighter miraId PartySide; fighter foe FoeSide ]
                    Timers = []
                    StartedOnPage = 1
                    Fled = None
                    Edges = None }

              let before = Evolve.fold world [ AttitudeChanged(foe, Hostile) ]

              let losses events =
                  Losses.ofRound before (Evolve.fold before events) fight events
                  |> List.map (fun (who, loss) -> who.Id, loss)

              Expect.equal
                  (losses [ LifeChanged(miraId, Down); LifeChanged(foe, Dead) ])
                  [ miraId, Losses.Fell; foe, Losses.Died ]
                  "a fall and a death"

              Expect.equal
                  (losses [ LifeChanged(miraId, Down); LifeChanged(miraId, Alive) ])
                  []
                  "up again by the page's end"

              Expect.equal (losses [ AttitudeChanged(foe, Indifferent) ]) [ foe, Losses.Yielded ] "gave up"
              Expect.equal (losses [ CombatantLeft(foe, LeftHow.Fled) ]) [ foe, Losses.Fled ] "ran"
          } ]

let private mira = world.Characters[miraId]

let private refusalTests =
    testList
        "refusals in story words (#400)"
        [ test "the rules' own reasons lose their game words" {
              for reason, plain in
                  [ "one action per round", "there is no time for it"
                    "there is no such foe here (Scavenger is not hostile)", "Scavenger is not an enemy"
                    "no Rage is used: Mira has none left", "Mira has no Rage left until they have rested"
                    "no Bless is cast: Mira does not know Bless (knows: light)", "Mira does not know Bless"
                    "Mira is not holding Dagger", "Mira is not holding Dagger"
                    AttackChoice.nobodyReason "attacks the thief", "nobody it is meant for is close enough"
                    "Mira will not turn a spell on Bram, a companion", "Mira will not turn a spell on Bram, a companion"
                    "no Bardic Inspiration is used: a creature can have only one Bardic Inspiration die at a time",
                    "nobody can be given that twice"
                    "Mira cannot cast Fireball yet (a level 3 spell)", "Fireball is still beyond Mira's skill"
                    "Mira has no level 1 spell slot left; Bram is not here",
                    "Mira has no magic left for it and Bram is not here" ] do
                  Expect.equal (Refusals.clause mira reason) plain reason
          }

          test "a reason the model wrote in game words is not told; one in plain words is" {
              Expect.equal (Refusals.clause mira "Level 1 characters cannot resurrect") "it is beyond them" "game words"

              Expect.equal
                  (Refusals.clause mira "Ysolde cannot resurrect Fenn; there is no spell slot")
                  "Ysolde cannot resurrect Fenn"
                  "the plain half"

              Expect.equal
                  (Refusals.clause mira "The stairs have fallen in.")
                  "the stairs have fallen in"
                  "after because"
          } ]

[<Tests>]
let tests = testList "telling a round (#400)" [ lossTests; refusalTests ]
