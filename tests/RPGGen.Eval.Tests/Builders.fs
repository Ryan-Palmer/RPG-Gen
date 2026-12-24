/// Values many tests here start from: the compass opening, and a judged portrait of Mira.
module RPGGen.Eval.Tests.Builders

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.Vision
open RPGGen.Eval.Faults

/// The events of the compass story's opening page.
let compass = lazy (Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A"))

/// The judge's question whether Mira's portrait shows `attribute`.
let shown (attribute: string) : Question =
    { Scenario = "s"
      Story = "s"
      Image = "portraits/mira.png"
      Page = None
      Character = Some "mira"
      Name = Some "Mira"
      Attribute = Some attribute
      Control = false
      Kind = Shown
      Asked = []
      Answers = [] }

/// The judge's odds for a question, once.
let judged (question: Question) (p: float) =
    { Repeat = 1
      Question = question
      P = Some p
      Count = None
      Odds = []
      Errors = []
      Seconds = 1.0 }

/// Ryan's answer for an attribute of Mira's portrait.
let labelled (attribute: string) (answer: string) : CalibrationItem =
    { Run = "run"
      Scenario = "s"
      Story = "s"
      Image = "portraits/mira.png"
      Character = "mira"
      Name = "Mira"
      Attribute = attribute
      Answer = answer
      Control = None }

/// Mira's portrait with a planted colour fault, or clean.
let faulty (story: string) (attribute: string option) =
    { Story = story
      Scenario = "s"
      Character = "mira"
      Name = "Mira"
      Planted =
        attribute
        |> Option.map (fun attribute ->
            { Attribute = attribute
              Kind = "colour"
              Changes = []
              Twin = "s-mira-clean" })
      Visual = ""
      Prompt = ""
      Seed = 0UL }
