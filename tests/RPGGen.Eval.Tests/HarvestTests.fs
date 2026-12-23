/// Eval items harvested from play (#229). The stories here are hand-built.
module RPGGen.Eval.Tests.HarvestTests

open System
open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private blank number input events : Page =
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
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = None
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let private opening =
    match Setup.opening Samples.compass with
    | Ok events -> blank 0 "" events
    | Error errors -> failwithf "opening: %A" errors

let private mira = CharacterId "mira"

let private refusedPage number =
    { blank number "Mira lifts the whole cliff." [] with
        Actions =
            [ { Actor = mira
                Intent = "lift the cliff"
                Kind = Impossible "too big" } ]
        Rolls =
            [ Checked(
                  mira,
                  SkillCheck Athletics,
                  15,
                  { Faces = [ 7; 12 ]
                    Kept = 12
                    Modifier = 2
                    Total = 14
                    Advantage = Advantage },
                  false
              ) ]
        Rejected =
            [ { Op = AddLore "the cliff moved"
                Errors = [ "the page said no; leave the AddLore out" ] } ]
        Repaired = true
        Interpreted =
            Some
                { Answer = []
                  Guards =
                    [ { Guard = "refuseAbsent"
                        Asked = 1
                        Fired = 1 } ]
                  Links = None } }

let private quiet number = blank number "We look around." []

let private call number run stage (spoiler: bool) (seconds: int) (question: string) (odds: string) : Store.CallLine =
    { Number = number
      Run = run
      Stage = stage
      Started = DateTimeOffset.UnixEpoch.AddSeconds(float seconds)
      Seconds = 0.1
      Trace = "trace"
      Span = "span"
      Question = Some question
      Odds = Some odds
      Failed = None
      Spoiler = if spoiler then Some true else None }

let private yesNo = "Is a roll needed?\nYES: one\nNO: none\nAnswer with one word: YES, NO."
let private noYes = "Is a roll needed?\nNO: none\nYES: one\nAnswer with one word: NO, YES."

/// Page 2's turn asked one split question; the plot step after it ran later, as a run of its own.
let private calls =
    [ call 2 "turn" "rollcheck" false 1 yesNo "NO 0.45, YES 0.55"
      call 2 "turn" "rollcheck" false 2 noYes "NO 0.40, YES 0.60"
      call 2 "plot" "scenecheck" true 3 yesNo "NO 0.50, YES 0.50" ]

let private pages = [ opening; refusedPage 1; quiet 2; quiet 3 ]

let private header id : StoryHeader =
    { LogVersion = Store.currentLogVersion
      Id = id
      Title = "Test"
      Seed = 1UL
      Created = DateTimeOffset.UnixEpoch
      Parent = None
      Style = None
      Difficulty = None
      Follows = None }

/// The same story as a story folder and as an eval run folder.
let private saved () =
    let storiesRoot = Capture.tempFolder "harvest-stories"
    let root = Store.StoriesRoot storiesRoot
    Expect.isOk (Store.create root (header "tale-s1")) "created"

    for page in pages do
        Expect.isOk (Store.append root "tale-s1" page) "appended"

    let run = Capture.tempFolder "harvest-run"
    let runStories = Store.StoriesRoot(Path.Combine(run, "stories"))
    Expect.isOk (Store.create runStories (header "tale-s1")) "created"

    for page in pages do
        File.AppendAllText(
            Path.Combine(run, "pages.jsonl"),
            Json.serialize
                {| Scenario = "tale"
                   Seed = 1
                   Page = page |}
            + "\n"
        )

    for line in calls do
        Expect.isOk (Store.appendCall root "tale-s1" line) "call"
        Expect.isOk (Store.appendCall runStories "tale-s1" line) "call"

    Path.Combine(storiesRoot, "tale-s1"), run

let private found (folder: string) =
    match Harvest.read folder with
    | Ok sources -> sources, sources |> List.collect (Harvest.candidates Harvest.defaultUncertain)
    | Error error -> failwith error

