/// A look that finds nothing, as both writers are told it (#382): what is in plain sight, and no clue. No model call.
module RPGGen.Engine.Tests.OutcomeTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private world = NotebookPromptTests.world
let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private look =
    act miraId "Mira searches the beach" (Check("the light is failing", SkillCheck Perception, Hard, Normal, None))

let private climb =
    act bramId "Bram climbs the cliff" (Check("the rock is slick with rain", SkillCheck Athletics, Hard, Normal, None))

/// Every die shows `face`.
let private played face world acts = Mechanics.run (Rng.fixedRolls [ face ]) world acts

let private noteIn world face acts =
    let mechanics = played face world acts
    OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1)

let private noteOf = noteIn world

[<Tests>]
let notes =
    testList
        "failed looks (#382)"
        [ test "no failed look: no note, so the request is as it was" {
              Expect.equal (noteOf 20 [ look; climb ]) "" "both won"
              Expect.equal (noteOf 1 [ act bramId "Bram sits down" (NoRoll "ordinary") ]) "" "no roll"
          }

          test "a refused act or any other failed roll has no note" {
              Expect.equal
                  (noteOf 1 [ act bramId "Bram draws his dagger" (Impossible "Bram has no dagger"); climb ])
                  ""
                  "none"
          }

          test "an act of someone who cannot act is not here: it has its own note (#385)" {
              let down = Evolve.fold world [ LifeChanged(bramId, Down) ]
              Expect.equal (noteIn down 1 [ { look with Actor = bramId } ]) "" "nothing of Bram's"
          }

          test "a look that a sharp eye notices after all is told as that hero's success, by name (#511)" {
              let sharp =
                  { act bramId "Bram searches the beach" look.Kind with
                      Kind = Check("dusk", SkillCheck Perception, Easy, Normal, None) }

              let mechanics = played 1 world [ sharp ]
              Expect.equal (noteIn world 1 [ sharp ]) "" "no note of finding nothing"
              let told = Slice.rollsTold world mechanics.Rolls
              Expect.isFalse (told.Contains "FAILURE") "the writers read no failure"
              Expect.stringContains told "SUCCESS" "but a success"
              Expect.stringContains (Slice.rolls world mechanics.Rolls) "FAILURE" "the DM screen has the die"
              let lost = (played 1 world [ look ]).Rolls
              Expect.equal (Slice.rollsTold world lost) (Slice.rolls world lost) "any other page reads as it did"
          }

          test "a failed look tells what is in plain sight, and nothing hidden" {
              let note = noteOf 1 [ look ]
              Expect.stringContains note "FOUND NOTHING: Mira searches the beach." "the look"
              Expect.stringContains note "Cliff Foot; Old Tam" "the place and who is there"

              let hidden =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              NotebookPromptTests.tam
                              (Option.map (fun tam -> { tam with Tags = Set [ "hidden" ] })) }

              Expect.isFalse ((noteIn hidden 1 [ look ]).Contains "Old Tam") "a hidden man is not in plain sight"
          }

          test "the storyteller is told what is in plain sight after the page's ops" {
              let mechanics = played 1 world [ look ]

              let gone =
                  { world with
                      Characters = world.Characters.Remove NotebookPromptTests.tam }

              let note = OutcomePrompts.note world gone mechanics (NotebookPromptTests.pages 1)
              Expect.isFalse (note.Contains "Old Tam") "he left on this page"
          }

          test "a thing that a clue on offer names is not told as in plain sight" {
              let withClues = NotebookPromptTests.withNotebook NotebookPromptTests.notebook

              let shard =
                  { (world.Items.Values |> Seq.head) with
                      Id = ItemId "clue"
                      Name = "Clue on the Beach"
                      Holder = InLocation world.PartyLocation
                      Tags = Set.empty }

              let note name =
                  let world =
                      { withClues with
                          Items = withClues.Items.Add(shard.Id, { shard with Name = name }) }

                  let mechanics = played 1 world [ look ]
                  OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1)

              Expect.isFalse ((note "Clue on the Beach").Contains "Clue on the Beach") "the clue's own thing"
              Expect.stringContains (note "Net on the Beach") "Net on the Beach" "any other"
          }

          test "clues are left out only after a failed look with nothing won" {
              let nothing face acts = Denials.foundNothing world (played face world acts).Rolls

              Expect.isTrue (nothing 1 [ look ]) "a failed look"
              Expect.isFalse (nothing 20 [ look ]) "a won one"
              Expect.isFalse (nothing 1 [ climb ]) "not a look"

              let mixed = Mechanics.run (Rng.fixedRolls [ 1; 20 ]) world [ look; climb ]
              Expect.isFalse (Denials.foundNothing world mixed.Rolls) "something was won"

              let mixedNote = OutcomePrompts.note world mixed.World mixed (NotebookPromptTests.pages 1)

              Expect.stringContains mixedNote "This look itself gives no clue" "the other hero may have won one"
              Expect.isFalse (mixedNote.Contains "Give no new clue") "no ban on the whole page"

              let withClues = NotebookPromptTests.withNotebook NotebookPromptTests.notebook
              let note found = NotebookPrompts.notebookNote withClues (NotebookPromptTests.pages 2) false found
              Expect.stringContains (note false) "clue-on-the-beach" "on offer"
              Expect.isFalse ((note true).Contains "CLUES") "left out"
              Expect.stringContains (note true) "scene-question?" "the rest of the note stays"
          } ]
