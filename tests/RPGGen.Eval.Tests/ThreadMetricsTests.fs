/// The thread counts (docs/evals.md "Threads"), on hand-built pages.
module RPGGen.Eval.Tests.ThreadMetricsTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private page number narration (plotted: DmNotebook option) (events: Event list) : Page =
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
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = plotted
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = narration
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private secret truth (found: int list) earned : Secret =
    { Truth = truth
      Clues =
        [ for number in found ->
              { Text = "a clue"
                Site = Anywhere "a rumour"
                FoundOn = Some number } ]
      EarnedOn = earned }

let private clock name filled stopped : ProgressClock =
    { Name = name
      Owner = None
      Steps = [ "one"; "two" ]
      Filled = filled
      Every = 2
      Waited = 0
      Stopped = stopped }

let private quest id : Quest =
    { Id = QuestId id
      Title = id
      Goal = "find it"
      Notes = []
      Status = Active }

let private book (secrets: Secret list) (clocks: ProgressClock list) : DmNotebook =
    { DmNotebook.Empty with
        Secrets = secrets
        Clocks = clocks }

[<Tests>]
let tests =
    testList
        "thread marks"
        [ test "a story with no threads scores nothing" {
              let marks =
                  PlotMetrics.threadMarks
                      [ page 0 "Start." None []; page 1 "Quiet." None [] ]
                      [ Evolve.empty; Evolve.empty ]

              Expect.equal marks.ThreadsOpened 0 "opened"
              Expect.equal marks.ThreadsClosed 0 "closed"
          }

          test "secrets, clocks, scenes and quests are counted once each, opened and closed" {
              let first =
                  { book [ secret "tam" [] None ] [ clock "sale" 0 false ] with
                      Scene =
                          Some
                              { Question = "Why?"
                                Endings = []
                                Began = 0 } }

              let second =
                  { book [ secret "tam" [ 2; 3 ] (Some 3) ] [ clock "sale" 2 false; clock "flood" 0 true ] with
                      Scene = None
                      Pending = [ SceneOver "Why?" ] }

              let pages =
                  [ page 0 "Start." (Some first) []
                    page 1 "Axe." None [ QuestStarted(quest "ferry") ]
                    page 2 "Clue." (Some first) [ QuestEnded(QuestId "ferry", Completed "done") ]
                    page 3 "Tam." (Some second) []
                    page 4 "Same." (Some second) [] ]

              let marks = PlotMetrics.threadMarks pages (List.replicate pages.Length Evolve.empty)
              // opened: secret, clock sale, clock flood, scene, quest; closed: secret, sale (filled), flood, scene, quest
              Expect.equal marks.ThreadsOpened 5 "opened"
              Expect.equal marks.ThreadsClosed 5 "closed"
          }

          test "an open thread is opened but not closed" {
              let pages = [ page 0 "Start." (Some(book [ secret "tam" [ 1 ] None ] [])) [] ]
              let marks = PlotMetrics.threadMarks pages (List.replicate pages.Length Evolve.empty)
              Expect.equal (marks.ThreadsOpened, marks.ThreadsClosed) (1, 0) "open"
          } ]

let private worldWith () =
    let compass = Setup.opening Samples.compass |> Result.defaultWith (fun errors -> failtest $"%A{errors}")
    Evolve.fold Evolve.empty compass

/// A thing made after the opening, where the party stands.
let private found (name: string) (kind: ItemKind) : Item =
    { Id = ItemId(name.ToLowerInvariant().Replace(' ', '-'))
      Name = name
      Kind = kind
      Description = ""
      Holder = InLocation((worldWith ()).PartyLocation)
      Quantity = 1
      Tags = Set.empty }

/// Callbacks in a story that names `text` on page 0 and again on page 13, with `items` made after the opening (the
/// compass party's kit: Bram's Longsword, Shield, Breastplate and Lantern; Mira's Rope, Dagger, Shortsword and tools).
let private kitCallbacks (kit: Item list) (items: Item list) (text: string) =
    // The opening with `kit` in Bram's hands too.
    let world =
        Evolve.fold
            (worldWith ())
            (kit
             |> List.map (fun item ->
                 ItemCreated
                     { item with
                         Holder = HeldBy(CharacterId "bram") }))

    let later = Evolve.fold world (items |> List.map ItemCreated)

    let pages =
        [ page 0 $"Mira looks at the {text}." None [] ]
        @ [ for number in 1..12 -> page number "Quiet rain falls." None [] ]
        @ [ page 13 $"Again the {text}." None [] ]

    (PlotMetrics.threadMarks pages (world :: List.replicate (pages.Length - 1) later)).Callbacks

let private gearCallbacks (items: Item list) (text: string) = kitCallbacks [] items text

