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
    OutcomePrompts.note world mechanics.World mechanics [] (NotebookPromptTests.pages 1)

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

              let note = OutcomePrompts.note world gone mechanics [] (NotebookPromptTests.pages 1)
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
                  OutcomePrompts.note world mechanics.World mechanics [] (NotebookPromptTests.pages 1)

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

              let mixedNote = OutcomePrompts.note world mixed.World mixed [] (NotebookPromptTests.pages 1)

              Expect.stringContains mixedNote "This look itself gives no clue" "the other hero may have won one"
              Expect.isFalse (mixedNote.Contains "Give no new clue") "no ban on the whole page"

              let withClues = NotebookPromptTests.withNotebook NotebookPromptTests.notebook
              let note found = NotebookPrompts.notebookNote withClues (NotebookPromptTests.pages 2) false found false
              Expect.stringContains (note false) "clue-on-the-beach" "on offer"
              Expect.isFalse ((note true).Contains "CLUES") "left out"
              Expect.stringContains (note true) "scene-question?" "the rest of the note stays"
          } ]

let private study against skill =
    act bramId "Bram studies it" (Check("it is worn", SkillCheck skill, Hard, Normal, against))

/// `pages` empty ones, and before them the pages of `looks`, each with its acts and the face of every die.
let private after looks pages =
    let rolled =
        looks
        |> List.mapi (fun number (face, acts) ->
            { NotebookPromptTests.blank number with
                Rolls = (played face world acts).Rolls })

    rolled @ [ for number in 0 .. pages - 1 -> NotebookPromptTests.blank (looks.Length + number) ]

let private asked (action: PlannedAction) =
    match action.Kind with
    | Check(_, _, _, asked, _) -> Some asked
    | _ -> None

[<Tests>]
let lostLooks =
    testList
        "what a lost look lacked (#568)"
        [ test "each look has the line of what it lacked, and one with no answer is as before" {
              let search = study None Investigation
              let mechanics = played 1 world [ look; search ]

              let note lacks = OutcomePrompts.note world mechanics.World mechanics lacks (NotebookPromptTests.pages 1)

              let near = note [ look, LostLook.Near ]
              let line = LostLook.words 1 0 LostLook.Near
              Expect.stringContains near $"NOT SETTLED: Mira searches the beach. {line}" "the look"
              Expect.stringContains near "FOUND NOTHING: Bram studies it." "no answer for his"
              Expect.stringContains near "Give no new clue" "still no clue (#382)"
              Expect.isFalse ((note []).Contains "SETTLED") "as before"
          }

          test "two lost looks on a page get two different lines, and the next page another" {
              for _, lack in LostLook.answers do
                  Expect.notEqual (LostLook.words 1 0 lack) (LostLook.words 1 1 lack) "on one page"
                  Expect.notEqual (LostLook.words 1 0 lack) (LostLook.words 2 0 lack) "from page to page"
          }

          test "an answer counts only when it is clear in both orders, and NONE gives no line" {
              let odds word share = Some(Map [ word, share; "OTHER", 1.0 - share ])
              Expect.equal (LostLook.verdict [ odds "NEAR" 0.9; odds "NEAR" 0.8 ]) (Some LostLook.Near) "clear"
              Expect.equal (LostLook.verdict [ odds "NEAR" 0.9; odds "ACT" 0.8 ]) None "they differ"
              Expect.equal (LostLook.verdict [ odds "NONE" 0.9; odds "NONE" 0.9 ]) None "no look"
              Expect.equal (LostLook.verdict [ odds "NEAR" 0.9; None ]) None "a failed call"
          }

          test "only a hero's own lost look is asked about" {
              let mechanics = played 1 world [ look; climb ]
              Expect.equal (LostLook.lost world mechanics.Played) [ look ] "not the climb"
              Expect.isEmpty (LostLook.lost world (played 20 world [ look ]).Played) "nor a won look"
          }

          test "the next look after a lost one has Advantage, and no other act" {
              let eased pages = LostLook.eased world pages [ look; study None Investigation; climb ] |> List.map asked

              let better = [ Some Advantage; Some Advantage; Some Normal ]
              let plain = [ Some Normal; Some Normal; Some Normal ]
              Expect.equal (eased (after [ 1, [ look ] ] 0)) better "on the next page"
              Expect.equal (eased (after [ 1, [ look ] ] 1)) better "one page later"
              Expect.equal (eased (after [ 1, [ look ] ] 2)) plain "not for ever"
              Expect.equal (eased (after [ 20, [ look ] ] 0)) plain "after a won one"
              Expect.equal (eased (after [ 1, [ look ]; 20, [ look ] ] 0)) plain "won since"
              Expect.equal (eased (after [ 1, [ climb ] ] 0)) plain "after a lost climb"
          }

          test "a hard look is a plain one then: Advantage and Disadvantage cancel" {
              let dim = act miraId "Mira searches" (Check("dark", SkillCheck Perception, Hard, Disadvantage, None))

              let now = LostLook.eased world (after [ 1, [ look ] ] 0) [ dim ]
              Expect.equal (now |> List.map asked) [ Some Normal ] "both"
          } ]
