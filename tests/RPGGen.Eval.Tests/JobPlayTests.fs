/// One job through the real plot step (#334, docs/design/jobs-in-play.md): from the taking to the pay, with a fake model.
module RPGGen.Eval.Tests.JobPlayTests

open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Tests

let private file name = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")
let private template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

/// The first paid job of a spent town, taken on page 0.
let private opened =
    lazy
        (let set = JobSamples.load (file "places-blind2")

         let situation, roll =
             JobSamples.rolls set (SideQuestSet.load (file set.Situations))
             |> List.pick (fun (situation, jobs) ->
                 jobs |> List.tryFind _.Trouble.Pay.IsFair |> Option.map (fun roll -> situation, roll))

         JobSamples.opening template situation roll)

/// Says no to every question, and writes a clock and a scene when asked.
let private plotter: PlotStep.Plotter =
    let refused _ = Task.FromResult(Error "not asked for here")
    let no = Map [ "YES", 0.0; "NO", 1.0 ]

    { Odds = fun _ _ _ _ -> Task.FromResult [ Some no; Some no ]
      Plan =
        fun _ _ _ ->
            Task.FromResult(
                Ok(
                    { Secrets = []
                      Aims =
                        [ { Name = "A plan"
                            Owner = OwnerId Notebook.nobody
                            Wants = "" } ]
                      Scene = { Question = "What now?"; Endings = [] } }
                    : Plot.Plan
                )
            )
      Scene = fun _ _ -> Task.FromResult(Ok({ Scene = { Question = "What now?"; Endings = [] } }: Plot.NextScene))
      Arc =
        Some
            { Places = fun _ _ -> refused ()
              Spine = fun _ _ -> refused ()
              Detail = fun _ _ _ -> refused ()
              Act = fun _ _ _ _ -> refused ()
              Routes = fun _ _ _ _ -> refused ()
              Where = fun _ _ _ -> Task.FromResult(Error "no odds")
              Revise = fun _ _ _ -> refused ()
              Odds = fun _ _ _ _ -> Task.FromResult []
              Reword = fun _ _ -> Task.FromResult(Error "no model")
              Nights = fun _ _ _ _ -> Task.FromResult(Ok { Nights = [] })
              Which = fun _ _ _ -> Task.FromResult []
              Noted = ignore
              Published = []
              KnownLands = [] }
      Looks = None
      Shops = None
      Ways = None
      Place = None
      Beside = None
      Menaces = None }

let private plotted (pages: Page list) (next: Page) =
    let step =
        (PlotStep.plotStep plotter (pages @ [ next ]) CancellationToken.None).GetAwaiter().GetResult()

    pages
    @ [ { next with
            Arced = Some step.Arc
            Plotted = step.Notebook } ]

/// The pages with one more, played: its events, then the plot step's.
let private play (events: Event list) (pages: Page list) =
    plotted
        pages
        { Blank.page pages.Length with
            Input = "on we go"
            Events = events
            Beat = "It happens." }

let private start = lazy (plotted [] opened.Value)
let private world (pages: Page list) = Evolve.ofPages pages
let private job (pages: Page list) = (world pages).Hooks.Head
let private quest (pages: Page list) = fst (job pages).Taken.Value

let private asker (pages: Page list) =
    match (job pages).Holder with
    | ContactPerson who -> who
    | ContactPlace _ -> failtest "a person asks"

let private goTo place (pages: Page list) = play [ PartyMoved(place, (world pages).Party) ] pages
let private town = lazy (world start.Value).PartyLocation
let private there (pages: Page list) = goTo (job pages).Place.Value.At pages
let private quiet count pages = Seq.fold (fun pages _ -> play [] pages) pages (seq { 1..count })
let private note (pages: Page list) = NotebookPrompts.notebookNote (world pages) pages false false false
let private ended status (pages: Page list) = QuestEnded(quest pages, status)

let private pay (pages: Page list) = (world pages).Promises |> List.filter (fun promise -> promise.From = asker pages)

let private filled (pages: Page list) = (world pages).Notebook.Clocks |> List.sumBy (fun clock -> clock.Filled)

