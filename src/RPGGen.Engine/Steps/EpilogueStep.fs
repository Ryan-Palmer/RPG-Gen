/// The epilogue as code makes it (#581, docs/design/epilogue.md): who is on it, where and when, its summary and its shot. The
/// Narrator writes the rest, under code's first line.
module RPGGen.Engine.EpilogueStep

open RPGGen.Core

/// The page, with code's line as its narration, and the Narrator's request.
let draft (pages: Page list) (epilogue: Epilogue.Epilogue) : Page * string =
    let before = Evolve.ofPages pages
    let events = Epilogue.events before epilogue
    let after = Evolve.fold before events
    let place = JourneyStep.inside after.Locations[epilogue.Place].Name
    let namesOf part = epilogue.People |> List.filter (fun told -> part told.Part) |> List.map _.Who.Name

    let party =
        after.Party
        |> List.map (fun id -> after.Characters[id])
        |> List.filter (fun hero -> hero.Life <> Dead)
        |> List.map _.Name

    let summary =
        $"Some months later, at {place}, the party heard what had become of {Names.joinAnd (namesOf (fun _ -> true))}."

    { Number = pages.Length
      Input = Epilogue.asked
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
      Cast =
        epilogue.People
        |> List.filter _.Part.IsComes
        |> List.map _.Who.Id
        |> Some
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = summary
      Summary = summary
      Narration = "Some months had gone by."
      Shot =
        Some
            { Shot = $"{Names.joinAnd (party @ namesOf _.IsComes)} sit together at {place}, talking."
              Mood = "at peace" }
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty },
    EpiloguePrompts.request after pages epilogue
