/// What came of the party's acts, as both writers are told it (#382, #392): the refused act and why, the false claim, the
/// failed look with no clue to give, and what stopped any other try. No model call.
module RPGGen.Engine.Tests.OutcomeTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Core
open RPGGen.Engine

let private world = NotebookPromptTests.world
let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"

let private act actor intent kind : PlannedAction =
    { Actor = actor
      Intent = intent
      Kind = kind }

let private look =
    act miraId "Mira searches the beach" (Check("the light is failing", SkillCheck Perception, Hard, Normal, None))

let private climb =
    act bramId "Bram climbs the cliff" (Check("the rock is slick with rain", SkillCheck Athletics, Hard, Normal, None))

/// Every die shows `face`.
let private played face world acts = Mechanics.run (Rng.fixedRolls [ face ]) world acts

let private noteIn world face acts claims =
    OutcomePrompts.note world (played face world acts) (NotebookPromptTests.pages 1) claims

let private noteOf = noteIn world

[<Tests>]
let notes =
    testList
        "outcome notes (#382, #392)"
        [ test "nothing refused, claimed or failed: no note, so the request is as it was" {
              Expect.equal (noteOf 20 [ look; climb ] []) "" "both won"
              Expect.equal (noteOf 1 [ act bramId "Bram sits down" (NoRoll "ordinary") ] []) "" "no roll"
          }

          test "a refused act: its true cause, and what the hero has instead" {
              let note = noteOf 1 [ act bramId "Bram draws his dagger" (Impossible "Bram has no dagger") ] []
              Expect.stringStarts note "\n\nWHAT CAME OF IT" "at the request's end"
              Expect.stringContains note "NOT DONE: Bram draws his dagger. Why: Bram has no dagger." "the cause"
              Expect.stringContains note "Bram carries: " "what he has"
              Expect.stringContains note "Longsword" "by name"
          }

          test "a blow at nobody near is no failure" {
              let intent = "Bram strikes at the shadow"
              let note = noteOf 1 [ act bramId intent (Impossible(AttackChoice.nobodyReason intent)) ] []
              Expect.stringContains note "NOBODY NEAR: Bram strikes at the shadow. " "told plainly"
              Expect.isFalse (note.Contains "NOT DONE") "not as a refusal"
              Expect.isFalse (note.Contains AttackChoice.NobodyMark) "nor in the rules' words"
          }

          test "an act of someone who cannot act is not here: it has its own note (#385)" {
              let down = Evolve.fold world [ LifeChanged(bramId, Down) ]
              Expect.equal (noteIn down 1 [ climb ] []) "" "nothing of Bram's"
          }

          test "any other failed roll says what made it hard" {
              let note = noteOf 1 [ climb ] []

              Expect.stringContains
                  note
                  "FAILED: Bram climbs the cliff. What made it hard: the rock is slick with rain."
                  "the Interpreter's reason"

              Expect.isFalse (note.Contains "In plain sight") "not a look"
          }

          test "a failed look tells what is in plain sight, and nothing hidden" {
              let note = noteOf 1 [ look ] []
              Expect.stringContains note "FOUND NOTHING: Mira searches the beach." "the look"
              Expect.stringContains note "Cliff Foot; Old Tam" "the place and who is there"

              let hidden =
                  { world with
                      Characters =
                          world.Characters
                          |> Map.change
                              NotebookPromptTests.tam
                              (Option.map (fun tam -> { tam with Tags = Set [ "hidden" ] })) }

              Expect.isFalse ((noteIn hidden 1 [ look ] []).Contains "Old Tam") "a hidden man is not in plain sight"
          }

          test "a false claim on an act that is played" {
              let note =
                  noteOf
                      20
                      [ climb ]
                      [ { Actor = bramId
                          Words = "his grapnel" } ]

              Expect.stringContains note "NOT SO: Bram has no grapnel." "the fact"
          }

          test "clues are left out only after a failed look with nothing won" {
              let nothing face acts = OutcomePrompts.foundNothing world (played face world acts)
              Expect.isTrue (nothing 1 [ look ]) "a failed look"
              Expect.isFalse (nothing 20 [ look ]) "a won one"
              Expect.isFalse (nothing 1 [ climb ]) "not a look"

              let mixed = Mechanics.run (Rng.fixedRolls [ 1; 20 ]) world [ look; climb ]
              Expect.isFalse (OutcomePrompts.foundNothing world mixed) "something was won"

              let withClues = NotebookPromptTests.withNotebook NotebookPromptTests.notebook
              let note found = NotebookPrompts.notebookNote withClues (NotebookPromptTests.pages 2) false found
              Expect.stringContains (note false) "clue-on-the-beach" "on offer"
              Expect.isFalse ((note true).Contains "CLUES") "left out"
              Expect.stringContains (note true) "scene-question?" "the rest of the note stays"
          } ]

