/// A Resolver reply that loops on one op until the list cap (#187). The fixtures in `loops/` are the three saved
/// answers that failed compass-trouble seed 2 page 9 ("We try to climb the cliff without the rope") in the dev runs
/// 20261212-015437-182-dev-new, 20261211-230947-184-dev-new-a and 20261212-004502-184-dev-new2-b, copied from their logs.
module RPGGen.Engine.Tests.LoopTests

open System
open System.Collections.Concurrent
open System.IO
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NarrationTests

let private loop (name: string) = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "loops", $"{name}.json"))

let private loops = [ "182-dev-new"; "184-dev-new-a"; "184-dev-new2-b" ]

let private resolution (text: string) = Json.deserialize<Resolution> text |> Result.defaultWith failwith

/// A list of `count` different ops under "Ops".
let private distinctOps (count: int) =
    let ops =
        [ for index in 1..count -> """{"AddLore": {"text": "lore """ + string index + """"}}""" ]
        |> String.concat ", "

    $$"""{"Ops": [{{ops}}]}"""

/// A server whose every answer is `content`, cut off at the token cap; it keeps the request bodies.
type private CutOff(content: string) =
    inherit HttpMessageHandler()
    let requests = ConcurrentQueue<string>()
    member _.Requests = List.ofSeq requests

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | sent -> sent.ReadAsStringAsync ct

            requests.Enqueue body

            let completion =
                Json.serialize
                    {| id = "cut"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "length"
                             message =
                              {| role = "assistant"
                                 content = content |} |} ] |}

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(completion, Encoding.UTF8, "application/json")
                )
        }

