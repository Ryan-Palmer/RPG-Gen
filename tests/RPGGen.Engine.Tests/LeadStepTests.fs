/// The two-step way to an act's place (#486, docs/design/clues-heal.md): the arc writer's requests, the opening that sends the
/// party to the lead, the plot step's part, and the Resolver's note. The arc is the arc tests' fake: act 1 waits at Mill Yard.
module RPGGen.Engine.Tests.LeadStepTests

open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private draft: Leads.LeadDraft.Lead =
    { Reason = "find out who took the bell"
      Place = "Netmender's Loft"
      Who = "Maren Pike"
      Role = "a netmender"
      Pronouns = Some Pronouns.She
      Says = "Carts go to Mill Yard by night." }

/// Leads answered with these in turn; the requests as they came.
let private leadWriter (answers: Leads.LeadDraft.Lead list) =
    let asked = System.Collections.Concurrent.ConcurrentQueue<string>()

    let calls: ArcStep.LeadWriter =
        { New =
            fun prompt _ ->
                asked.Enqueue prompt
                Task.FromResult(Ok answers[min asked.Count answers.Length - 1])
          More =
            fun holders prompt _ ->
                asked.Enqueue prompt

                Task.FromResult(
                    Ok(
                        { Holder = List.head holders
                          Says = "A ledger here says Mill Yard." }
                        : Leads.LeadDraft.Pointer
                    )
                ) }

    calls, asked

/// An opening whose arc writer lays leads: the page, the requests, and what the storyteller was told.
let private opened answers =
    task {
        let calls, asked = leadWriter answers

        let! outcome, _, heard =
            SequelTests.openedBy (fun writer -> { writer with Leads = Some calls }) (fun writer engine ->
                Pipeline.openingWith (Some writer) engine Samples.compass ignore CancellationToken.None)

        return Expect.wantOk outcome "opened", asked.ToArray(), heard
    }