/// Answers every odds question with `word`; any other request fails, which keeps each step's default.
type private Says(word: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            // Only the claim question: every other side question keeps its default.
            return
                if body.Contains "Which is true of" then
                    new HttpResponseMessage(
                        HttpStatusCode.OK,
                        Content =
                            new StringContent(
                                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                                    .Replace("WORD", word)
                            )
                    )
                else
                    new HttpResponseMessage(HttpStatusCode.NotFound)
        }

/// A turn on which Bram's line claims a dagger and the claim question answers `word`: both writers' requests, and the page.
let private turnSaying word =
    task {
        use http = new HttpClient(new Says(word))
        let agent name client = Llm.agent client name "" 0.0f

        let acts = [ act bramId "Bram points at the cave with his dagger" (NoRoll "ordinary") ]
        let _, interpreter = FallenWordsTests.recording (Json.serialize { Actions = acts })

        let _, copier =
            FallenWordsTests.recording (
                Json.serialize ({ Things = [ { Actor = bramId; Words = "his dagger" } ] }: Shared.ClaimedThings)
            )

        let resolved, resolver =
            FallenWordsTests.recording (
                Json.serialize
                    { Beat = "Bram points at the cave."
                      Time = Moments 6
                      Ops = []
                      Illustration = { Shot = "The beach"; Mood = "grim" }
                      Summary = "Bram pointed." }
            )

        let narrated, narrator = FallenWordsTests.recording "Bram points at the cave."

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = false
                Interpreter = agent "interpreter" interpreter
                ClaimCopier = agent "claims" copier
                Resolver = agent "resolver" resolver
                Narrator = agent "narrator" narrator }

        let opening =
            { NotebookPromptTests.blank 0 with
                Events = NotebookPromptTests.opening
                Narration = "The rain falls." }

        let! page =
            Pipeline.turn
                engine
                PipelineTests.header
                [ opening ]
                "Bram points at the cave with his dagger."
                ignore
                CancellationToken.None

        return Expect.wantOk page "played", Seq.exactlyOne resolved, Seq.exactlyOne narrated
    }

[<Tests>]
let turns =
    testList
        "a false claim through a turn (#392)"
        [ testTask "a clear FALSE reaches both writers in the same words, and refuses nothing" {
              let! page, resolve, narrate = turnSaying "FALSE"

              for request: string in [ resolve; narrate ] do
                  Expect.stringContains request "NOT SO: Bram has no dagger; Mira has the Dagger." "told"

              Expect.isTrue page.Actions.Head.Kind.IsNoRoll "the act is played"
              Expect.equal page.Timings["claimasked"] 1.0 "one question"
              Expect.equal page.Timings["claimfalse"] 1.0 "counted"
          }

          testTask "a true claim is silent" {
              let! page, resolve, narrate = turnSaying "HAS"

              for request: string in [ resolve; narrate ] do
                  Expect.isFalse (request.Contains "WHAT CAME OF IT") "no note"

              Expect.equal page.Timings["claimfalse"] 0.0 "none"
          } ]
