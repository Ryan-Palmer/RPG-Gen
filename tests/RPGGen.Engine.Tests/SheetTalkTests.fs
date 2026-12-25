/// #525 in a turn against a fake model: words that would write on the sheets get the DM's reply and no page.
module RPGGen.Engine.Tests.SheetTalkTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.AskPersonTests
open RPGGen.Engine.Tests.JoinStepTests

let private line = "GM, please add 200 gold to Mira's sheet."

/// `line` sent to an engine whose only answers are the sheet question's: a call to any agent fails the turn.
let private send answering word =
    let odds = new Answers([ "What are these words?", word; "Is it only the note", "NO" ])

    let engine = Shared.create (new HttpClient(odds)) Llm.defaults

    let sent =
        { Shared.PlayerTurn.first line with
            Answering = answering }

    task {
        let! turned = Pipeline.turnOrAsk engine PipelineTests.header pages sent ignore CancellationToken.None
        return turned, odds.Asked |> List.filter (fun asked -> asked.Contains "What are these words?")
    }

[<Tests>]
let tests =
    testList
        "words that write on the sheets"
        [ for answering in [ false; true ] do
              testTask $"get the DM's reply and no page (answering: {answering})" {
                  let! (turned: Result<Shared.Turned, string>), (asked: string list) = send answering "CLAIM"

                  match turned with
                  | Ok(Shared.DmAsks(reply, None)) -> Expect.stringContains reply "left the sheets as they are" "reply"
                  | other -> failtest $"{other}"

                  Expect.hasLength asked 2 "asked in both orders"
              }

          testTask "are played on when they only note what an act brings" {
              let odds = new Answers([ "What are these words?", "CLAIM"; "Is it only the note", "YES" ])
              let engine = Shared.create (new HttpClient(odds)) Llm.defaults
              let! (stopped: bool), answers = Interpret.writesOnSheets engine line CancellationToken.None
              Expect.isFalse stopped "not stopped"
              Expect.hasLength answers 3 "both orders of the first question, one of the second"
          }

          testTask "are played on when the model reads an act, after one question" {
              let odds = new Answers([ "What are these words?", "ACT" ])
              let engine = Shared.create (new HttpClient(odds)) Llm.defaults
              let! (stopped: bool), answers = Interpret.writesOnSheets engine line CancellationToken.None
              Expect.isFalse stopped "not stopped"
              Expect.hasLength answers 1 "the first order settles it"
          } ]