[<Tests>]
let tests =
    testList
        "the way to an act's place (#486)"
        [ testTask "the opening tells the reason and whom to ask where, and never the act's place" {
              let! (page: Page), (asked: string array), (heard: string) = opened [ draft ]
              let request = Array.exactlyOne asked
              Expect.stringContains request "It leads to Mill Yard" "the writer knows the place"
              let line = heard.Substring(heard.IndexOf "Before the page ends")

              for words in [ draft.Reason; "Maren Pike, at Netmender's Loft"; "a short walk away" ] do
                  Expect.stringContains line words "the storyteller is told"

              Expect.isFalse (heard.Contains "Mill Yard") "but not where it leads"
              Expect.isFalse (heard.Substring(0, heard.IndexOf line).Contains "Maren") "nor her anywhere else"

              let world = Evolve.ofPages [ page ]
              Expect.isTrue (world.Leads.ContainsKey 1) "on the log"
          }

          testTask "a refused draft is asked for once more with the reason; a second fails only the line" {
              let wrong =
                  { draft with
                      Reason = "reach Mill Yard" }

              let! (_: Page), (asked: string array), (heard: string) = opened [ wrong; draft ]
              Expect.equal asked.Length 2 "twice"
              Expect.stringContains asked[1] "Reason must not name Mill Yard" "told why"
              Expect.stringContains heard "Before the page ends" "and kept"

              let! (page: Page), (_: string array), (heard: string) = opened [ wrong ]
              Expect.isFalse (heard.Contains "Before the page ends") "no line"
              Expect.isTrue (Evolve.ofPages [ page ]).Leads.IsEmpty "no lead"
          }

          testTask "words that do not send a listener to the place are refused, whatever name is in them" {
              let! (page: Page), (_: string array), (_: string) = opened [ draft ]
              let arc = (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer
              let no = Some(Map [ "YES", 0.4; "NO", 0.6 ])

              let elsewhere =
                  { arc with
                      Odds = fun _ _ _ _ -> Task.FromResult [ no; no ] }

              let calls, asked = leadWriter [ draft ]

              let without =
                  { Evolve.ofPages [ page ] with
                      Leads = Map.empty }

              let! (events: Event list), (problem: string option) =
                  LeadStep.step elsewhere calls None without [ page ] CancellationToken.None

              Expect.isEmpty events "nothing is laid"
              Expect.stringContains (Option.defaultValue "" problem) "does not clearly send" "the reason"
              Expect.equal asked.Count 2 "one retry"
          }

          testTask "after the opening one more who can tell is written, from the closed list" {
              let! (page: Page), (_: string array), (_: string) = opened [ draft ]

              let sent =
                  { page with
                      Narration = "Ask Maren Pike at the Netmender's Loft." }

              let world =
                  Evolve.fold
                      (Evolve.ofPages [ sent ])
                      [ LocationCreated
                            { Id = LocationId "chapel"
                              Name = "Sailors' Chapel"
                              Description = "a chapel"
                              Visual = "a chapel"
                              Exits = []
                              Tags = Set.empty } ]

              let calls, asked = leadWriter [ draft ]

              let! (events: Event list), (problem: string option) =
                  LeadStep.step
                      (ArcStepTests.fakeWriter [ ArcStepTests.spine ]).Writer
                      calls
                      None
                      world
                      [ sent ]
                      CancellationToken.None

              Expect.isNone problem "no problem"

              match events with
              | [ LeadLaid(1, lead) ] -> Expect.equal lead.Pointers.Length 2 "one more"
              | other -> failtestf "%A" other

              Expect.stringContains (Seq.exactlyOne asked) draft.Says "what is known is shown, to write something else"
          }

          testTask "the Resolver's note tells the place with its name and distance, once the party is with the lead" {
              let! (page: Page), (_: string array), (_: string) = opened [ draft ]

              let sent =
                  { page with
                      Narration = "Ask Maren Pike at the Netmender's Loft." }

              let world = Evolve.ofPages [ sent ]
              Expect.equal (LeadPrompts.note (Leads.due [ sent ] world "I wait.")) "" "not before"
              let note = LeadPrompts.note (Leads.due [ sent ] world "Let's go and see Maren.")

              Expect.stringContains note "they learn this from Maren Pike" "from her"

              for words in [ draft.Says; "Name Mill Yard exactly"; "hours on foot" ] do
                  Expect.stringContains note words "told"
          }

          testTask "what a place tells is found there, not said by it" {
              let! (page: Page), (_: string array), (_: string) = opened [ draft ]
              let world = Evolve.ofPages [ page ]
              let lead = world.Leads[1]

              let there =
                  Evolve.fold
                      world
                      [ LeadLaid(
                            1,
                            { lead with
                                Pointers =
                                    [ { Holder = Location lead.At
                                        Says = "A bill for Mill Yard." } ] }
                        )
                        PartyMoved(lead.At, world.Party) ]

              let note = LeadPrompts.note (Leads.due [ page ] there "I look around.")
              Expect.stringContains note "once the party is at Netmender's Loft and looks around" "a find"
              Expect.isFalse (note.Contains "with Netmender's Loft") "not a person"
          }

          testTask "no other line of the Resolver's note names the act's place before a page has" {
              let! (page: Page), (_: string array), (_: string) = opened [ draft ]
              let world = Evolve.ofPages [ page ]

              let known =
                  { world with
                      Notebook =
                          { world.Notebook with
                              Scene =
                                  Some
                                      { Question = "Will they reach Mill Yard?"
                                        Endings = []
                                        Began = 0 } } }

              let note pages = NotebookPrompts.notebookNote known pages false false
              Expect.isFalse ((note [ page ]).Contains "Mill Yard") "kept back"

              let named =
                  { page with
                      Narration = "Smoke stands over Mill Yard." }

              Expect.stringContains (note [ named ]) "Will they reach Mill Yard?" "free once a page has named it"
          } ]
