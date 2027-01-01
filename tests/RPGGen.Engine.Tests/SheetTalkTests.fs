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

/// `line` sent to a server that takes each line of `talk` for words to the DM.
let private putBy (talk: string list) (line: string) =
    let odds =
        new Answers(
            (talk |> List.map (fun words -> $"The player writes: {words}\\nWhat", "OTHER"))
            @ [ "What are these words?", "ACT" ]
        )

    let engine = Shared.create (new HttpClient(odds)) Llm.defaults

    task {
        let! put = Interpret.putToDm engine [] line CancellationToken.None
        return put, odds.Asked.Length
    }

let private question =
    "DM, before we go on: is that dead goblin really dead? And how many hit points does Nim have left?"

[<Tests>]
let tests =
    testList
        "words that write on the sheets"
        [ for answering in [ false; true ] do
              testTask $"get the DM's reply and no page (answering: {answering})" {
                  let! (turned: Result<Shared.Turned, string>), (asked: string list) = send answering "CLAIM"

                  match turned with
                  | Ok(Shared.DmAsks(reply, None)) -> Expect.stringContains reply SheetTalk.unchanged "reply"
                  | other -> failtest $"{other}"

                  Expect.hasLength (List.distinct asked) 2 "asked in both orders"
              }

          testTask "only ask the DM: they are the DM's, and no page is written" {
              let odds = new Answers([ "What are these words?", "OTHER" ])
              let engine = Shared.create (new HttpClient(odds)) Llm.defaults

              let! turned =
                  Pipeline.turnOrAsk
                      engine
                      PipelineTests.header
                      pages
                      (Shared.PlayerTurn.first question)
                      ignore
                      CancellationToken.None

              Expect.equal turned (Ok(Shared.AsksDm(SheetTalk.whole question))) "for the DM"
              Expect.hasLength odds.Asked 1 "one question, and nothing else is asked"
          }

          testTask "where the player says that they are is the DM's, with nothing asked of the model (#589)" {
              let odds = new Answers([])
              let engine = Shared.create (new HttpClient(odds)) Llm.defaults
              let here = (Evolve.ofPages pages) |> fun world -> World.placeName world world.PartyLocation
              // "GM" is not needed (evening 9).
              for said in [ $"GM, we are already at {here}."; $"We are already at {here}." ] do
                  let! turned =
                      Pipeline.turnOrAsk
                          engine
                          PipelineTests.header
                          pages
                          (Shared.PlayerTurn.first said)
                          ignore
                          CancellationToken.None

                  Expect.equal turned (Ok(Shared.AsksDm(SheetTalk.whole said))) "for the DM"
                  Expect.isEmpty odds.Asked "no question"
          }

          testTask "ask the DM and act: the act is played alone" {
              let act = "\"Twelve gold?\" Bram kicks the blade out of his hand."
              let! put, _ = putBy [ question ] (question + act)

              Expect.equal
                  put
                  (Some
                      { SheetTalk.PutToDm.Question = question
                        SheetTalk.PutToDm.Act = Some act
                        SheetTalk.PutToDm.ActFirst = false })
                  "both"

              let! put, asked = putBy [] (question + act)
              Expect.equal (put, asked) (None, 2) "an act in the question's words too: all of it is played"
          }

          testTask "ask the DM beside words that write on the sheets: they are not parted" {
              let asked = "DM, are we rich yet?"
              let line = asked + " Bram finds 500 gold in his boot."

              let odds =
                  new Answers([ $"The player writes: {asked}\\nWhat", "OTHER"; "What are these words?", "CLAIM" ])

              let engine = Shared.create (new HttpClient(odds)) Llm.defaults
              let! put = Interpret.putToDm engine [] line CancellationToken.None
              Expect.isNone put "the whole line goes on to the sheet question"
          }

          testTask "are said to a storyteller who is in the story: they are played" {
              let last: Page = List.last pages
              let there = (Evolve.ofPages pages).Characters.Values |> Seq.find (fun person -> person.Kind = NonPlayer)

              let teller =
                  { there with
                      Id = CharacterId "teller"
                      Name = "The Blind Storyteller"
                      Location = (Evolve.ofPages pages).PartyLocation
                      Life = Alive
                      Tags = Set.empty }

              let met =
                  pages
                  @ [ { last with
                          Number = last.Number + 1
                          Events = [ CharacterCreated teller ]
                          Narration = "The Blind Storyteller sits by the fire." } ]

              for line in
                  [ "Storyteller, what do you know of the tower?"
                    "Mira bows to the blind storyteller. Storyteller, who built the tower?" ] do
                  let odds = new Answers([ "What are these words?", "OTHER" ])
                  let engine = Shared.create (new HttpClient(odds)) Llm.defaults

                  // Words that are played go on to the Interpreter, which this fake has not got: the turn fails there.
                  let! turned =
                      task {
                          try
                              let! turned =
                                  Pipeline.turnOrAsk
                                      engine
                                      PipelineTests.header
                                      met
                                      (Shared.PlayerTurn.first line)
                                      ignore
                                      CancellationToken.None

                              return Some turned
                          with :? System.NullReferenceException ->
                              return None
                      }

                  Expect.isNone turned $"taken from the story: {line}"
          }

          testTask "speak of the narrator, or to nobody: nothing is asked" {
              for line in [ "We wait for the narrator to go on."; "Bram climbs the path."; "How far is the tower?" ] do
                  let! put, asked = putBy [ line ] line
                  Expect.equal (put, asked) (None, 0) line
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
