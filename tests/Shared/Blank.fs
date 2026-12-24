/// Test-only, shared by the test projects: a page on which nothing happened. A test says only what matters to it:
/// `{ Blank.page 3 with Input = "We knock." }`. A new `Page` field is added here, not in every test file.
module RPGGen.Tests.Blank

open RPGGen.Core

let page (number: int) : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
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
      Timings = Map.empty
      Asides = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Cast = None
      Setting = None
      Interpreted = None
      Counter = None
      EndsOn = None }
