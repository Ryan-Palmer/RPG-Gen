/// #408: the questions asked after a page read the words the writers read (`Commands.pageSaid`), so none holds the act of
/// a hero who could not act. A fake model; the real plot step.
module RPGGen.Engine.Tests.AfterPageWordsTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private bram = CharacterId "bram"
let private wolf = CharacterId "grey-wolf"

/// Every question the plot step can ask about what the party did on a page.
let private allFive = [ "scenecheck"; "cluecheck"; "answercheck"; "beatcheck"; "takencheck" ]

let private wolfHere =
    Expect.wantOk
        (Samples.withSetup
            [ CreateCharacter
                  { Name = "Grey Wolf"
                    Concept = "a hungry wolf"
                    Pronouns = Some Pronouns.It
                    Visual = "a lean grey wolf"
                    Description = "a lean grey wolf"
                    StatBlock = Some "wolf"
                    Attitude = Hostile
                    Place = Place "here"
                    Carrying = [] } ]
            { blank 0 with Events = setupEvents })
        "the wolf is made"
    |> _.Events

let private job: Hook =
    { Key = HookKey "salt-mill"
      Title = "The Salt Mill"
      Goal = "Find the miller."
      Holder = ContactPlace world.PartyLocation
      Pay = Small
      Taken = None
      Place = None }

/// An opening with an arc, and a page after which all five questions are due: Mira is down, the wolf is about to attack,
/// a beat is open, and a job, clues, a clock and a scene are in play.
let private before =
    let arc, _ =
        let writer = (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer
        let start = Evolve.fold Evolve.empty wolfHere

        ArcStep.draft writer start [] start.PartyLocation 0 CancellationToken.None
        |> _.GetAwaiter().GetResult()
        |> fun drafted -> Expect.wantOk drafted "drafted"
        |> fun (events, problem) -> ArcStepTests.placeless events, problem

    [ { blank 0 with Events = wolfHere @ arc }
      { blank 1 with
          Events = [ LifeChanged(mira, Down); HooksSeeded(world.PartyLocation, 1, [ job ]) ]
          Arced = Some [ BeatOpened(BeatKey "a2", 1) ]
          Plotted =
              Some
                  { notebook with
                      Danger =
                          Some
                              { Foe = wolf
                                Stage = DangerStage.Warned 1 } } } ]

/// What is asked after a page with this input, on which these acts were played.
let private askedAfter (input: string) (acts: PlannedAction list) =
    let outcome = Mechanics.run (Rng.fixedRolls []) (Evolve.ofPages before) acts

    let page =
        { blank 2 with
            Input = input
            Actions = acts
            Rolls = outcome.Rolls
            Beat = "beat-of-the-page" }

    let asked = System.Collections.Concurrent.ConcurrentQueue<string * string>()
    let no = Some(Map [ "YES", 0.0; "NO", 1.0 ])

    let calls: PlotStep.Plotter =
        { Odds =
            fun agent _ question _ ->
                asked.Enqueue(agent, question [ "YES"; "NO" ])
                Task.FromResult [ no; no ]
          Plan = fun _ _ _ -> Task.FromResult(Error "no plan")
          Scene = fun _ _ -> Task.FromResult(Error "no scene")
          Arc = Some (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer
          Looks = None
          Shops = None
          Ways = None
          Place = None
          Beside = None
          Menaces = None }

    (PlotStep.plotStep calls (before @ [ page ]) CancellationToken.None).GetAwaiter().GetResult()
    |> ignore

    List.ofSeq asked

let private order actor intent : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = NoRoll "ordinary" }

/// The questions about what the party did, once each kind is known to be asked.
let private five (asked: (string * string) list) =
    for agent in allFive do
        Expect.exists asked (fst >> (=) agent) $"{agent} is asked"

    asked |> List.filter (fun (agent, _) -> List.contains agent allFive)

[<Tests>]
let tests =
    testList
        "words after a page (#408)"
        [ test "no question after a page holds the act of a hero who could not act" {
              let asked =
                  askedAfter
                      "Bram bars the door while Mira kills the wolf."
                      [ order bram "Bram bars the door"; order mira "Mira kills the wolf" ]

              for agent, question in asked do
                  Expect.isFalse (question.Contains "kills the wolf") $"{agent}: no act of Mira's"

              for agent, question in five asked do
                  Expect.stringContains question "Bram bars the door" $"{agent}: Bram's act"
          }

          test "with everyone's act played the questions read the words as typed" {
              let input = "Bram bars the door, whistling."

              for agent, question in five (askedAfter input [ order bram "Bram bars the door" ]) do
                  Expect.stringContains question input agent
          }

          test "a command is read as the writers read it" {
              for agent, question in five (askedAfter "/do bar the door" [ order bram "Bram bars the door" ]) do
                  Expect.stringContains question "Bram bars the door." agent
                  Expect.isFalse (question.Contains "/do") agent
          }

          test "a stored page gives the words the writers had, act by act" {
              let world = Evolve.ofPages before

              let rest =
                  { order mira "Mira sleeps" with
                      Kind = TakeRest LongRest }

              for acts in
                  [ [ order bram "Bram waits"; order mira "Mira runs" ]
                    [ order mira "Mira runs"; order mira "Mira jumps" ]
                    [ rest ]
                    [ rest; order mira "Mira runs" ]
                    [ order mira "Mira runs"; order bram "Bram waits"; rest ] ] do
                  let outcome = Mechanics.run (Rng.fixedRolls []) world acts

                  let page =
                      { blank 2 with
                          Input = "WORDS"
                          Actions = acts
                          Rolls = outcome.Rolls }

                  Expect.equal
                      (Commands.pageSaid world page)
                      (Commands.turnSaid world outcome acts "WORDS")
                      $"{acts |> List.map _.Intent}"
          }

          test "an act after somebody has them up again is kept" {
              let world = Evolve.ofPages before
              let refusal = Refused(mira, "Mira cannot act right now")

              let page =
                  { blank 2 with
                      Input = "WORDS"
                      Actions = [ order mira "Mira runs"; order bram "Bram heals Mira"; order mira "Mira stands" ]
                      Rolls = [ refusal ] }

              Expect.equal (Commands.pageSaid world page) "Bram heals Mira. Mira stands." "the first act only"
          } ]
