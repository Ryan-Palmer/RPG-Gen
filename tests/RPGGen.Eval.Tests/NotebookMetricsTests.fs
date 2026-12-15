/// The DM's notebook marks (#30; docs/evals.md "The DM's notebook"), on hand-built pages after the compass opening.
module RPGGen.Eval.Tests.NotebookMetricsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number narration (plotted: DmNotebook option) : Page =
    { Number = number
      Input = "We look around."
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
      Plotted = plotted
      Cost = None
      Cast = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening (plotted: DmNotebook option) =
    let events = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}")

    { page 0 "The tide hisses over cold sand below the cliffs." plotted with
        Events = events }

let private truth = "Old Tam sank the ferry himself for the salvage money"

let private clue found : Clue =
    { Text = "fresh axe marks on the keel"
      Site = Anywhere "on the shore"
      FoundOn = found }

let private secret (clues: Clue list) earned : Secret =
    { Truth = truth
      Clues = clues
      EarnedOn = earned }

let private clock filled stopped : ProgressClock =
    { Name = "Tam sells the wreck"
      Owner = None
      Steps = [ "word goes out"; "a cart comes"; "the wreck is gone" ]
      Filled = filled
      Every = 2
      Waited = 0
      Stopped = stopped }

let private notebook: DmNotebook =
    { DmNotebook.Empty with
        Secrets = [ secret [ clue None; clue None ] None ]
        Clocks = [ clock 0 false ]
        Scene =
            Some
                { Question = "Why did the ferry sink?"
                  Endings = []
                  Began = 0 } }