[<Tests>]
let callbackTests =
    testList
        "callbacks"
        [ test "an old name returning after a gap counts; a name kept in view does not" {
              let world = worldWith ()
              let place = world.Locations.Values |> Seq.head |> _.Name
              let filler = [ for number in 1..12 -> page number "Quiet rain falls." None [] ]

              let pages =
                  [ page 0 $"We stand at {place}." None [] ] @ filler @ [ page 13 $"Back at {place} again." None [] ]

              let marks = PlotMetrics.threadMarks pages (List.replicate pages.Length world)
              Expect.equal marks.Callbacks 1 "page 13 only"

              let kept =
                  pages |> List.map (fun page -> if page.Number = 10 then { page with Narration = place } else page)

              let marks = PlotMetrics.threadMarks kept (List.replicate kept.Length world)
              Expect.equal marks.Callbacks 1 "page 10 is a callback; page 13 sees the name 3 pages back"
          }

          test "ordinary gear is no callback: the opening's kit; a thing found later is (#237)" {
              Expect.equal (gearCallbacks [] "rope") 0 "kit"
              Expect.equal (gearCallbacks [] "lantern") 0 "kit"
              Expect.equal (gearCallbacks [] "longsword") 0 "Bram's kit"
              Expect.equal (gearCallbacks [ found "Silver Locket" Gear ] "silver locket") 1 "a thing found in the story"
          }

          test "a weapon found later is ordinary under its SRD name only: a named blade is a thread (#237 review)" {
              Expect.equal (gearCallbacks [ found "Moonblade" (Weapon "longsword") ] "moonblade") 1 "its own name"
              Expect.equal (gearCallbacks [ found "Warhammer" (Weapon "warhammer") ] "warhammer") 0 "the SRD name"
          }

          test "a kit or SRD name stays ordinary when a plain thing of that name is made later (#237 review)" {
              Expect.equal (gearCallbacks [ found "Rope" Gear ] "rope") 0 "a second Rope: the kit's name"
              Expect.equal (gearCallbacks [ found "Torch" Gear ] "torch") 0 "an SRD gear name"
              Expect.equal (gearCallbacks [ found "Waterlogged Rope" Gear ] "waterlogged rope") 1 "a name of its own"
          }

          test "a treasure in the opening kit is a thread unless its name is an SRD item's (#237 review)" {
              let heirloom = found "Grandmother's Locket" (Treasure 500)
              Expect.equal (kitCallbacks [ heirloom ] [] "grandmother's locket") 1 "an heirloom the plot may turn on"
              Expect.equal (kitCallbacks [ found "Mirror" (Treasure 500) ] [] "mirror") 0 "an SRD gear name"
              Expect.equal (kitCallbacks [ found "Tinderbox" Gear ] [] "tinderbox") 0 "kit gear"
          } ]

[<Tests>]
let unlinkedTests =
    testList
        "longest unlinked run"
        [ test "the longest stretch of pages that move no open thread" {
              let opened = book [ secret "tam" [] None ] [ clock "sale" 0 false ]
              let clued = book [ secret "tam" [ 4 ] None ] [ clock "sale" 0 false ]
              let ticked = book [ secret "tam" [ 4 ] None ] [ clock "sale" 1 false ]

              let pages =
                  [ page 0 "Start." (Some opened) []
                    page 1 "a" (Some opened) []
                    page 2 "b" (Some opened) []
                    page 3 "c" (Some opened) []
                    page 4 "d" (Some clued) []
                    page 5 "e" (Some clued) []
                    { page 6 "round" (Some clued) [] with
                        Round = Some 1 }
                    page 7 "f" (Some ticked) [] ]

              let marks = PlotMetrics.threadMarks pages (List.replicate pages.Length Evolve.empty)
              Expect.equal marks.LongestUnlinkedRun 3 "pages 1 to 3"
          }

          test "a thread opened on the page does not move on it; a quest note does" {
              let pages =
                  [ page 0 "Start." None []
                    page 1 "a" (Some(book [ secret "tam" [ 1 ] None ] [])) [ QuestStarted(quest "ferry") ]
                    page 2 "b" None [ QuestNoted(QuestId "ferry", "a lead") ]
                    page 3 "c" None [] ]

              let marks = PlotMetrics.threadMarks pages (List.replicate pages.Length Evolve.empty)
              Expect.equal marks.LongestUnlinkedRun 1 "page 1 unlinked, 2 moved, 3 unlinked"
          } ]

[<Tests>]
let skipTests =
    testList
        "unlinked run skipping pages"
        [ test "skipped pages neither extend nor break a run" {
              let opened = book [ secret "tam" [] None ] []
              let clued = book [ secret "tam" [ 5 ] None ] []

              let pages =
                  [ page 0 "Start." (Some opened) []
                    page 1 "a" (Some opened) []
                    page 2 "rest" (Some opened) []
                    page 3 "rest" (Some opened) []
                    page 4 "b" (Some opened) []
                    page 5 "c" (Some clued) [] ]

              let worlds = List.replicate pages.Length Evolve.empty
              Expect.equal (PlotMetrics.threadMarks pages worlds).LongestUnlinkedRun 4 "every page counts"

              let marks = PlotMetrics.threadMarksWith (fun page -> page.Narration = "rest") pages worlds
              Expect.equal marks.LongestUnlinkedRun 4 "#235: every page still counts in the run"
              Expect.equal marks.LongestUnlinkedOutsideSafe 2 "outside safe places: pages 1 and 4"
          } ]
