/// The DM's notebook in the prompts (#30): what the Resolver's note may hold (and what it must never hold), the
/// fail-forward note, the plotter's request and the plot step's side questions. No model call: the wording is
/// unmeasured until the A/B (docs/design/dm-notebook.md §7).
module RPGGen.Engine.Tests.NotebookPromptTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let opening = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

let private base' = Evolve.fold Evolve.empty opening
let mira = base'.Party.Head
let tam = CharacterId "old-tam"
let mill = LocationId "old-mill"

/// The opening page's events: the compass opening, then Old Tam on the beach and a mill elsewhere.
let setupEvents =
    let person = base'.Characters[mira]
    let place = base'.Locations[base'.PartyLocation]

    opening
    @ [ CharacterCreated
            { person with
                Id = tam
                Name = "Old Tam"
                Kind = NonPlayer }
        LocationCreated
            { place with
                Id = mill
                Name = "Old Mill"
                Exits = [] } ]

/// The world after the opening page.
let world = Evolve.fold Evolve.empty setupEvents

let clue text site : Clue =
    { Text = text
      Site = site
      FoundOn = None }

let notebook: DmNotebook =
    { Secrets =
        [ { Truth = "hidden-truth-of-the-ferry"
            Clues =
              [ clue "clue-on-the-beach" (AtPlace world.PartyLocation)
                clue "clue-in-the-mill" (AtPlace mill)
                clue "clue-tam-carries" (WithPerson tam) ]
            EarnedOn = None } ]
      Agendas = Map [ tam, "agenda-of-tam"; CharacterId "absent-reeve", "agenda-of-the-absent" ]
      Clocks =
        [ { Name = "clock-name"
            Owner = Some tam
            Steps = [ "step-one"; "step-two"; "step-three" ]
            Filled = 1
            Every = 3
            Waited = 0
            Stopped = false } ]
      Scene =
        Some
            { Question = "scene-question?"
              Endings = [ "ending-good"; "ending-bad" ]
              Began = 0 }
      Pending = [] }

let withNotebook (current: DmNotebook) = Evolve.fold world [ NotebookUpdated current ]

let blank number : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = $"summary {number}"
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let pages count = [ for number in 0 .. count - 1 -> blank number ]

let roll actor success =
    Checked(
        actor,
        SkillCheck Athletics,
        15,
        { Faces = [ 7 ]
          Kept = 7
          Modifier = 2
          Total = 9
          Advantage = Normal },
        success
    )

