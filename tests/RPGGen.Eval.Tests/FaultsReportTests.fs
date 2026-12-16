/// Planted faults (#114) after judging: Ryan's answer and the judge's per planted question, the report lines, and the
/// frozen set (it reads, and planting it again from the frozen pages gives the same portraits).
module RPGGen.Eval.Tests.FaultsReportTests

open System.IO
open Expecto
open RPGGen.Eval
open RPGGen.Eval.Vision
open RPGGen.Eval.Faults

let private question (story: string) (attribute: string) (control: bool) =
    { Scenario = "s"
      Story = story
      Image = "portraits/mira.png"
      Page = None
      Character = Some "mira"
      Name = Some "Mira"
      Attribute = Some attribute
      Control = control
      Kind = Shown
      Asked = []
      Answers = [] }

let private planted (story: string) (attribute: string) =
    { Story = story
      Scenario = "s"
      Character = "mira"
      Name = "Mira"
      Planted =
        Some
            { Attribute = attribute
              Kind = "colour"
              Changes = []
              Twin = "s-mira-clean" }
      Visual = ""
      Prompt = ""
      Seed = 0UL }

let private item (story: string) (attribute: string) (answer: string) (control: bool option) =
    { Run = "run"
      Scenario = "s"
      Story = story
      Image = "portraits/mira.png"
      Character = "mira"
      Name = "Mira"
      Attribute = attribute
      Answer = answer
      Control = control }

let private answer (p: float) = { P = Some p; Count = None }
let private noAnswer = { P = None; Count = None }

let private set =
    { Set = "dev"
      Portraits =
        [ planted "s-f01" "green hooded cloak"
          planted "s-f02" "freckles"
          { planted "s-mira-clean" "" with
              Planted = None } ] }

let private items =
    [ item "s-f01" "green hooded cloak" " No " None
      item "s-f02" "freckles" "yes" (Some true)
      item "s-f01" "freckles" "yes" None ]

/// The first answers a planted question may not take: a control, an unanswered one, and one about a page.
let private answers =
    [ question "s-f01" "green hooded cloak" true, answer 0.1
      question "s-f01" "green hooded cloak" false, noAnswer
      { question "s-f01" "green hooded cloak" false with
          Page = Some 2 },
      answer 0.2
      question "s-f01" "green hooded cloak" false, answer 0.8
      question "s-mira-clean" "green hooded cloak" false, answer 0.9
      question "s-f01" "freckles" false, answer 0.7 ]

