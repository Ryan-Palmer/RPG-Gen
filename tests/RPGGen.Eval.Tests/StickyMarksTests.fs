/// The sticky DC marks (#135; docs/evals.md "Sticky DCs"), on hand-built pages after the compass opening.
module RPGGen.Eval.Tests.StickyMarksTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private chest = ObstacleId "iron-chest"
let private chestLock = SkillCheck SleightOfHand

let private blank number input : Page =
    { Number = number
      Input = input
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = []
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private roll total : D20 =
    { Faces = [ total ]
      Kept = total
      Modifier = 0
      Total = total
      Advantage = Normal }

/// A page on which `actor` picks at the chest's lock: the action as code settled it, and its roll against DC 15.
let private picks number input actor total (timings: (string * float) list) (events: Event list) : Page =
    { blank number input with
        Actions =
            [ { Actor = actor
                Intent = "picks the lock of the iron chest"
                Kind = Check("an old lock", chestLock, Medium, Normal, Some chest) } ]
        Rolls = [ Checked(actor, chestLock, 15, roll total, total >= 15) ]
        Timings = Map.ofList timings
        Events = events }

let private setDc =
    DcSet
        { Against = Thing(ItemId "iron-chest")
          Check = chestLock
          Difficulty = Medium }

/// The compass opening, then an iron chest on the beach (page 1), then the pages given.
let private story (later: Page list) =
    let opening =
        { blank 0 "" with
            Events = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}") }

    let world = Evolve.fold Evolve.empty opening.Events

    let _, found, _ =
        Decide.applyOps
            { Rng = Rng.fixedRolls [ 4 ]
              AttackedThisPage = Set.empty
              Denials = None
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }
            world
            [ CreateItem
                  { Name = "Iron Chest"
                    Description = "a rusted sea chest"
                    Category = ItemCategory.Gear
                    SrdKey = None
                    ValueCp = None
                    Destination = Destination "here"
                    Quantity = 1 } ]

    let pages =
        opening
        :: { blank 1 "We look around." with
               Events = found }
        :: later

    let worlds =
        pages |> List.scan (fun before page -> Evolve.fold before page.Events) Evolve.empty |> List.tail

    PlotMetrics.stickyMarks pages worlds

[<Tests>]
let tests =
    testList
        "sticky DC marks (#135)"
        [ test "a story with no check against anything counts nothing" {
              let marks = story [ blank 2 "Mira looks at the iron chest."; blank 3 "We walk along the beach." ]

              Expect.equal
                  marks
                  { TargetQuestions = 0
                    AgainstChecks = 0
                    TiedThings = 0
                    TiedWays = 0
                    TiedPlaces = 0
                    TiedPeople = 0
                    DcsSet = 0
                    DcsKept = 0
                    DcsChanged = 0
                    DcsForgotten = 0
                    Retries = 0 }
                  "no question, no DC"
          }

          test "set, kept, changed, forgotten and retries are counted from the pages" {
              let marks =
                  story
                      [ picks 2 "Mira picks the lock of the iron chest." miraId 9 [ "targetasked", 1.0 ] [ setDc ]
                        // The chest holds a DC now: the retry keeps it.
                        picks 3 "Mira tries again." miraId 12 [ "targetasked", 1.0; "dckept", 1.0; "dcchanged", 1.0 ] []
                        picks
                            4
                            "Bram has a go."
                            bramId
                            17
                            [ "targetasked", 1.0; "dckept", 1.0; "dcchanged", 0.0 ]
                            [ TagSet(Item(ItemId "iron-chest"), "open"); DcsForgotten(Thing(ItemId "iron-chest")) ]
                        blank 5 "We rest a moment." ]

              Expect.equal
                  marks
                  { TargetQuestions = 3
                    AgainstChecks = 3
                    TiedThings = 3
                    TiedWays = 0
                    TiedPlaces = 0
                    TiedPeople = 0
                    DcsSet = 1
                    DcsKept = 2
                    DcsChanged = 1
                    DcsForgotten = 1
                    Retries = 1 }
                  "Mira's second try is the one retry; Bram had not failed"
          } ]