[<Tests>]
let tests =
    testList
        "notebook prompts"
        [ test "an empty notebook adds nothing to the Resolver's request, and nor does a fight" {
              Expect.equal (Prompts.notebookNote world (pages 1)) "" "empty notebook: byte-identical request"

              let fighting =
                  { withNotebook notebook with
                      Combat =
                          Some
                              { Round = 1
                                Order = []
                                Timers = []
                                StartedOnPage = 1
                                Fled = None } }

              Expect.equal (Prompts.notebookNote fighting (pages 2)) "" "no note in a fight"
          }

          test "the note holds the scene, the clues here and what the people here want; never an unearned truth" {
              let note = Prompts.notebookNote (withNotebook notebook) (pages 2)
              Expect.stringStarts note "\n\nDM NOTES" "a per-request note after the request"

              Expect.stringContains
                  note
                  "scene-question? It can end: ending-good; ending-bad."
                  "the scene and its endings"

              Expect.stringContains note "- clue-on-the-beach (at Cliff Foot)" "the clue at the party's place"
              Expect.stringContains note "- clue-tam-carries (with Old Tam)" "the clue with a person present"
              Expect.isFalse (note.Contains "clue-in-the-mill") "a clue somewhere else is not on offer"
              Expect.stringContains note "- Old Tam [old-tam]: agenda-of-tam" "what Tam wants"
              Expect.isFalse (note.Contains "agenda-of-the-absent") "an absent person's agenda is not shown"
              Expect.isFalse (note.Contains "hidden-truth-of-the-ferry") "the truth is withheld until it is earned"
              Expect.isFalse (note.Contains "step-") "a clock's steps to come are not shown"
              Expect.isFalse (note.Contains "has run") "a young scene gets no push"
          }

          test "an earned truth is in the note for three pages, and its clues are no longer offered" {
              let earned =
                  { notebook with
                      Secrets =
                          [ { notebook.Secrets.Head with
                                EarnedOn = Some 4 } ] }

              let soon = Prompts.notebookNote (withNotebook earned) (pages 5)
              Expect.stringContains soon "- hidden-truth-of-the-ferry" "told on the page after it is earned"
              Expect.stringContains soon "AddLore" "and how to record it"
              Expect.isFalse (soon.Contains "clue-on-the-beach") "its clues are done with"
              Expect.stringContains (Prompts.notebookNote (withNotebook earned) (pages 7)) "hidden-truth" "page 7 still"
              Expect.isFalse ((Prompts.notebookNote (withNotebook earned) (pages 8)).Contains "hidden-truth") "then not"
          }

          test "pending notes and a scene that has run long are passed on" {
              let pending =
                  { notebook with
                      Pending =
                          [ SceneOver "old-question?"
                            Meanwhile "step-two"
                            Complication(Some "step-three")
                            Complication None ] }

              let note = Prompts.notebookNote (withNotebook pending) (pages (Notebook.sceneLong + 1))
              Expect.stringContains note "THE LAST SCENE IS OVER (old-question?)" "the scene is over"
              Expect.stringContains note "MEANWHILE, away from the party: step-two" "what happened off-page"
              Expect.stringContains note "in front of the party, whatever they are doing: step-three" "the complication"

              Expect.stringContains
                  note
                  "Something happens now that the party must answer"
                  "a complication with no clock"

              Expect.stringContains note $"This scene has run {Notebook.sceneLong} pages." "the long scene is pushed"
          }

          test "the fail-forward note is added only when a party member failed a roll" {
              Expect.stringStarts
                  (Prompts.failNote world.Party [ roll mira false ])
                  "\n\nA ROLL FAILED."
                  "a failed check"

              Expect.equal (Prompts.failNote world.Party [ roll mira true ]) "" "a pass"
              Expect.equal (Prompts.failNote world.Party [ roll tam false ]) "" "someone else's failure"
              Expect.equal (Prompts.failNote world.Party []) "" "no roll"
          }

          test "the plotter reads the state and its whole notebook, and is told what to write" {
              let all: Notebook.Needs =
                  { Scene = true
                    Secret = true
                    Clock = true }

              let first = Prompts.plotUser world (pages 1) all None
              Expect.stringContains first "HERE: Cliff Foot" "the state slice"
              Expect.stringContains first "YOUR NOTEBOOK:\n(empty)" "an empty notebook says so"
              Expect.stringContains first "- Secrets: one or two new secrets." "secrets wanted"
              Expect.stringContains first "- Clocks: one new clock." "a clock wanted"

              let sceneOnly =
                  Prompts.plotUser
                      (withNotebook notebook)
                      (pages 3)
                      { Scene = true
                        Secret = false
                        Clock = false }
                      (Some "old-question?")

              Expect.stringContains
                  sceneOnly
                  "- hidden-truth-of-the-ferry (not yet known)"
                  "the plotter sees its secrets"

              Expect.stringContains sceneOnly "  clue: clue-in-the-mill (at Old Mill)" "and every clue"
              Expect.stringContains sceneOnly "- clock-name, Old Tam's (1 of 3 steps done)" "and its clocks"
              Expect.stringContains sceneOnly "  2. step-two (to come)" "with their steps"
              Expect.stringContains sceneOnly "The last scene is over; its question was: old-question?" "what ended"
              Expect.isFalse (sceneOnly.Contains "- Secrets:") "only the scene is asked for"

              let clockOnly =
                  Prompts.plotUser
                      (withNotebook notebook)
                      (pages 3)
                      { Scene = false
                        Secret = false
                        Clock = true }
                      None

              Expect.stringContains clockOnly "- Secrets: none now (an empty list)." "no secret wanted"
          }

          test "the side questions give the fact, the player's words and the beat, with YES and NO in the order asked" {
              let scene = notebook.Scene.Value
              let asked = Prompts.sceneQuestion scene "We open the door." "The door swings wide." [ "NO"; "YES" ]

              Expect.equal
                  asked
                  ("Scene question: scene-question?\nThe player wrote: We open the door.\nWhat happened: The door swings wide.\n"
                   + "Is the scene's question answered now?\nNO: the question is still open\n"
                   + "YES: what happened plainly settles the question\nAnswer with one word: NO, YES.")
                  "the scene check"

              let clueAsked = Prompts.clueQuestion notebook.Secrets.Head.Clues.Head "in" "beat" [ "YES"; "NO" ]
              Expect.stringStarts clueAsked "Clue: clue-on-the-beach\n" "the clue check names the clue"
              Expect.stringEnds clueAsked "Answer with one word: YES, NO." "in the order asked"

              let hinderAsked = Prompts.hinderQuestion notebook.Clocks.Head "in" "beat" [ "YES"; "NO" ]
              Expect.stringStarts hinderAsked "Plan: clock-name. Its next step: step-two\n" "the plan and its next step"
          }

          test "the new instructions quote no example phrasing" {
              for text in [ Prompts.plotter; Prompts.sceneRule; Prompts.clueRule; Prompts.hinderRule ] do
                  Expect.isFalse (text.Contains "\"") "no quoted phrase to copy (docs/holly-lessons.md)"
                  Expect.isFalse (text.Contains "\r") "no carriage return: built with \\n in code"
          } ]