[<Tests>]
let tests =
    testList
        "notebook marks"
        [ test "a story played with the notebook off scores nothing" {
              let marks = Metrics.notebookMarks [ opening None; page 1 "A quiet page." None ]

              Expect.equal
                  marks
                  { PlotSteps = 0
                    MissingPlotSteps = 0
                    ScenesAnswered = 0
                    ClockSteps = 0
                    ClocksFilled = 0
                    ClocksStopped = 0
                    Complications = 0
                    CluesFound = 0
                    SecretsEarned = 0
                    Secrets = 0
                    SecretLeakPages = 0
                    SecretLeaks = []
                    NoteEchoPages = 0
                    NoteEchoes = [] }
                  "all zero"
          }

          test "steps, scenes, clocks, clues and secrets are counted from the pages' notebooks" {
              let after1 =
                  { notebook with
                      Secrets = [ secret [ clue (Some 1); clue None ] None ]
                      Clocks = [ clock 1 false ]
                      Pending = [ Meanwhile "word goes out" ] }

              let after3 =
                  { after1 with
                      Secrets = [ secret [ clue (Some 1); clue (Some 3) ] (Some 3) ]
                      Clocks = [ clock 3 false; clock 1 true ]
                      Scene = None
                      Pending = [ SceneOver "Why did the ferry sink?"; Complication(Some "the wreck is gone") ] }

              let pages =
                  [ opening (Some notebook)
                    page 1 "They find axe marks." (Some after1)
                    page 2 "Nothing much." None
                    page 3 "Tam confesses." (Some after3)
                    { page 4 "Steel rings." (Some after3) with
                        Round = Some 1 } ]

              let marks = Metrics.notebookMarks pages
              Expect.equal marks.PlotSteps 4 "the opening, pages 1 and 3, and the round page"
              Expect.equal marks.MissingPlotSteps 1 "page 2"
              Expect.equal marks.ScenesAnswered 1 "on page 3 (the round page's copy is not counted again)"
              Expect.equal marks.Complications 1 "on page 3"
              Expect.equal marks.ClockSteps 4 "3 and 1"
              Expect.equal marks.ClocksFilled 1 "the first"
              Expect.equal marks.ClocksStopped 1 "the second"
              Expect.equal marks.CluesFound 2 "both"
              Expect.equal (marks.SecretsEarned, marks.Secrets) (1, 1) "earned"
          }

          test "a truth told before it is earned is a leak; after, it is not" {
              let told = "Bram mutters that old Tam sank the ferry himself for the salvage, plain as day."

              let earned =
                  { notebook with
                      Secrets = [ secret [ clue (Some 2); clue (Some 2) ] (Some 2) ] }

              let pages =
                  [ opening (Some notebook)
                    page 1 told (Some notebook)
                    page 2 "They find proof at last." (Some earned)
                    page 3 told (Some earned)
                    { page 4 told (Some notebook) with
                        Round = Some 1 } ]

              let marks = Metrics.notebookMarks pages
              Expect.equal marks.SecretLeaks [ 1 ] "page 1 only: page 3 is after the secret was earned"
              Expect.isTrue (Metrics.leaks truth "TAM sank the ferry, himself, for the money") "case and punctuation"
              Expect.isFalse (Metrics.leaks truth "Tam sank a ferry once") "four words are not a copy"
          }

          test "the DM's own lines read out on a page are echoes; a complication and a clue are not" {
              let noted =
                  { notebook with
                      Agendas = Map [ CharacterId "old-tam", "to sell the wreck before anyone asks questions" ]
                      Pending =
                          [ Meanwhile "A buyer's cart rolls down to the old ferry at night."
                            Complication(Some "Tam bars the boathouse door from the inside.") ] }

              let pages =
                  [ opening (Some noted)
                    page 1 "Why did the ferry sink? Bram wonders aloud." (Some noted)
                    page 2 "He means to sell the wreck before anyone asks questions, Mira says." (Some noted)
                    page 3 "Far off, a buyer's cart rolls down to the old ferry at night." (Some noted)
                    page 4 "Tam bars the boathouse door from the inside." (Some noted)
                    page 5 "They find fresh axe marks on the keel." (Some noted)
                    { page 6 "Why did the ferry sink? Steel rings." (Some noted) with
                        Round = Some 1 } ]

              let marks = Metrics.notebookMarks pages

              Expect.equal
                  marks.NoteEchoes
                  [ 1; 2; 3 ]
                  "the scene question, the agenda and the meanwhile step; not the complication, the clue or a round page"

              Expect.equal marks.NoteEchoPages 3 "three pages"
          }

          test "the costs of failed rolls are counted by kind, and a clock step by whether it was filled" {
              let tide: ProgressClock =
                  { Name = "The tide takes the wreck"
                    Owner = None
                    Steps = [ "the hull shifts"; "the mast goes under"; "the wreck is gone" ]
                    Filled = 0
                    Every = 9
                    Waited = 0
                    Stopped = false }

              let start =
                  { DmNotebook.Empty with
                      Clocks = [ tide ] }

              let moved =
                  { start with
                      Clocks = [ { tide with Filled = 1 } ] }

              let pages =
                  [ opening (Some start)
                    { page 1 "The hull shifts." (Some moved) with
                        Cost = Some(ClockStep 0) }
                    // The step after this page was not recorded: named, not filled.
                    { page 2 "The mast leans." None with
                        Cost = Some(ClockStep 0) }
                    { page 3 "Mira slips." None with
                        Cost = Some WorsePosition }
                    { page 4 "The rope parts." None with
                        Cost = Some LostGear }
                    { page 5 "A cart arrives." None with
                        Cost = Some PendingStep }
                    page 6 "A quiet page." None ]

              let expected: Metrics.CostMarks =
                  { Steps = 2
                    StepsFilled = 1
                    PendingSteps = 1
                    Positions = 1
                    Gear = 1 }

              Expect.equal (Metrics.costMarks pages) expected "one of each, and two clock steps"

              let none: Metrics.CostMarks =
                  { Steps = 0
                    StepsFilled = 0
                    PendingSteps = 0
                    Positions = 0
                    Gear = 0 }

              Expect.equal (Metrics.costMarks [ opening None; page 1 "A quiet page." None ]) none "no note, no cost"
          }

          test "what the cost pages took: things, conditions, damage; a page with no cost is not counted" {
              let start = opening None
              let world = Evolve.fold Evolve.empty start.Events
              let who = world.Party.Head
              let carried = world.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy who) |> Seq.toList
              let thing = carried |> List.find _.Kind.IsGear
              let weapon = carried |> List.find _.Kind.IsWeapon
              let hp = world.Characters[who].Hp

              let pages =
                  [ start
                    { page 1 "The lantern breaks and the blade falls." None with
                        Cost = Some LostGear
                        Events =
                            [ ItemDestroyed(thing.Id, "smashed on the rocks")
                              ItemTransferred(weapon.Id, InLocation world.PartyLocation) ] }
                    { page 2 "A slip." None with
                        Cost = Some WorsePosition
                        Events = [ ConditionAdded(who, Prone, None) ] }
                    // No cost on this page: what it does is not the note's doing.
                    { page 3 "A fright." None with
                        Events = [ ConditionAdded(who, Frightened, None) ] }
                    { page 4 "The tide takes the path." None with
                        Cost = Some(ClockStep 0)
                        Events =
                            [ ConditionAdded(who, Prone, None)
                              Damaged(who, 3, Bludgeoning, "the rocks", hp)
                              LifeChanged(who, Down) ] } ]

              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let expected: Metrics.CostHarms =
                  { ItemsDestroyed = 1
                    ItemsDropped = 1
                    KitLost = 1
                    Conditions = 2
                    ConditionRepeats = 1
                    DamagePages = 1
                    Downs = 1
                    PricePages = 2
                    BarePages = 0 }

              Expect.equal (Metrics.costHarms pages worlds) expected "one of each; Prone twice within the window"

              let bare =
                  pages
                  @ [ { page 5 "Nothing but a fact." None with
                          Cost = Some WorsePosition
                          Events = [ FactSet("fenn-is-lost", "Fenn is lost in the fog.") ] } ]

              let after =
                  bare |> List.scan (fun world page -> Evolve.fold world page.Events) Evolve.empty |> List.tail

              let counted = Metrics.costHarms bare after

              Expect.equal
                  (counted.PricePages, counted.BarePages)
                  (3, 1)
                  "a position page that records only a fact is bare"
          } ]