/// The pages before a harvested page, with each thing a world is folded from: events, an aside, the arc and the notebook.
let private worldPages =
    let start = (Evolve.ofPages [ opening ]).PartyLocation

    let first =
        { refusedPage 1 with
            Events = [ FactSet("tide", "out") ]
            Asides =
                Some
                    [ { Question = "Is the ferry here?"
                        Answer = "No."
                        Requested = []
                        Rejected = []
                        Events = [ LoreAdded "The ferry left at dawn." ] } ]
            Arced = Some [ PlaceJudged(start, true) ]
            Plotted =
                Some
                    { DmNotebook.Empty with
                        Agendas = Map [ mira, "find the bell" ] } }

    let second =
        { refusedPage 2 with
            Events = [ LoreAdded "Only after the harvested page." ] }

    [ opening; first; second ]

[<Tests>]
let tests =
    testList
        "harvest (#229)"
        [ test "a page's rejections, repair, refusal, denial and fired guard are each listed" {
              Expect.equal
                  (Harvest.reasons 0.75 [] (refusedPage 1))
                  [ "rejected"; "repaired"; "refused"; "denied"; "guard:refuseAbsent" ]
                  "reasons"

              Expect.isEmpty (Harvest.reasons 0.75 [] (quiet 2)) "an ordinary page"
          }

          test "a split side question is listed from the turn's run, not the later plot step's" {
              Expect.equal (Harvest.reasons 0.75 calls (quiet 2)) [ "uncertain:rollcheck=0.57" ] "both orders, averaged"
              Expect.isEmpty (Harvest.reasons 0.55 calls (quiet 2)) "under the threshold asked for"
          }

          test "a story folder and an eval run folder give the same candidates" {
              let story, run = saved ()
              let listed folder = [ for candidate in snd (found folder) -> candidate.Page.Number, candidate.Reasons ]
              Expect.equal (listed story) (listed run) "same"
              Expect.equal (listed story |> List.map fst) [ 1; 2 ] "the opening and page 3 are not listed"
          }

          test "an item's world is the world before its page: events, asides, arc and notebook" {
              let sources: Harvest.Source list =
                  [ { Story = "tale-s1"
                      Pages = worldPages
                      Calls = [] } ]

              let candidates = sources |> List.collect (Harvest.candidates 0.75)
              let out = Capture.tempFolder "harvest-world"

              match Harvest.choose sources candidates "2" with
              | Ok chosen -> Harvest.write out (Path.Combine(out, "none")) chosen |> ignore
              | Error error -> failwith error

              let fixture = string (Path.GetFileNameWithoutExtension(Directory.GetFiles out |> Array.exactlyOne))
              let world = Fixtures.worldIn out fixture
              let before = Evolve.ofPages (List.take 2 worldPages)

              Expect.equal world before "the world before page 2"
              Expect.equal world.Lore [ "The ferry left at dawn." ] "the aside, and nothing of page 2"
              Expect.equal world.Facts["tide"] "out" "events"
              Expect.equal world.Notebook.Agendas[mira] "find the bell" "notebook"
              Expect.equal (Map.toList world.Judged |> List.map snd) [ true ] "arc"
              Expect.equal (Fixtures.pagesIn out fixture) (List.take 2 worldPages) "the pages the view reads"
          }

          test "a written item keeps the world before the page, and joins a set only once labelled and committed" {
              let story, _ = saved ()
              let sources, candidates = found story
              let out, committed = Capture.tempFolder "harvest-out", Capture.tempFolder "harvest-committed"

              let chosen =
                  match Harvest.choose sources candidates "2" with
                  | Ok chosen -> chosen
                  | Error error -> failwith error

              Harvest.write out committed chosen |> ignore
              let path = Directory.GetFiles out |> Array.exactlyOne
              let fixture = string (Path.GetFileNameWithoutExtension path)
              let half = PlayItems.halfOf "We look around."

              let set = if half = "tune" then "interpreter-play" else "interpreter-play-confirm"
              let other = if half = "tune" then "interpreter-play-confirm" else "interpreter-play"
              Expect.equal (Labelled.playItems out set) (Some []) "no label yet"

              let labelled = File.ReadAllText(path).Replace("\"label\": \"\"", "\"label\": \"no-roll\"")
              File.WriteAllText(path, labelled)

              let item: Labelled.Item =
                  { Fixture = fixture
                    Input = "We look around."
                    Label = "no-roll" }

              Expect.equal (Labelled.playItems out set) (Some [ item ]) "in its half"
              Expect.equal (Labelled.playItems out other) (Some []) "not in the other"
              Expect.equal (Labelled.load path) [ item ] "the file reads as an Interpreter set"

              let again = Harvest.write out committed chosen
              Expect.stringContains again.Head "left as it is" "never written over"
              Expect.equal (File.ReadAllText path) labelled "the label stays"

              File.Copy(path, Path.Combine(committed, fixture + ".json"))
              let third = Harvest.write out committed chosen
              Expect.stringContains third.Head "already committed" "known"
          }

          test "a written item reads as a Resolver set when its rolls replay, and is Interpreter only when not" {
              let actions =
                  [ { Actor = mira
                      Intent = "climb the cliff"
                      Kind = Check("it may crumble", SkillCheck Athletics, Medium, Normal, None) } ]

              let rolls = (Mechanics.run (Rng.fixedRolls [ 7 ]) (Evolve.ofPages [ opening ]) actions).Rolls

              let written (page: Page) =
                  let out = Capture.tempFolder "harvest-resolver"

                  let candidate: Harvest.Candidate =
                      { Story = "tale-s1"
                        Page = page
                        Before = [ opening ]
                        Reasons = [ "rejected" ] }

                  let said = Harvest.write out (Path.Combine(out, "none")) [ candidate ]
                  let path = Directory.GetFiles out |> Array.exactlyOne
                  said.Head, ResolverSet.load path |> List.exactlyOne

              let said, item =
                  written
                      { blank 1 "Mira climbs the cliff." [] with
                          Actions = actions
                          Rolls = rolls }

              Expect.equal item.Actions actions "actions"
              Expect.equal item.Dice [ 7 ] "d20 faces"
              Expect.isEmpty item.Labels "blank"
              Expect.isFalse (said.Contains "Interpreter only") said

              // No d20 on the page: one die that every draw can take.
              let greet =
                  [ { Actor = mira
                      Intent = "greet"
                      Kind = NoRoll "talk" } ]

              let said, item =
                  written
                      { blank 1 "Mira greets the ferryman." [] with
                          Actions = greet
                          Rolls = (Mechanics.run (Rng.fixedRolls []) (Evolve.ofPages [ opening ]) greet).Rolls }

              Expect.equal item.Dice [ 1 ] "a die"
              Expect.isFalse (said.Contains "Interpreter only") said

              // No actions: the Resolver sets leave it out, and the write line says so.
              let said, item = written (blank 1 "We wait." [])
              Expect.isEmpty item.Actions "no actions"
              Expect.stringContains said "Interpreter only: it has no actions" "said"

              // A refused action beside a roll it cannot have made: rolling again does not give the page's rolls.
              let said, item = written (refusedPage 1)
              Expect.isEmpty item.Actions "no actions"
              Expect.isEmpty item.Dice "no dice"
              Expect.stringContains said "Interpreter only" "said"
          }

          test "the half and the id depend only on the words and what came before" {
              Expect.equal (PlayItems.halfOf "We  look around.") (PlayItems.halfOf "we look around.") "same words"

              let slower =
                  { opening with
                      Timings = Map [ "resolve", 9.0 ] }

              Expect.equal (PlayItems.idOf [ slower ] "x") (PlayItems.idOf [ opening ] "x") "timings do not count"
              Expect.notEqual (PlayItems.idOf [ opening ] "x") (PlayItems.idOf [ opening ] "y") "words do"

              let halves = [ for number in 1..40 -> PlayItems.halfOf $"input {number}" ] |> Set.ofList
              Expect.equal halves (set [ "tune"; "confirm" ]) "both halves are used"
          }

          test "a fight round page and a page that is not listed are refused" {
              let round = { refusedPage 1 with Round = Some 1 }

              let sources: Harvest.Source list =
                  [ { Story = "tale-s1"
                      Pages = [ opening; round ]
                      Calls = [] } ]

              let candidates = sources |> List.collect (Harvest.candidates 0.75)
              Expect.isError (Harvest.choose sources candidates "tale-s1:1") "round"
              Expect.isError (Harvest.choose sources candidates "tale-s1:9") "not listed"
          }

          test "a folder that is neither a story nor a run is an error" {
              Expect.isError (Harvest.read (Capture.tempFolder "harvest-empty")) "empty"
          } ]
