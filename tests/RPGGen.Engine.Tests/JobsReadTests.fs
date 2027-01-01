/// Side jobs read as a whole (docs/design/jobs-read.md): the ends that no saved story has played.
module RPGGen.Engine.Tests.JobsReadTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private wend = CharacterId "wend"
let private orra = CharacterId "orra"
let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private opened = Evolve.fold Evolve.empty setup
let private town = opened.PartyLocation
let private kiln = LocationId "the-kiln"
let private quest = QuestId "the-stamp"

let private someone id name place =
    { opened.Characters[mira] with
        Id = id
        Name = name
        Kind = NonPlayer
        Concept = "a potter"
        Visual = "a potter"
        Description = "A potter."
        Attitude = Indifferent
        Purse = 0
        Location = place }

let private stamp: Item =
    { (opened.Items.Values |> Seq.head) with
        Id = ItemId "stamp"
        Name = "a wooden owl stamp"
        Holder = HeldBy orra }

/// `fetch`: the stamp is to be brought to Wend. Else the kiln is to be lit again, which is done there. The pay is 5 gold.
let private job fetch : Hook =
    { Key = HookKey "h1"
      Title = "The Stamp"
      Goal = "Go to the kiln and see to it."
      Holder = ContactPerson wend
      Pay = Small
      Taken = None
      Place =
        Some
            { At = kiln
              Why = "Wend needs it."
              Done = if fetch then "the party has brought Wend the owl stamp" else "the kiln is lit again"
              Wants = [ orra, "To keep the kiln cold." ]
              Really = "The owls are a map."
              Against = orra
              Stood = false
              Doubted = false
              Told = true
              Carried = None
              Fetch = (if fetch then Some JustBring else None)
              Thing = Some stamp.Id
              Shown = "Nine clay owls stand on the shelf."
              InView = true } }

let private page number events : Page =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = $"Page {number}." }

/// Wend has told the job, and nobody has taken it.
let private told fetch =
    page
        0
        (setup
         @ [ LocationCreated
                 { opened.Locations[town] with
                     Id = kiln
                     Name = "The Kiln"
                     Exits = [] }
             CharacterCreated(someone wend "Wend" town)
             CharacterCreated
                 { someone orra "Orra" kiln with
                     Purse = 20 }
             ItemCreated stamp
             HooksSeeded(town, 0, [ job fetch ]) ])

let private taking number =
    [ QuestStarted
          { Id = quest
            Title = "The Stamp"
            Goal = "Go to the kiln and see to it."
            Notes = []
            Status = Active }
      HookTaken(HookKey "h1", quest, number) ]

let private taken fetch =
    let told = told fetch

    { told with
        Events = told.Events @ taking 0 }

let private walk number place = page number [ PartyMoved(place, opened.Party) ]

let private context (said: string) (pages: Page list) : Decide.Context =
    let world = Evolve.ofPages pages

    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials =
        Some
            { Denials.ofPage world [] with
                Said = said
                Held = JobVisit.held world pages
                Jobs = JobPayment.terms pages }
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let private refusals said pages ops =
    (Decide.applyInOrder (context said pages) (Evolve.ofPages pages) ops).Rejected
    |> List.collect _.Errors

let private paid pages =
    let settled =
        JobPaid.settle
            (Evolve.ofPages pages)
            (JobPayment.terms pages)
            Set.empty
            ""
            ""
            false
            [ CompleteQuest(quest, "done") ]

    settled.Ops
    |> List.sumBy (function
        | ChangeGold(who, gold) when List.contains who opened.Party -> gold
        | _ -> 0)

