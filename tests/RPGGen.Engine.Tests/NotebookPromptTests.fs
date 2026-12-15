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
      Cost = None
      Cast = None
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

          test "the note holds the scene, one clue here and what the people here want; never an unearned truth" {
              let note = Prompts.notebookNote (withNotebook notebook) (pages 2)
              Expect.stringStarts note "\n\nDM NOTES" "a per-request note after the request"

              Expect.stringContains
                  note
                  "scene-question? It can end: ending-good; ending-bad."
                  "the scene and its endings"

              Expect.stringContains note "- clue-on-the-beach (at Cliff Foot)" "the clue at the party's place"
              Expect.isFalse (note.Contains "clue-tam-carries") "one clue of a secret at a time"
              Expect.isFalse (note.Contains "clue-in-the-mill") "a clue somewhere else is not on offer"
              Expect.stringContains note "- Old Tam [old-tam]: agenda-of-tam" "what Tam wants"
              Expect.isFalse (note.Contains "agenda-of-the-absent") "an absent person's agenda is not shown"
              Expect.isFalse (note.Contains "hidden-truth-of-the-ferry") "the truth is withheld until it is earned"
              Expect.isFalse (note.Contains "step-") "a clock's steps to come are not shown"
              Expect.isFalse (note.Contains "has run") "a young scene gets no push"
          }

          test "after a find the secret rests for a page, then offers its next clue within reach" {
              let found =
                  { notebook with
                      Secrets =
                          [ { notebook.Secrets.Head with
                                Clues =
                                    { notebook.Secrets.Head.Clues.Head with
                                        FoundOn = Some 2 }
                                    :: notebook.Secrets.Head.Clues.Tail } ] }

              // `pages 3` are pages 0 to 2: the note is for page 3, the page after the find.
              let resting = Prompts.notebookNote (withNotebook found) (pages 3)
              Expect.isFalse (resting.Contains "CLUES THE PARTY CAN FIND") "no clue on the page after a find"
              let next = Prompts.notebookNote (withNotebook found) (pages 4)
              Expect.stringContains next "- clue-tam-carries (with Old Tam)" "then the clue with a person present"
              Expect.isFalse (next.Contains "clue-on-the-beach") "the found clue is not offered again"
              Expect.isFalse (next.Contains "clue-in-the-mill") "nor the one out of reach"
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

          test "the fail-forward note is added only when code named a cost" {
              let state = withNotebook notebook
              let failure = [ roll mira false ]
              Expect.equal (Prompts.failNote state (pages 1) failure None) "" "no cost: the request is byte-identical"

              Expect.equal
                  (Prompts.failNote state (pages 1) failure (Some WorsePosition))
                  "\n\nA ROLL FAILED. The failure stands, and it costs the party this: POSITION. Whoever failed ends up in a worse position than before. Record it with AddCondition on them, or with SetFact when no condition fits. This failure does not bring a new enemy. Do not leave things as they were, and do not close the way forward."
                  "the position note, word for word as in round 2"

              // The cost the pipeline hands over is the one Core names from the state before the page.
              let failed = Notebook.failCost (withNotebook notebook) (pages 1) [ roll mira false ]
              Expect.equal failed (Some(ClockStep 0)) "the first failure moves the clock"

              Expect.stringContains
                  (Prompts.failNote state (pages 1) failure failed)
                  "this happens: step-two."
                  "and its note names it"

              Expect.equal (Notebook.failCost (withNotebook notebook) (pages 1) [ roll mira true ]) None "a pass"
              Expect.equal (Notebook.failCost (withNotebook notebook) (pages 1) [ roll tam false ]) None "not the party"
          }

          test "the fail-forward note gives a step its own words, and position and gear their ops" {
              let state = withNotebook notebook
              let failure = [ roll mira false ]
              let note = Prompts.failNote state (pages 1) failure
              let step = note (Some(ClockStep 0))
              Expect.stringContains step "SOMETHING ELSE MOVES." "the step cost"

              Expect.stringContains
                  step
                  "this happens: step-two. It happens on this page, in front of the party, and it catches whoever failed, who ends up in a worse position because of it."
                  "the clock's next step, ended, and its price (round 4)"

              Expect.stringContains step "Record that with AddCondition on them" "the price has its op"
              Expect.stringContains step "Add no enemy that it does not name." "the step may name one; nothing else"
              Expect.isFalse (step.Contains "does not bring a new enemy") "which the calm line would contradict"
              Expect.isFalse (step.Contains "step-three") "never the clock's last step, nor any other"
              Expect.isFalse (step.Contains "clock-name") "the clock's name is the DM's"

              let stalled =
                  { notebook with
                      Pending = [ Complication(Some "stalled-step!") ] }

              Expect.stringContains
                  (Prompts.failNote (withNotebook stalled) (pages 1) failure (Some PendingStep))
                  "this happens: stalled-step! It happens"
                  "the pending complication's step, which ends itself"

              let position = note (Some WorsePosition)
              let gear = note (Some LostGear)
              Expect.stringContains position "POSITION." "position"
              Expect.stringContains gear "GEAR." "gear"

              // The things a gear cost may take are code's choice, each with its owner and its id.
              let offered = Notebook.costItems state (pages 1) failure
              Expect.isNonEmpty offered "the compass party carries plain gear"

              for item in offered do
                  Expect.stringContains gear $"{item.Name} [{Id.item item.Id}]" "each thing on offer, with its id"

              Expect.stringContains gear "It is not destroyed." "a drop or a mark, never a loss for good"
              Expect.isFalse (gear.Contains "DestroyItem") "the op that round 3 used is not named"
              Expect.isFalse (position.Contains "Choose a condition other than") "no cost page yet: nothing is worn"

              for calm in [ position; gear ] do
                  Expect.stringContains calm "This failure does not bring a new enemy." "no enemy on these"

              for note in [ step; position; gear ] do
                  Expect.stringStarts note "\n\nA ROLL FAILED. The failure stands" "the same opening"
                  Expect.stringEnds note "do not close the way forward." "the same close"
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

          test
              "the plotter's notebook does not grow with the story: finished entries are one line, the newest only (#164)" {
              let line (label: string) = label.PadRight(Notebook.maxLine, 'x')

              let earnedOn (page: int) : Secret =
                  { Truth = line $"earned-truth-%04d{page}"
                    Clues = [ clue (line $"old-clue-%04d{page}") (AtPlace mill) ]
                    EarnedOn = Some page }

              let openSecret (label: string) : Secret =
                  { Truth = line $"open-truth-{label}"
                    Clues =
                      [ for index in 1 .. Notebook.maxClues -> clue (line $"open-clue-{label}-{index}") (WithPerson tam) ]
                    EarnedOn = None }

              let clockOf (label: string) (filled: int) : ProgressClock =
                  { Name = line label
                    Owner = Some tam
                    Steps = [ for index in 1 .. Notebook.maxSteps -> line $"{label}-step-{index}" ]
                    Filled = filled
                    Every = 3
                    Waited = 0
                    Stopped = false }

              let long (finished: int) : DmNotebook =
                  { notebook with
                      Secrets = [ for page in 1..finished -> earnedOn page ] @ [ openSecret "a"; openSecret "b" ]
                      Clocks =
                          [ for index in 1..finished -> clockOf $"done-clock-%04d{index}" Notebook.maxSteps ]
                          @ [ { clockOf "stopped-clock" 1 with
                                  Stopped = true }
                              clockOf "running-clock-a" 1
                              clockOf "running-clock-b" 0 ]
                      Agendas = Map [ tam, line "agenda-of-tam" ]
                      Scene =
                          Some
                              { Question = line "scene-question"
                                Endings = [ for index in 1 .. Notebook.maxEndings -> line $"ending-{index}" ]
                                Began = 0 } }

              let text finished = Prompts.notebookText (withNotebook (long finished))
              let short, grown = text 400, text 900

              Expect.equal grown.Length short.Length "more than twice the history, the same length"
              Expect.isLessThan grown.Length 12000 "and under 12,000 characters with every line at its longest"

              Expect.stringContains grown "- open-truth-a" "an open secret"
              Expect.stringContains grown "  clue: open-clue-b-3" "with its clues"
              Expect.stringContains grown "- running-clock-a" "a running clock"
              Expect.stringContains grown "  6. running-clock-b-step-6" "with its steps"

              Expect.stringContains grown "- earned-truth-0900" "the newest earned secret"
              Expect.stringContains grown "- earned-truth-0898" "the third newest"
              Expect.isFalse (grown.Contains "earned-truth-0897") "not the fourth"
              Expect.isFalse (grown.Contains "old-clue-") "an earned secret's clues are not repeated"
              Expect.stringContains grown "(known to the party since page 900)" "when it was earned"

              Expect.stringContains grown "- stopped-clock" "a stopped clock, one line"
              Expect.stringContains grown ", Old Tam's (stopped)" "marked stopped"
              Expect.stringContains grown "- done-clock-0900" "the newest done clock"
              Expect.stringContains grown $"""(done: {line "done-clock-0900-step-6"})""" "with its outcome"
              Expect.isFalse (grown.Contains "done-clock-0900-step-5") "and no other step"
              Expect.isFalse (grown.Contains "done-clock-0898") "the stopped clock and two done ones: three"
          }

          test "the side questions give the fact, the player's words and the beat, with YES and NO in the order asked" {
              let scene = notebook.Scene.Value
              let asked = Prompts.sceneQuestion scene "We open the door." "The door swings wide." [ "NO"; "YES" ]

              Expect.equal
                  asked
                  ("Scene question: scene-question?\nThe player wrote: We open the door.\nWhat happened: The door swings wide.\n"
                   + "Is the scene's question answered now?\nNO: the question is still open\n"
                   + "YES: what happened plainly settles the question\nAnswer with one word: NO, YES.")
                  "the scene check (its endings are not shown: measured worse, 12 Dec)"

              let clueAsked = Prompts.clueQuestion notebook.Secrets.Head.Clues.Head "in" "beat" [ "YES"; "NO" ]
              Expect.stringStarts clueAsked "Clue: clue-on-the-beach\n" "the clue check names the clue"
              Expect.stringEnds clueAsked "Answer with one word: YES, NO." "in the order asked"

              let hinderAsked = Prompts.hinderQuestion notebook.Clocks.Head "in" "beat" [ "YES"; "NO" ]
              Expect.stringStarts hinderAsked "Plan: clock-name. Its next step: step-two\n" "the plan and its next step"
          }

          test "the fit question gives the beat and the SRD's text of the condition, and nothing else (round 5)" {
              let rule = Prompts.fitRule Prone

              Expect.stringContains
                  rule
                  "The Prone condition, by the rules: Your only movement options are to crawl"
                  "the SRD's text"

              Expect.isFalse (rule.Contains "Poisoned") "of that condition only"

              Expect.equal
                  (Prompts.fitQuestion "Bram" Prone "A wave knocks Bram down." [ "NO"; "YES" ])
                  ("What happened: A wave knocks Bram down.\nAfter this, is Bram Prone?\n"
                   + "NO: what happened does not leave Bram Prone\nYES: what happened leaves Bram Prone\n"
                   + "Answer with one word: NO, YES.")
                  "the beat, the question and the two answers in the order asked: no state, no story, no player's words"

              for condition in
                  [ Blinded
                    Charmed
                    Deafened
                    Frightened
                    Grappled
                    Incapacitated
                    Invisible
                    Paralyzed
                    Petrified
                    Poisoned
                    Prone
                    Restrained
                    Stunned
                    Unconscious ] do
                  Expect.isNotEmpty (Srd.conditionRule condition) $"the SRD has a text for {condition}"
          }

          test "the new instructions quote no example phrasing" {
              let fixed' =
                  [ Prompts.failCostWords None [] [] WorsePosition
                    Prompts.failCostWords None [] [ Prone; Frightened ] WorsePosition
                    Prompts.failCostWords None [ "thing-one [id-one]"; "thing-two [id-two]" ] [] LostGear ]

              let step = Prompts.failCostWords (Some "step-words") [] [] (ClockStep 0)

              for words in fixed' do
                  Expect.isFalse (words.Contains ":") "a cost is a definition and its ops: no list of sample outcomes"

              Expect.stringContains
                  fixed'[1]
                  "when no condition fits. Choose a condition other than Prone or Frightened, which earlier failures gave. This failure"
                  "the worn conditions are named, in the order given"

              Expect.stringContains
                  (Prompts.failCostWords None [] [ Prone ] WorsePosition)
                  "Choose a condition other than Prone, which an earlier failure gave."
                  "one worn condition"

              Expect.stringContains fixed'[2] "the thing is thing-one [id-one] or thing-two [id-two]." "the things"

              Expect.equal
                  (Prompts.failCostWords None [] [] LostGear)
                  fixed'[0]
                  "gear with nothing to name is position (Notebook.failCost never asks for it)"

              Expect.equal
                  (step.Replace("this happens: step-words.", "").Contains ":")
                  false
                  "the step cost's one colon brings the step, which the plotter wrote for this story"

              let costs = step :: fixed'
              Expect.equal (List.distinct costs).Length 4 "each cost with its own words"

              for text in [ Prompts.plotter; Prompts.sceneRule; Prompts.clueRule; Prompts.hinderRule ] @ costs do
                  Expect.isFalse (text.Contains "\"") "no quoted phrase to copy (docs/holly-lessons.md)"
                  Expect.isFalse (text.Contains "\r") "no carriage return: built with \\n in code"
          } ]
