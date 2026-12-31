/// The same act tried again is never harder (docs/design/same-dc.md).
module RPGGen.Core.Tests.RetriedTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private d20: D20 =
    { Faces = [ 3 ]
      Kept = 3
      Modifier = 0
      Total = 3
      Advantage = Normal }

let private check actor intent kind difficulty : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = Check("", kind, difficulty, Normal, None) }

/// A page where these checks were rolled, each against its own difficulty.
let private page number (actions: PlannedAction list) events : Page =
    { Number = number
      Input = ""
      Actions = actions
      Rolls =
        actions
        |> List.choose (fun action ->
            match action.Kind with
            | Check(_, kind, difficulty, _, _) -> Some(Checked(action.Actor, kind, Rules.dc difficulty, d20, false))
            | _ -> None)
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
      Events = events
      Beat = ""
      Summary = ""
      Narration = $"page {number}"
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening = page 0 [] setupEvents

/// What the act is rolled at after these pages.
let private pickAt story pages act =
    let pages = opening :: pages

    match Retried.settle story pages (Evolve.ofPages pages) [ act ] with
    | [ { Kind = Check(_, _, difficulty, _, _) } ] -> difficulty
    | other -> failtestf "one check: %A" other

let private pick = pickAt None
let private athletics = SkillCheck Athletics
let private climb who = check who "climbs the steep rails of the incline" athletics
let private again who = check who "climbs the steep rails to reach the derailed cart" athletics

let private dig =
    check mira "digs through the wreckage and the blue dust to find what lies beneath" (SkillCheck Investigation) Medium

[<Tests>]
let tests =
    testList
        "an act tried again"
        [ test "is no harder than it was, whoever tries" {
              Expect.equal (pick [ page 1 [ climb mira Medium ] [] ] (again mira Hard)) Medium "the same climb"
              Expect.equal (pick [ page 1 [ climb mira Medium ] [] ] (again bram Hard)) Medium "and for Bram"

              Expect.equal
                  (pick [ page 1 [ climb mira Easy ] []; page 2 [ again mira Medium ] [] ] (again mira Hard))
                  Easy
                  "the first"

              let search =
                  check
                      mira
                      "searches the stones and the blue dust of the wreckage all afternoon"
                      (SkillCheck Perception)
                      Hard

              Expect.equal (pick [ page 1 [ dig ] [] ] search) Medium "with the near skill"
          }

          test "is a new act once it was won" {
              let won =
                  { page 1 [ climb mira Medium ] [] with
                      Rolls = [ Checked(mira, athletics, 15, d20, true) ] }

              Expect.equal (pick [ won ] (again mira Hard)) Hard "they got up there"
          }

          test "may be easier" {
              Expect.equal (pick [ page 1 [ climb mira Hard ] [] ] (again mira Easy)) Easy "a better way"
          }

          test "is another act with other words, another skill or another place" {
              let before = [ page 1 [ climb mira Medium ] [] ]

              Expect.equal
                  (pick before (check mira "heaves the great bell from its frame" athletics Hard))
                  Hard
                  "another task"

              Expect.equal
                  (pick before (check mira "climbs the steep rails" (SkillCheck Acrobatics) Hard))
                  Hard
                  "another skill"

              let cave = LocationId "ledge-cave"

              Expect.equal
                  (pick [ page 1 [ climb mira Medium ] [ PartyMoved(cave, [ mira; bram ]) ] ] (again mira Hard))
                  Hard
                  "elsewhere"
          }

          test "is judged anew once the place has changed" {
              let changed = DescriptionUpdated(EntityRef.Location(LocationId "cliff-foot"), "Under a foot of ice.")
              Expect.equal (pick [ page 1 [ climb mira Medium ] [ changed ] ] (again mira Hard)) Hard "ice on it"
          }

          test "against people is new each time" {
              let asks difficulty = check mira "asks Old Tam about the silver bell" (SkillCheck Persuasion) difficulty
              Expect.equal (pick [ page 1 [ asks Easy ] [] ] (asks Medium)) Medium "Ryan, 11 December"
          }

          test "in a gentle story takes the story's own step once" {
              // A Medium climb was rolled at 10 there.
              let rolled =
                  { page 1 [ climb mira Medium ] [] with
                      Rolls = [ Checked(mira, athletics, 10, d20, false) ] }

              Expect.equal (pickAt (Some StoryDifficulty.Gentle) [ rolled ] (again mira Hard)) Medium "10 again, not 5"
          }

          test "that was easy is still rolled" {
              let easy =
                  { page 1 [ climb mira Easy ] [] with
                      Rolls = [ Checked(mira, athletics, 5, d20, false) ] }

              Expect.equal (pick [ easy ] (again mira Hard)) Easy "never very easy, which has no roll"
          } ]
