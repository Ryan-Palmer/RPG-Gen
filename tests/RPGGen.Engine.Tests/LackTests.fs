/// The lack question (#456, docs/design/wrong-refusals.md) inside the object check, with a fake server: when it is asked,
/// and what its answer does.
module RPGGen.Engine.Tests.LackTests

open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The copier's words for Bram, and the first word of every lack question.
type private Server(copied: string, word: string) =
    inherit HttpMessageHandler()

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            let content =
                if body.Contains "to this act?" then
                    word
                else
                    Json.serialize {| Objects = [ {| Actor = "bram"; Words = copied |} ] |}

            let reply =
                Json.serialize
                    {| id = "lack"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = content |}
                             logprobs =
                              {| content =
                                  [ {| token = content
                                       logprob = 0.0
                                       top_logprobs = [ {| token = content; logprob = 0.0 |} ] |} ] |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private world =
    Setup.opening Samples.compass
    |> Result.defaultWith (failwithf "opening: %A")
    |> Evolve.fold Evolve.empty

/// The acts after the object check, and its calls.
let private checkedWith copied word input =
    let act: PlannedAction =
        { Actor = CharacterId "bram"
          Intent = "Bram looks toward the stairs"
          Kind = Check("dusk", SkillCheck Perception, Medium, Normal, None) }

    let engine = Shared.create (new HttpClient(new Server(copied, word))) Llm.defaults
    let ids = Schema.Ids.ofWorld world

    (SideQuestions.checkObjects engine world ids "" input [ act ] CancellationToken.None).Result

/// The act after the object check, and how many lack questions were asked.
let private judged copied word input =
    let actions, calls = checkedWith copied word input

    actions.Head.Kind, calls |> List.filter (fun call -> call.Agent = "lackcheck") |> List.length

let private line = "Bram finishes his sketch and looks toward the stairs."

[<Tests>]
let tests =
    testList
        "lack question (#456)"
        [ test "an act that does not need the thing is played" {
              for word in [ "HAS"; "OTHER" ] do
                  let kind, asked = judged "his sketch" word line
                  Expect.isTrue kind.IsCheck word
                  Expect.equal asked 2 "both orders"
          }

          test "an act that needs a thing nobody has is refused, and so is one with no clear answer" {
              for word in [ "NONE"; "perhaps" ] do
                  let kind, _ = judged "his sketch" word line
                  Expect.equal kind (Impossible "Bram has no sketch") word
          }

          test "no copy is made where none could refuse" {
              let _, calls = checkedWith "his longsword" "NONE" "Bram scratches his head."

              Expect.equal (calls |> List.filter (fun call -> call.Agent = "objects")) [] "not called"
          }

          test "nothing is asked when the check would not refuse, or of a legendary thing" {
              let kind, asked = judged "his longsword" "NONE" "Bram draws his longsword and looks toward the stairs."
              Expect.isTrue kind.IsCheck "held"
              Expect.equal asked 0 "not asked"

              let kind, asked = judged "his legendary blade" "HAS" "Bram draws his legendary blade and looks around."
              Expect.isTrue kind.IsImpossible "refused"
              Expect.equal asked 0 "not asked either"
          } ]