[<Tests>]
let tests =
    testList
        "One job in play (#334)"
        [ test "what is so at the place is in the note there on every page, and in no notebook" {
              let hidden = (job start.Value).Place.Value.Really
              Expect.stringContains (note start.Value) hidden "for the page on which they walk in"
              Expect.stringContains (note start.Value) "only for when the party is there" "and only for that"
              let later = start.Value |> there |> quiet 6
              Expect.stringContains (note later) hidden "six pages on"

              for _, wants in (job later).Place.Value.Wants do
                  Expect.stringContains (note later) wants "what each wants"

              Expect.isEmpty (world later).Notebook.Agendas "not in the notebook, which drops it"

              let plan =
                  NotebookPrompts.plotUser
                      (world later)
                      later
                      { Scene = true
                        Secret = true
                        Clock = true }
                      None

              Expect.stringContains plan hidden "the plotter builds on it"
          }

          test "a story with no job has none of its lines" {
              let without =
                  { opened.Value with
                      Events =
                          opened.Value.Events
                          |> List.filter (fun event -> not (event.IsHooksSeeded || event.IsHookTaken)) }

              Expect.isFalse ((note [ without ]).Contains "GOING ON AT") "no line"
          }

          test "no clock moves by itself, at the place of an open job or when it is over (#339)" {
              let arrived = there start.Value
              Expect.equal (filled (quiet 6 arrived)) (filled arrived) "still"
              let over = arrived |> play [ ended (Failed "they left it") arrived ]
              Expect.equal (filled (quiet 6 over)) (filled over) "still, afterwards"
          }

          test "an open job hides no other" {
              let pages = start.Value

              let other =
                  { job pages with
                      Key = HookKey "h2"
                      Title = "Another"
                      Taken = None }

              let both = pages |> play [ HooksSeeded(town.Value, 1, [ other ]) ]
              Expect.equal (SideQuests.offered (world both) 2 |> List.map _.Key) [ other.Key ] "on offer at once"
          }

          test "done at the place: the asker owes the table's sum once, and is paid as any promise" {
              let arrived = there start.Value
              let finished = arrived |> play [ ended (Completed "it is done") arrived ]
              let promise = pay finished |> List.exactlyOne
              Expect.equal promise.Amount (SideQuests.gold (world finished) Fair) "the sum"
              Expect.equal (pay (quiet 3 finished) |> List.length) 1 "made once"
              let back = goTo town.Value finished

              let context: Decide.Context =
                  { Rng = Rng.seeded 7UL
                    AttackedThisPage = Set.empty
                    Denials = None
                    MayStopFighting = Set.empty
                    RoundPage = false
                    Budget = Decide.Budget.Unchecked }

              let paying = PayPromise(promise.Id, (world back).Party.Head, promise.Amount, [])

              match Decide.applyOps context (world back) [ paying ] with
              | _, events, [] ->
                  let paid = back |> play events |> quiet 2
                  Expect.isEmpty (Promises.opened (world paid)) "nothing more is owed"
                  Expect.hasLength (pay paid) 1 "and none is made again"
              | _, _, rejected -> failtestf "%A" rejected
          }

          test "nothing is owed for a job that is open or failed, or paid as it ended, or whose pay was agreed in words" {
              let open' = there start.Value
              Expect.isEmpty (pay open') "open"
              Expect.isEmpty (open' |> play [ ended (Failed "no") open' ] |> pay) "failed"
              let home = goTo town.Value open'
              let coin = GoldChanged((world home).Party.Head, 20)
              Expect.isEmpty (home |> play [ ended (Completed "done") home; coin ] |> quiet 2 |> pay) "paid in hand"

              let agreed =
                  PromiseMade
                      { Id = PromiseId "words"
                        From = asker home
                        Amount = 12
                        Item = None
                        For = "the job"
                        Made = (world home).Clock
                        Open = true }

              let finished = home |> play [ agreed ] |> play [ ended (Completed "done") home ]
              Expect.equal (pay finished |> List.map _.Amount) [ 12 ] "the sum they agreed stands"
          }

          test "nobody at the place says what is so in the words of the plan" {
              let arrived = there start.Value
              let known = world arrived
              let place = (job arrived).Place.Value
              let seen = PlayersView.seen arrived "" known

              let says (words: string) =
                  Replies.check
                      known
                      seen
                      []
                      ""
                      (Some
                          { Who = ReplierId(Id.character (fst place.Wants.Head))
                            Says = words })

              Expect.equal (says place.Really) (Some(Error Replies.Copied)) "copied"
          } ]
