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

/// The no-magic question's refusal (`Mundane.settle`).
let private noSpell = "only magic could do that, and Bram casts no spell for it"

/// The player's line, which asks for magic.
let private said = "Bram casts a spell while Mira searches."

/// Every die shows `face`.
let private played face world acts = Mechanics.run (Rng.fixedRolls [ face ]) world acts

let private noteIn world face acts =
    let mechanics = played face world acts
    OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1) said

let private noteOf = noteIn world

[<Tests>]
let notes =
    testList
        "what came of the acts (#382, #590)"
        [ test "no failed look: no note, so the request is as it was" {
              Expect.equal (noteOf 20 [ look; climb ]) "" "both won"
              Expect.equal (noteOf 1 [ act bramId "Bram sits down" (NoRoll "ordinary") ]) "" "no roll"
          }

          test "an act refused for a thing, or any other failed roll, has no note" {
              Expect.equal
                  (noteOf 1 [ act bramId "Bram draws his dagger" (Impossible "Bram has no dagger"); climb ])
                  ""
                  "none"
          }

          test "an act refused for magic the hero has not got is told with its cause (#590)" {
              let told world said intent reason =
                  let mechanics = played 1 world [ act bramId intent (Impossible reason); climb ]
                  OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1) said

              let casts = told world said "lights the cave with a spell"

              for reason in
                  [ "Bram does not know Light"
                    "Bram does not know the Light spell"
                    "Bram does not know the 'light' spell; he only knows Bless" ] do
                  let note = casts reason
                  Expect.stringContains note "NOT DONE: Bram: lights the cave with a spell." "the act, by name"
                  Expect.stringContains note "Why: Bram does not know the spell Light." reason

              for reason in
                  [ noSpell
                    "Bram casts no spells"
                    "Bram does not know a spell that warms a cave; he only knows Bless."
                    "Bram does not know any spells"
                    "Bram is a Fighter and does not have access to spells." ] do
                  Expect.stringContains
                      (casts reason)
                      "Why: it would take magic, and Bram casts no spell for it."
                      reason

              for reason in
                  [ "Bram does not know the way"
                    "Bram does not know what the message says"
                    "Bram does not know where the spell scroll is"
                    "Bram has no light"
                    "no Light is cast: Old Tam is not here"
                    "Old Tam is not here" ] do
                  Expect.equal (casts reason) "" reason

              let unknown = "Bram does not know Light"
              Expect.equal (told world said "Bram draws his bow" unknown) "" "another act of his, refused with the cast"

              Expect.equal
                  (told world "They look into the water." "Bram senses magical traces" noSpell)
                  ""
                  "the player asked for no magic"

              let taught =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              bramId
                              (Option.map (fun bram ->
                                  { bram with
                                      Spells = Some(Set [ "light" ]) })) }

              Expect.equal (told taught said "Bram casts light" noSpell) "" "a spell he knows"

              Expect.stringContains
                  (told taught said "Bram casts bless" "Bram does not know Bless")
                  "only these spells: Light."
                  "what he knows"
          }

          test "a refusal and a failed look share one note (#590)" {
              let note = noteOf 1 [ act bramId "Bram conjures a light" (Impossible noSpell); look ]
              Expect.stringContains note "NOT DONE: Bram conjures a light." "the act"
              Expect.stringContains note "FOUND NOTHING: Mira searches the beach." "the look"
              Expect.equal (note.Split("WHAT CAME OF IT").Length) 2 "one heading"
          }

          test "an act of someone who cannot act is not here: it has its own note (#385)" {
              let down = Evolve.fold world [ LifeChanged(bramId, Down) ]
              Expect.equal (noteIn down 1 [ { look with Actor = bramId } ]) "" "nothing of Bram's"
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

              let note = OutcomePrompts.note world gone mechanics (NotebookPromptTests.pages 1) said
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
                  OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1) said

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

              let mixedNote = OutcomePrompts.note world mixed.World mixed (NotebookPromptTests.pages 1) said

              Expect.stringContains mixedNote "This look itself gives no clue" "the other hero may have won one"
              Expect.isFalse (mixedNote.Contains "Give no new clue") "no ban on the whole page"

              let withClues = NotebookPromptTests.withNotebook NotebookPromptTests.notebook
              let note found = NotebookPrompts.notebookNote withClues (NotebookPromptTests.pages 2) false found false
              Expect.stringContains (note false) "clue-on-the-beach" "on offer"
              Expect.isFalse ((note true).Contains "CLUES") "left out"
              Expect.stringContains (note true) "scene-question?" "the rest of the note stays"
          } ]