[<Tests>]
let tests =
    testList
        "repetition loops (#187)"
        [ for name in loops do
              test $"the saved loop {name} keeps every op once, and the rest of the answer" {
                  let text = loop name
                  let looped = resolution text
                  Expect.equal looped.Ops.Length Schema.maxItems "the saved answer is at the cap"

                  let salvaged = Llm.salvageLoop text |> Flip.Expect.wantSome "salvaged"
                  let kept = resolution salvaged

                  Expect.equal kept.Ops (List.distinct looped.Ops) "each op once, in order"

                  Expect.equal
                      { kept with Ops = [] }
                      { looped with Ops = [] }
                      "beat, time, picture and summary as written"
              }

          test "the looped op is bram's move to where the party stands, which shapeMoves drops" {
              for name in loops do
                  let kept = loop name |> Llm.salvageLoop |> Option.get |> resolution

                  let moves =
                      kept.Ops
                      |> List.filter (function
                          | MoveCharacter _ -> true
                          | _ -> false)

                  Expect.equal moves [ MoveCharacter(CharacterId "bram", Place "cliff-foot") ] $"{name}: one move left"
          }

          test "a list under the cap is left alone, repeats and all" {
              let text = """{"Ops": [{"AddLore": {"text": "a"}}, {"AddLore": {"text": "a"}}]}"""
              Expect.isNone (Llm.salvageLoop text) "two equal ops are not a loop"
          }

          test "a full list of different items is still a loop" {
              Expect.isNone (Llm.salvageLoop (distinctOps Schema.maxItems)) "nothing repeats, nothing to drop"
          }

          test "a reply that does not parse is not salvaged" {
              Expect.isNone (Llm.salvageLoop """{"Ops": [""") "not JSON"
          }

          testTask "runJson keeps a second loop without its repeats and marks the call" {
              let text = loop "182-dev-new"
              let resolver = Llm.agent (new CountedReplies([ text; text ])) "resolver" Prompts.resolver 0.4f

              let! (result: Result<Resolution, string>), raw, (call: Llm.CallRecord) =
                  Llm.runJson<Resolution> resolver "Resolution" "{}" "prompt" CancellationToken.None

              let kept = Expect.wantOk result "salvaged, not failed"
              Expect.equal kept.Ops.Length 3 "AddCondition, CreateLocation, MoveCharacter"
              Expect.equal raw (Llm.salvageLoop text |> Option.get) "the raw text is the salvaged reply"
              Expect.isTrue call.Resampled "both samples were asked for"
              Expect.isTrue call.Salvaged "and the second salvaged"
          }

          testTask "runJson resamples a first loop as before, and keeps a clean second reply" {
              let text = loop "182-dev-new"
              let clean = Json.serialize { resolution text with Ops = [] }
              let resolver = Llm.agent (new CountedReplies([ text; clean ])) "resolver" Prompts.resolver 0.4f

              let! (result: Result<Resolution, string>), _, (call: Llm.CallRecord) =
                  Llm.runJson<Resolution> resolver "Resolution" "{}" "prompt" CancellationToken.None

              Expect.equal (result |> Result.map _.Ops) (Ok []) "the second reply, not the salvaged first"
              Expect.isTrue call.Resampled "resampled"
              Expect.isFalse call.Salvaged "nothing salvaged"
          }

          testTask "runJson still fails when neither reply can be salvaged" {
              let full = distinctOps Schema.maxItems

              let resolver = Llm.agent (new CountedReplies([ full; full ])) "resolver" Prompts.resolver 0.4f

              let! (result: Result<Resolution, string>), _, (call: Llm.CallRecord) =
                  Llm.runJson<Resolution> resolver "Resolution" "{}" "prompt" CancellationToken.None

              Expect.isError result "a loop with no repeats fails the call"
              Expect.isFalse call.Salvaged "nothing salvaged"
          }

          testTask "a cut-off chronicle answer is asked for once, capped, and code writes the entry (#292)" {
              let server = new CutOff("""{"ThesePages": "The party went north and""")
              // The engine as play builds it, so the chronicler's own settings are what is tested.
              let engine = Shared.create (new HttpClient(server)) Llm.defaults

              let pages =
                  [ for number in 0 .. TablePrompts.chronicleEvery ->
                        { IllustrateTests.pageOf number [] None with
                            Summary = $"Page {number}." } ]

              let! written =
                  TableCalls.chronicleEntry (TableCalls.chronicle engine) "Title" pages CancellationToken.None

              match written with
              | Some(Ok(entry, Some reason)) ->
                  Expect.stringContains entry.WholeStory $"Page {TablePrompts.chronicleEvery}." "the page summaries"
                  Expect.stringContains reason "could not be read" "why the answer was not kept"
              | other -> failtest $"expected the entry code writes, got {other}"

              let request = Expect.wantSome (List.tryExactlyOne server.Requests) "one call, no second"
              Expect.stringContains request "\"max_completion_tokens\":800" "the chronicler's cap"
              Expect.equal engine.Resolver.MaxTokens 3000 "the others keep theirs"
              Expect.isTrue engine.Resolver.AsksAgain "and still ask again"
          }

          testTask "a chronicle answer that is cut off in the whole story keeps its account of the new pages (#582)" {
              let account =
                  "They went north to the mill. Tam said \"no\", so they slept in his barn and left at dawn."

              let server =
                  new CutOff($$"""{"ThesePages": {{Json.serialize account}}, "WholeStory": "They went north and""")

              let engine = Shared.create (new HttpClient(server)) Llm.defaults

              let pages =
                  [ for number in 0 .. TablePrompts.chronicleEvery ->
                        { IllustrateTests.pageOf number [] None with
                            Summary = $"Page {number}." } ]

              let! written =
                  TableCalls.chronicleEntry (TableCalls.chronicle engine) "Title" pages CancellationToken.None

              match written with
              | Some(Ok(entry, Some _)) ->
                  Expect.equal entry.ThesePages account "what the Journal shows"
                  Expect.equal entry.WholeStory account "and not the pages' captions"
              | other -> failtest $"expected the entry code writes, got {other}"
          } ]
