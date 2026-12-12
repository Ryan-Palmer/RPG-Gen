/// Planted faults (#114; docs/evals.md "Planted faults"): the text changes and the label page's questions.
module RPGGen.Eval.Tests.FaultsTests

open Expecto
open RPGGen.Eval
open RPGGen.Eval.Vision
open RPGGen.Eval.Faults

let private shown (story: string) (attribute: string) (control: bool) =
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

let private portrait (story: string) (planted: string option) =
    { Story = story
      Scenario = "s"
      Character = "mira"
      Name = "Mira"
      Planted =
        planted
        |> Option.map (fun attribute ->
            { Attribute = attribute
              Kind = "colour"
              Changes = []
              Twin = "s-mira-clean" })
      Visual = ""
      Prompt = ""
      Seed = 0UL }

[<Tests>]
let tests =
    testList
        "Faults"
        [ test "a change applies once" {
              let changed =
                  applyChanges "green hooded cloak, dagger at her belt" [ { Find = "green"; Replace = "yellow" } ]

              Expect.equal changed (Ok "yellow hooded cloak, dagger at her belt") "replaced"
          }
          test "a change found twice or not at all is refused" {
              Expect.isError (applyChanges "red hair, red cloak" [ { Find = "red"; Replace = "blue" } ]) "twice"
              Expect.isError (applyChanges "red hair" [ { Find = "green"; Replace = "blue" } ]) "missing"
          }
          test "the label page asks the planted question and two others per planted portrait, never a twin" {
              let attributes = [ "halfling woman"; "freckles"; "green hooded cloak"; "brown leather jerkin" ]

              let questions =
                  [ for story in [ "s-f01"; "s-mira-clean" ] do
                        for attribute in attributes -> shown story attribute false
                    yield shown "s-f01" "silver pendant" true ]

              let set =
                  { Set = "dev"
                    Portraits = [ portrait "s-f01" (Some "green hooded cloak"); portrait "s-mira-clean" None ] }

              let asked = labelQuestions "run" set questions
              Expect.equal asked.Length 3 "one planted and two fillers"
              Expect.all asked (fun question -> question.Item.Story = "s-f01") "twins are not asked"
              Expect.all asked (fun question -> question.Item.Control.IsNone) "no controls"

              Expect.contains (asked |> List.map _.Item.Attribute) "green hooded cloak" "the planted question is asked"

              Expect.all asked (fun question -> question.Owner = "Mira") "named"
          }
          test "the fault page shows no no-count target" {
              let html = PortraitLabels.page "t" "f" None [] (fun index -> $"/image/{index}")

              Expect.isFalse (html.Contains "\"NoTarget\"") "no target in the data"
          }
          test "false yes counts Ryan's no answers the judge passes; the gate needs 15" {
              let answer (p: float) = Some { P = Some p; Count = None }

              let row (ryan: string) (judge: float) (twin: float) =
                  { Portrait = portrait "s-f01" (Some "green hooded cloak")
                    Planted =
                      { Attribute = "green hooded cloak"
                        Kind = "colour"
                        Changes = []
                        Twin = "s-mira-clean" }
                    Ryan = ryan
                    Judge = answer judge
                    Twin = answer twin }

              let rows = [ row "no" 0.9 0.9; row "no" 0.1 0.2; row "yes" 0.9 0.9; row "unsure" 0.9 0.9 ]
              let all = faultFalseYes 0.5 false rows
              Expect.equal (all.Hits, all.Of) (1, 2) "only Ryan's no answers count"
              let twinPasses = faultFalseYes 0.5 true rows
              Expect.equal (twinPasses.Hits, twinPasses.Of) (1, 1) "the second fault's twin fails"
              Expect.equal (faultVerdict (Stats.ratio 0 14)) (Unmeasured 14) "14 no answers are too few"
              Expect.equal (faultVerdict (Stats.ratio 1 15)) Catches "at most 1"
              Expect.equal (faultVerdict (Stats.ratio 2 15)) Unclear "2"
              Expect.equal (faultVerdict (Stats.ratio 3 20)) CannotGate "3 or more"
          }
          test "answers are kept apart per story folder" {
              let line (story: string) (p: float) =
                  { Repeat = 1
                    Question = shown story "green hooded cloak" false
                    P = Some p
                    Count = None
                    Odds = []
                    Errors = []
                    Seconds = 0.0 }

              let answers = majoritiesByStory [ line "s-f01" 0.1; line "s-mira-clean" 0.9 ]

              Expect.equal
                  (answers |> List.map (fun (question, answer) -> question.Story, answer.P))
                  [ "s-f01", Some 0.1; "s-mira-clean", Some 0.9 ]
                  "two answers"
          }
          test "calibrateLines reads answers per story folder (a planted portrait is not merged with its twin)" {
              let source =
                  System.IO.File.ReadAllText(
                      System.IO.Path.Combine(Program.repoRoot, "src", "RPGGen.Eval", "Faults.fs")
                  )

              let body = source.Substring(source.IndexOf "let calibrateLines")
              Expect.stringContains body "majoritiesByStory judged" "per story folder"
              Expect.isFalse (body.Contains "Vision.majorities") "not the cross-draw key"
          } ]