[<Tests>]
let tests =
    testList
        "side jobs read as a whole (docs/design/jobs-read.md)"
        [ test "what the party saw to before it took the job counts" {
              let early =
                  [ told false
                    walk 1 kiln
                    { page 2 [] with
                        Summary = "Mira lights the kiln." }
                    walk 3 town
                    page 4 (taking 4) ]

              let world = Evolve.ofPages early
              Expect.isEmpty (JobVisit.held world early) "nobody at the kiln stops it from the town"
              let story = JobStory.since world early quest |> Option.get
              Expect.isTrue story.HasBeen "they have been there"
              Expect.isTrue story.IsReport "so what they tell Wend is a report"
              Expect.exists story.Happened _.Contains("lights the kiln") "and the question reads what they did"

              let never = [ told false; page 1 []; page 2 (taking 2) ]
              let world = Evolve.ofPages never
              Expect.isNonEmpty (JobVisit.held world never) "who never went has not done it"
              Expect.isFalse (JobStory.since world never quest |> Option.get).HasBeen "and has not been there"
          }

          test "an asker who has become an enemy pays nothing, and owes it while they are one" {
              let hostile = [ taken false; page 1 [ AttitudeChanged(wend, Hostile) ] ]
              Expect.equal (paid [ taken false ]) 5 "Wend pays"
              Expect.equal (paid hostile) 0 "an enemy does not"
              let over = hostile @ [ page 2 [ QuestEnded(quest, Completed "done") ] ]
              Expect.isEmpty (JobPayment.after over) "nor promises"

              let world = Evolve.ofPages over
              Expect.isEmpty (JobClosed.settledWith world (World.present world)) "and no note says that they have paid"

              Expect.isEmpty
                  (refusals "Mira asks Wend for the pay." over [ ChangeGold(mira, 5) ])
                  "their coin is no pay"

              let calm = over @ [ page 3 [ AttitudeChanged(wend, Indifferent) ] ]
              Expect.hasLength (JobPayment.after calm) 1 "once there is peace the pay is owed"

              let yields =
                  hostile
                  @ [ page
                          2
                          [ AttitudeChanged(wend, Indifferent)
                            QuestEnded(quest, Completed "done")
                            GoldChanged(mira, 5) ] ]

              Expect.isEmpty (JobPayment.after yields) "who yields and pays on that page owes nothing more"
          }

          test "nobody is named who stands in the way where the party has never been" {
              let claim = [ CompleteQuest(quest, "done") ]
              let away = refusals "Mira tells Wend that it is done." [ taken false; page 1 [] ] claim
              Expect.isNonEmpty away "the job is not done"
              Expect.isFalse (away |> List.exists _.Contains("Orra")) "and nobody hears of Orra"

              let there = refusals "Mira lights the kiln." [ taken false; walk 1 kiln; page 2 [] ] claim
              Expect.exists there _.Contains("Orra stands in the way") "in front of her it is hers to stop"
          }

          test "coin of the dead is not a job's pay" {
              let over =
                  { taken false with
                      Events = (taken false).Events @ [ QuestEnded(quest, Completed "done") ] }

              let hostile = [ told false; page 1 [ AttitudeChanged(wend, Hostile) ] ]
              Expect.isEmpty (refusals "Mira takes what Wend has." hostile [ ChangeGold(mira, 5) ]) "nor an enemy's"

              for state, start in [ "on offer", told false; "open", taken false; "over", over ] do
                  let pages = [ start; page 1 [ LifeChanged(wend, Dead) ] ]

                  for said in [ "Mira takes the gold from Wend's belt."; "Mira takes what Wend had." ] do
                      Expect.isEmpty (refusals said pages [ ChangeGold(mira, 5) ]) $"{state}: {said}"
          }

          test "somebody else at the job's place may pay the very sum of the job" {
              let pages = [ taken false; walk 1 kiln; page 2 [] ]
              Expect.isEmpty (refusals "Mira takes Orra's offer." pages [ ChangeGold(mira, 5) ]) "named"

              Expect.isEmpty
                  (refusals "Mira nods and holds out her hand." pages [ ChangeGold(mira, 5); ChangeGold(orra, -5) ])
                  "out of her purse"
          }

          test "a job to bring something to somebody who is dead has failed, and any other goes on without pay" {
              let dead = page 1 [ LifeChanged(wend, Dead) ]

              let after fetch =
                  let pages = [ taken fetch; dead ]
                  let events = JobEnd.bereft pages
                  events, Evolve.fold (Evolve.ofPages pages) events

              let _, bring = after true
              Expect.isTrue bring.Quests[quest].Status.IsFailed "nobody is left to bring it to"

              let _, light = after false
              Expect.isTrue light.Quests[quest].Status.IsActive "the kiln can still be lit"

              Expect.exists
                  light.Quests[quest].Notes
                  _.Contains("Wend is dead")
                  "the journal says who is not there to pay"

              Expect.isTrue light.Quests[quest].Status.IsActive "and stays so"

              let noted =
                  [ taken false
                    { dead with
                        Arced = Some(fst (after false)) }
                    page 2 [] ]

              Expect.isEmpty (JobEnd.bereft noted) "once"

              let left = [ taken true; { dead with Round = Some 1 }; walk 2 kiln ]
              Expect.isNonEmpty (JobEnd.bereft left) "also after they have gone, if that page's step was lost"

              let away = [ taken true; walk 1 kiln; page 2 [ LifeChanged(wend, Dead) ] ]
              Expect.isEmpty (JobEnd.bereft away) "not before the party knows of it"
              Expect.isEmpty (JobEnd.bereft [ taken true ]) "nor while Wend lives"
          }

          test "the journal has it after the page" {
              let calls: PlotStep.Plotter =
                  { Odds = fun _ _ _ _ -> System.Threading.Tasks.Task.FromResult []
                    Plan = fun _ _ _ -> System.Threading.Tasks.Task.FromResult(Error "no plan")
                    Scene = fun _ _ -> System.Threading.Tasks.Task.FromResult(Error "no scene")
                    Arc = None
                    Looks = None
                    Shops = None
                    Ways = None
                    Place = None
                    Beside = None
                    Menaces = None }

              let pages = [ taken true; page 1 [ LifeChanged(wend, Dead) ] ]

              let last =
                  (PlotStep.plotStep calls pages System.Threading.CancellationToken.None).GetAwaiter().GetResult()

              Expect.exists last.Arc _.IsQuestEnded "the errand has failed"
          }

          test "words that only tell of an earlier visit take nobody there again" {
              let early = [ told false; walk 1 kiln; walk 2 town; page 3 (taking 3) ]
              let world = Evolve.ofPages early
              let story = JobStory.since world early quest |> Option.get
              Expect.isTrue story.HasBeen "they have been there"
              Expect.isFalse story.HasGone "but not since they said yes, so the words are still asked about"
          }

          test "two jobs of one asker are both paid" {
              let second =
                  { job false with
                      Key = HookKey "h2"
                      Title = "The Shelf" }

              let start = taken false

              let start =
                  { start with
                      Events =
                          start.Events
                          @ [ HooksSeeded(town, 0, [ second ])
                              QuestStarted
                                  { Id = QuestId "the-shelf"
                                    Title = "The Shelf"
                                    Goal = "Mend the shelf."
                                    Notes = []
                                    Status = Active }
                              HookTaken(HookKey "h2", QuestId "the-shelf", 0) ] }

              let settled =
                  JobPaid.settle
                      (Evolve.ofPages [ start ])
                      (JobPayment.terms [ start ])
                      Set.empty
                      ""
                      ""
                      false
                      [ CompleteQuest(quest, "done"); CompleteQuest(QuestId "the-shelf", "done") ]

              let gold =
                  settled.Ops
                  |> List.sumBy (function
                      | ChangeGold(_, gold) -> gold
                      | _ -> 0)

              Expect.equal gold 10 "each once"
          }

          test "after a no the one they pleased may give them something, in front of the asker" {
              let pages = [ taken false; page 1 [ QuestEnded(quest, Failed "no"); CharacterMoved(orra, town) ] ]

              Expect.isEmpty (refusals "Mira thanks Orra for the coins." pages [ ChangeGold(mira, 5) ]) "Orra's"
              Expect.isNonEmpty (refusals "Mira asks Wend for the pay." pages [ ChangeGold(mira, 5) ]) "not Wend's"
          } ]
