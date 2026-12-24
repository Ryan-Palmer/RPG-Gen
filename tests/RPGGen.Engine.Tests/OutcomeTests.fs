/// What came of the party's acts, as both writers are told it (#382, #392): the refused act and why, the
/// failed look with no clue to give, and what stopped any other try. No model call.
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
    OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1) None

let private noteOf = noteIn world

[<Tests>]
let notes =
    testList
        "outcome notes (#382, #392)"
        [ test "nothing refused or failed: no note, so the request is as it was" {
              Expect.equal (noteOf 20 [ look; climb ]) "" "both won"
              Expect.equal (noteOf 1 [ act bramId "Bram sits down" (NoRoll "ordinary") ]) "" "no roll"
          }

          test "a refused act: its true cause, and what the hero has instead" {
              let note = noteOf 1 [ act bramId "Bram draws his dagger" (Impossible "Bram has no dagger") ]
              Expect.stringStarts note "\n\nWHAT CAME OF IT" "at the request's end"
              Expect.stringContains note "NOT DONE: Bram draws his dagger. Why: Bram has no dagger." "the cause"
              Expect.stringContains note "Bram carries: " "what he has"
              Expect.stringContains note "Longsword" "by name"
          }

          test "a blow at nobody near is no failure" {
              let intent = "Bram strikes at the shadow"
              let note = noteOf 1 [ act bramId intent (Impossible(AttackChoice.nobodyReason intent)) ]
              Expect.stringContains note "NOBODY NEAR: Bram strikes at the shadow. " "told plainly"
              Expect.isFalse (note.Contains "NOT DONE") "not as a refusal"
              Expect.isFalse (note.Contains "no attack is made") "nor in the rules' words"
          }

          test "an act of someone who cannot act is not here: it has its own note (#385)" {
              let down = Evolve.fold world [ LifeChanged(bramId, Down) ]
              Expect.equal (noteIn down 1 [ climb ]) "" "nothing of Bram's"
          }

          test "any other failed roll says what made it hard" {
              let note = noteOf 1 [ climb ]

              Expect.stringContains
                  note
                  "FAILED: Bram climbs the cliff. What made it hard: the rock is slick with rain."
                  "the Interpreter's reason"

              Expect.isFalse (note.Contains "In plain sight") "not a look"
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

          test "a hidden person's full name in the rules' reason is never told" {
              let hidden =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              NotebookPromptTests.tam
                              (Option.map (fun tam ->
                                  { tam with
                                      Name = "Captain Orrin Vesk"
                                      Tags = Set [ "hidden" ] })) }

              let note =
                  noteIn hidden 1 [ act bramId "Bram trips Orrin" (Impossible "Captain Orrin Vesk is not here") ]

              Expect.stringContains
                  note
                  "NOT DONE: Bram trips Orrin. Why: nobody and nothing of that name is here."
                  "told"

              Expect.isFalse (note.Contains "Vesk") "no name"
          }

          test "code's own reasons for a roll are not told as what made it hard" {
              for reason in [ AttackChoice.ThingReason; "the player asked for a Athletics check" ] do
                  let note =
                      noteOf
                          1
                          [ act bramId "Bram strikes the door" (Check(reason, SkillCheck Athletics, Hard, Normal, None)) ]

                  Expect.stringContains note "FAILED: Bram strikes the door." "told"
                  Expect.isFalse (note.Contains "What made it hard") reason
          }

          test "the person asked who has answered is not refused as well" {
              let tam = NotebookPromptTests.tam

              let acts =
                  [ act tam "Old Tam hands over the key" (Impossible "only the party acts on the player's word") ]

              let mechanics = played 1 world acts

              let note answer = OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1) answer

              Expect.stringContains (note None) "Old Tam's own choice" "not asked"

              let answer: Asked.Answer =
                  { Ask =
                      { Person = tam
                        Favour = Asked.Favour.Reward
                        Open = true
                        Named = true }
                    Yes = true }

              Expect.equal (note (Some answer)) "" "his answer has its own note"
          }

          test "the storyteller is told what is in plain sight after the page's ops" {
              let mechanics = played 1 world [ look ]

              let gone =
                  { world with
                      Characters = world.Characters.Remove NotebookPromptTests.tam }

              let note = OutcomePrompts.note world gone mechanics (NotebookPromptTests.pages 1) None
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
                  OutcomePrompts.note world mechanics.World mechanics (NotebookPromptTests.pages 1) None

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

              let mixedNote = OutcomePrompts.note world mixed.World mixed (NotebookPromptTests.pages 1) None

              Expect.stringContains mixedNote "This look itself gives no clue" "the other hero may have won one"
              Expect.isFalse (mixedNote.Contains "Give no new clue") "no ban on the whole page"

              let withClues = NotebookPromptTests.withNotebook NotebookPromptTests.notebook
              let note found = NotebookPrompts.notebookNote withClues (NotebookPromptTests.pages 2) false found
              Expect.stringContains (note false) "clue-on-the-beach" "on offer"
              Expect.isFalse ((note true).Contains "CLUES") "left out"
              Expect.stringContains (note true) "scene-question?" "the rest of the note stays"
          } ]
