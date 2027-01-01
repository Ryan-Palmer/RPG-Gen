/// Whole turns in which a hero reads a writing (docs/design/paper-read.md).
module RPGGen.Engine.Tests.WritingTests

open System.Collections.Concurrent
open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Answers no question.
type private Silent() =
    inherit HttpMessageHandler()
    override _.SendAsync(_, _) = raise (HttpRequestException "no question is answered")

let private bram = CharacterId "bram"

let private opening description =
    let events = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

    let letter: Item =
        { Id = ItemId "sealed-letter"
          Name = "Sealed Letter"
          Kind = Gear
          Description = description
          Holder = HeldBy bram
          Quantity = 1
          Tags = Set.empty }

    { NotebookPromptTests.blank 0 with
        Narration = "The rain has stopped."
        Events = events @ [ ItemCreated letter ] }

let private agent client name = Llm.agent client name "" 0.0f
let private says = "The harbour master orders the lamp put out on Thursday."

/// The page, with what the writer of writings, the Resolver and the storyteller were sent.
let private turn (pages: Page list) kind (input: string) =
    task {
        let planned: Interpretation =
            { Actions =
                [ { Actor = bram
                    Intent = input
                    Kind = kind } ] }

        let writing, asked = ConcurrentQueue<string>(), ConcurrentQueue<string>()
        let narrator = new NarrationTests.StubChat([ "It is done." ])

        let engine =
            { Shared.create (new HttpClient(new Silent())) Llm.defaults with
                Interpreter =
                    agent (CampaignTurnTests.answering (ConcurrentQueue()) (Json.serialize planned)) "interpreter"
                WritingWriter =
                    agent
                        (CampaignTurnTests.answering writing (Json.serialize ({ Says = says }: Schema.WritingDraft)))
                        "writingwriter"
                Resolver =
                    agent
                        (CampaignTurnTests.answering
                            asked
                            (Json.serialize (
                                { ResolveTests.resolution with
                                    Ops = [] }
                                : Resolution
                            )))
                        "resolver"
                Narrator = agent narrator "narrator" }

        let! (outcome: Result<Page, string>) =
            Pipeline.turn engine PipelineTests.header pages input ignore CancellationToken.None

        let page: Page = Expect.wantOk outcome "played"
        return page, List.ofSeq writing, String.concat "\n" asked, narrator
    }

let private check = Check("to make it out", SkillCheck Religion, VeryHard, Normal, None)
let private line = "Bram breaks the seal of the letter and reads it."

[<Tests>]
let tests =
    testList
        "a hero reads a writing"
        [ testTask "what it says is told to both writers and kept, and read again it says the same" {
              let start = opening "A folded letter under red wax."

              let! (page: Page), (writing: string list), (asked: string), (narrator: NarrationTests.StubChat) =
                  turn [ start ] check line

              Expect.isTrue (page.Actions |> List.forall _.Kind.IsNoRoll) "no roll"
              Expect.equal writing.Length 1 "asked once"
              Expect.stringContains asked says "the Resolver"
              Expect.stringContains narrator.Asked says "the storyteller"
              let world = Evolve.ofPages [ start; page ]
              Expect.equal (Writings.all world) [ $"Sealed Letter says: {says}" ] "in the log"

              let! (_: Page), (writing: string list), (asked: string), (_: NarrationTests.StubChat) =
                  turn [ start; page ] check "Bram reads the letter out loud, word for word."

              Expect.isEmpty writing "not asked again"
              Expect.stringContains asked "WHAT THE WRITING SAYS" "told again"
          }

          testTask "what is in cipher and not made out says why, and nothing is made up" {
              let! (page: Page), (writing: string list), (asked: string), (_: NarrationTests.StubChat) =
                  turn [ opening "A letter in cipher." ] check line

              Expect.isEmpty writing "nobody is asked"
              Expect.isTrue (page.Rolls |> List.exists _.IsChecked) "it rolls"
              Expect.stringContains asked "a cipher that Bram does not know" "why"
          }

          testTask "a page that reads nothing is asked as before" {
              let! (_: Page), (writing: string list), (asked: string), (_: NarrationTests.StubChat) =
                  turn [ opening "A folded letter." ] (NoRoll "") "Bram puts the letter in his boot."

              Expect.isEmpty writing "nobody is asked"
              Expect.isFalse (asked.Contains "WRITING") "no note"
          } ]