[<Tests>]
let tests =
    testList
        "faults report"
        [ test "a planted row takes Ryan's non-control answer and the judge's answered portrait question" {
              let rows = plantedRows set items answers
              Expect.equal (rows |> List.map _.Portrait.Story) [ "s-f01"; "s-f02" ] "planted portraits only"
              let first, second = rows[0], rows[1]
              Expect.equal first.Ryan "no" "trimmed and lower case"
              Expect.equal (first.Judge |> Option.bind _.P) (Some 0.8) "not the control, unanswered or page question"
              Expect.equal (first.Twin |> Option.bind _.P) (Some 0.9) "the clean twin's answer"
              Expect.equal second.Ryan "" "a control item is not Ryan's answer"
              Expect.isNone second.Judge "never asked"
              Expect.isNone second.Twin "the twin was not asked about freckles"
          }

          test "the report counts Ryan's answers, gives false yes, and the verdict waits for 15 no answers" {
              let lines = reportLines set items answers

              Expect.contains
                  lines
                  "Planted faults: 2 planted questions; Ryan yes 0 (fault not drawn), no 1, unsure 0, unanswered 1."
                  "counts"

              let atHalf = Stats.format (Stats.ratio 1 1)

              Expect.contains
                  lines
                  $"FaultFalseYes at 0.50: {atHalf}; on faults whose clean twin passes: {atHalf}."
                  "the judge passed the one fault Ryan said was not drawn"

              Expect.contains lines $"TwinPass (planted attribute on the clean twin, 0.50): {atHalf}." "twin passes"

              Expect.equal
                  (List.last lines)
                  "Verdict: still unmeasured: Ryan said no on 1 planted questions, 15 needed."
                  "unmeasured"

              let perQuestion = lines |> List.filter (fun line -> line.StartsWith "  s-f0")
              Expect.equal perQuestion.Length 2 "one line per planted question"
              Expect.stringContains perQuestion[0] "Ryan no     fault 0.800  twin 0.900" "with the judge's odds"
              Expect.stringContains perQuestion[1] "Ryan -      fault -  twin -" "unanswered"

              Expect.equal
                  (lines |> List.filter (fun line -> line.StartsWith "  t ")).Length
                  thresholdGrid.Length
                  "one line per threshold"
          }

          test "a missing set file is an error" {
              Expect.isError (readSet (Path.Combine(Path.GetTempPath(), "no-such-faults.json"))) "missing"
          }

          test "the frozen set reads; every planted portrait's twin is in it" {
              let faults = readSet (setFile Program.repoRoot) |> Result.defaultWith failwith
              let stories = faults.Portraits |> List.map _.Story |> Set.ofList

              for portrait in faults.Portraits do
                  portrait.Planted
                  |> Option.iter (fun planted ->
                      Expect.isTrue (stories.Contains planted.Twin) $"{portrait.Story}: twin {planted.Twin} is drawn")
          }

          test "planting the frozen specs again from the frozen pages gives the frozen portraits" {
              let faults = readSet (setFile Program.repoRoot) |> Result.defaultWith failwith

              let stories =
                  Images.storiesOf Program.repoRoot (Images.FrozenSet faults.Set) |> Result.defaultWith failwith

              let specs =
                  faults.Portraits
                  |> List.choose (fun portrait ->
                      portrait.Planted
                      |> Option.map (fun planted ->
                          { Tag = portrait.Story.Substring(portrait.Scenario.Length + 1)
                            Scenario = portrait.Scenario
                            Character = portrait.Character
                            Attribute = planted.Attribute
                            Kind = planted.Kind
                            Changes = planted.Changes |> List.map (fun change -> change.Find, change.Replace) }))

              let replanted = plant faults.Set stories specs |> Result.defaultWith failwith

              // What planting decides. The prompt and seed are frozen as drawn, so a later portrait prompt may differ.
              let decided (set: FaultSet) =
                  set.Set,
                  set.Portraits
                  |> List.map (fun portrait ->
                      portrait.Story,
                      portrait.Scenario,
                      portrait.Character,
                      portrait.Name,
                      portrait.Planted,
                      portrait.Visual)

              Expect.equal (decided replanted) (decided faults) "same stories, characters, faults and visuals"
          }

          test "a spec whose attribute is not on the checklist, or whose change misses, is refused" {
              let faults = readSet (setFile Program.repoRoot) |> Result.defaultWith failwith

              let stories =
                  Images.storiesOf Program.repoRoot (Images.FrozenSet faults.Set) |> Result.defaultWith failwith

              let first = faults.Portraits |> List.find _.Planted.IsSome
              let frozen = first.Planted.Value

              let spec =
                  { Tag = "f99"
                    Scenario = first.Scenario
                    Character = first.Character
                    Attribute = frozen.Attribute
                    Kind = frozen.Kind
                    Changes = frozen.Changes |> List.map (fun change -> change.Find, change.Replace) }

              Expect.isOk (plant "dev" stories [ spec ]) "the frozen spec plants"
              Expect.isError (plant "dev" stories [ { spec with Attribute = "a purple hat" } ]) "not on the checklist"

              Expect.isError
                  (plant
                      "dev"
                      stories
                      [ { spec with
                            Changes = [ "no such words", "x" ] } ])
                  "change misses"

              Expect.isError (plant "dev" stories [ { spec with Changes = [] } ]) "the attribute is still there"
              Expect.isError (plant "dev" stories [ { spec with Tag = "F 99" } ]) "a bad folder name"
              Expect.isError (plant "dev" stories [ { spec with Scenario = "nowhere" } ]) "no such scenario"
              Expect.isError (plant "dev" stories [ { spec with Character = "nobody" } ]) "no such character"
              Expect.isError (plant "dev" stories [ spec; spec ]) "two portraits share a folder"
          } ]

[<Tests>]
let calibrateLinesTests =
    testList
        "faults calibrate lines"
        [ test "a fault run's lines come from its set, its judged answers per story folder and Ryan's answers for it" {
              let root = Capture.tempFolder "faults-lines"
              Directory.CreateDirectory(Path.Combine(root, "evals", "images")) |> ignore
              let run = "20991231-000000-faults"
              let folder = Path.Combine(root, run)
              Directory.CreateDirectory folder |> ignore
              File.WriteAllText(Path.Combine(folder, "story.json"), "{}")
              File.WriteAllText(runSetFile folder, RPGGen.Engine.Json.serialize set)

              let judgedLine (story: string) (attribute: string) (p: float) =
                  { Repeat = 1
                    Question = question story attribute false
                    P = Some p
                    Count = None
                    Odds = []
                    Errors = []
                    Seconds = 1.0 }
                  |> RPGGen.Engine.Json.serialize

              File.WriteAllLines(
                  Images.judgedFile folder None,
                  [ judgedLine "s-f01" "green hooded cloak" 0.8; judgedLine "s-mira-clean" "green hooded cloak" 0.9 ]
              )

              let ryan =
                  [ { item "s-f01" "green hooded cloak" "no" None with
                        Run = run } ]

              File.WriteAllText(Images.calibrationFile root, RPGGen.Engine.Json.serialize ryan)

              let lines = calibrateLines root folder None |> Result.defaultWith failwith

              Expect.contains
                  lines
                  "Planted faults: 2 planted questions; Ryan yes 0 (fault not drawn), no 1, unsure 0, unanswered 1."
                  "Ryan's answer for this run"

              let perQuestion = lines |> List.filter (fun line -> line.StartsWith "  s-f01")
              Expect.stringContains perQuestion.Head "fault 0.800  twin 0.900" "the fault and its twin kept apart"
          }

          test "a folder with no fault set is an error" {
              let folder = Capture.tempFolder "faults-lines"
              Expect.isError (calibrateLines folder folder None) "no faults.json"
          } ]
