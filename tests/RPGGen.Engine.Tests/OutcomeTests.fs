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
              let refused reason = noteOf 1 [ act bramId "lights the cave with a spell" (Impossible reason); climb ]

              for reason in [ "Bram does not know Light"; "Bram does not know the Light spell" ] do
                  let note = refused reason
                  Expect.stringContains note "NOT DONE: Bram: lights the cave with a spell." "the act, by name"
                  Expect.stringContains note "Why: Bram does not know the spell Light." "the cause"

              Expect.stringContains
                  (refused (Mundane.refusal "Bram"))
                  "Why: it would take magic, and Bram has none"
                  "magic"


              Expect.stringContains
                  (refused "Bram does not know a spell that warms a cave; he only knows Bless.")
                  "Why: it would take magic, and Bram has none"
                  "a spell with no name"

              Expect.equal (refused "Bram does not know the way") "" "no spell is named"
              Expect.equal (refused "Bram has no light") "" "a thing"
              Expect.equal (refused "Old Tam is not here") "" "a person: the pages before may have them here"

              let taught =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              bramId
                              (Option.map (fun bram ->
                                  { bram with
                                      Spells = Some(Set [ "light" ]) })) }

              let lights = act bramId "Bram lights the cave" (Impossible "Bram does not know Light")
              Expect.equal (noteIn taught 1 [ lights ]) "" "the sheet says that he does"

              let casts = act bramId "Bram casts light on his shield" (Impossible(Mundane.refusal "Bram"))
              Expect.equal (noteIn taught 1 [ casts ]) "" "the act names a spell he knows"
          }

          test "a refusal and a failed look share one note (#590)" {
              let note = noteOf 1 [ act bramId "Bram calls up a light" (Impossible(Mundane.refusal "Bram")); look ]
              Expect.stringContains note "NOT DONE: Bram calls up a light." "the act"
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
              let note found = NotebookPrompts.notebookNote withClues (NotebookPromptTests.pages 2) false found false
              Expect.stringContains (note false) "clue-on-the-beach" "on offer"
              Expect.isFalse ((note true).Contains "CLUES") "left out"
              Expect.stringContains (note true) "scene-question?" "the rest of the note stays"
          } ]
