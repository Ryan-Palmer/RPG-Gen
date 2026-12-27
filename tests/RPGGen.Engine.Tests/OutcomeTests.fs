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

          test "a failed look at a thing that a page told of says that the thing is as it was (#499)" {
              let book name tags holder =
                  { (world.Items.Values |> Seq.head) with
                      Id = ItemId "book"
                      Name = name
                      Description = "a list of the drowned"
                      Holder = holder
                      Tags = tags }

              let lying = InLocation world.PartyLocation

              let noteFor face page (item: Item) act =
                  let withBook =
                      { world with
                          Items = world.Items.Add(item.Id, item) }

                  let pages = NotebookPromptTests.pages 1 |> List.map (fun last -> { last with Narration = page })

                  let mechanics = played face withBook [ act ]
                  OutcomePrompts.note withBook mechanics.World mechanics pages

              let study =
                  { look with
                      Intent = "Mira studies the book" }

              let said = "itself is as it was"
              let told = "A sodden book lies in the sand."
              let sodden = book "Sodden Book" Set.empty lying
              let note = noteFor 1 told sodden study

              Expect.stringContains
                  note
                  "FOUND NOTHING: Mira studies the book.\nThe Sodden Book itself is as it was, and what the party has seen or read of it still stands. Mira only learns nothing more from it now. Never give damage, blur, loss or emptiness as the reason."
                  "right after its look"

              Expect.isFalse (note.Contains "a list of the drowned") "what is written on it is no page's yet"
              Expect.stringContains (noteFor 1 told (book "Sodden Book" Set.empty (HeldBy bramId)) study) said "carried"

              Expect.stringContains
                  (noteFor 1 told (book "Bram's Book" Set.empty lying) study)
                  "\nBram's Book itself"
                  "no The"

              Expect.equal (noteFor 20 told sodden study) "" "a won look"

              for why, page, item, act in
                  [ "no page told of it", "Sand and rain.", sodden, study
                    "the look does not name it", told, sodden, look
                    "it is destroyed", told, book "Sodden Book" (Set [ "destroyed" ]) lying, study
                    "it is elsewhere", told, book "Sodden Book" Set.empty (InLocation NotebookPromptTests.mill), study ] do
                  Expect.isFalse ((noteFor 1 page item act).Contains said) why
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
