/// #263: the person asked, with a fake reader and fake odds: when each call is made, what the person's question holds,
/// and the note the Resolver gets (docs/design/npc-question.md).
module RPGGen.Engine.Tests.AskPersonTests

open System.Collections.Concurrent
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private tamId = CharacterId "old-tam"

let private context: Decide.Context =
    { Rng = Rng.fixedRolls [ 4 ]
      AttackedThisPage = Set.empty
      Denials = None
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

/// The compass opening's first page, with Old Tam on the beach holding a fishing knife, who owes the party 20 gp.
let private page0 =
    let setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

    let _, events, rejected =
        Decide.applyOps
            context
            (Evolve.fold Evolve.empty setup)
            [ CreateCharacter
                  { Name = "Old Tam"
                    Concept = "an old fisherman"
                    Visual = "old fisherman"
                    Description = "He mends nets."
                    StatBlock = None
                    Attitude = Friendly
                    Place = Place "here"
                    Carrying = [ "Fishing Knife" ] }
              PromiseReward(tamId, 2000, None, "carrying his nets") ]

    Expect.isEmpty rejected "Old Tam is here"

    { NotebookPromptTests.blank 0 with
        Events = setup @ events
        Summary = "They met Old Tam."
        Narration = "Old Tam sells a knife for two silver." }

let private pages =
    [ page0
      { page0 with
          Number = 1
          Events = []
          Summary = "They talked of the tide."
          Narration = "The tide turns behind him." } ]

let private world = Evolve.ofPages pages
let private knife = world.Items[ItemId "fishing-knife"]

let private talk =
    { Actor = world.Party.Head
      Intent = "talk"
      Kind = NoRoll "talk" }

/// A fake model: the reader's reply and the share of YES; the requests it got.
let private fake (reply: Result<AskPerson.Reading, string>) (yes: float) =
    let requests = ConcurrentQueue<string>()

    let asker: AskPerson.Asker =
        { Read =
            fun _ request _ ->
                requests.Enqueue request
                Task.FromResult(reply, Shared.marker "asked")
          Answer =
            fun _ question _ ->
                requests.Enqueue question
                Task.FromResult(Some(Map [ "YES", yes; "NO", 1.0 - yes ]), Shared.marker "personcheck") }

    asker, requests

let private reading way want thing : AskPerson.Reading =
    { Person = "old-tam"
      Way = way
      Want = want
      Thing = thing }

let private knifeAsked = Ok(reading Asked.Way.Asked Asked.Want.Thing (Id.item knife.Id))

let private play reply yes actions =
    let asker, requests = fake reply yes

    let outcome =
        (AskPerson.askWith asker world pages "May I have the knife?" actions CancellationToken.None).Result

    outcome, List.ofSeq requests

let private counts (outcome: AskPerson.Outcome) =
    outcome.Calls
    |> List.map _.Agent
    |> List.filter (fun agent -> agent <> "asked" && agent <> "personcheck")

[<Tests>]
let tests =
    testList
        "the person asked (#263)"
        [ test "an ask: the reader once, the person in both orders, and the answer" {
              let outcome, requests = play knifeAsked 0.9 [ talk ]
              Expect.equal requests.Length 3 "one reader call, two orders"
              Expect.equal outcome.Said (Some true) "yes"
              Expect.isTrue (outcome.Answer |> Option.exists _.Yes) "the page is held to it"
              Expect.equal (counts outcome) [ "personasked"; "personyes" ] "counted"
              Expect.isTrue (requests[1].Contains "YES: you agree") "the options are there"
              Expect.isLessThan (requests[1].IndexOf "YES:") (requests[1].IndexOf "NO:") "YES first"
              Expect.isLessThan (requests[2].IndexOf "NO:") (requests[2].IndexOf "YES:") "then NO first"
          }

          test "a told yes binds nothing; a told no does" {
              let told = Ok(reading Asked.Way.Told Asked.Want.Thing (Id.item knife.Id))
              let yes, _ = play told 0.9 [ talk ]
              Expect.isNone yes.Answer "the player wrote the yes"
              Expect.equal (counts yes) [ "personasked"; "persontold"; "personyes" ] "but it is counted"
              let no, _ = play told 0.1 [ talk ]
              Expect.isTrue (no.Answer |> Option.exists (_.Yes >> not)) "no"
          }

          test "no answer leaves the page as before" {
              let unclear, _ = play knifeAsked 0.5 [ talk ]
              Expect.isNone unclear.Answer "a split"
              Expect.equal (counts unclear) [ "personasked"; "personunclear" ] "counted"

              for reply in
                  [ Error "failed"
                    Ok(reading Asked.Way.Asked Asked.Want.Thing AskedPrompts.noThing)
                    Ok(reading Asked.Way.Asked Asked.Want.Owed AskedPrompts.noThing)
                    Ok
                        { reading Asked.Way.Asked Asked.Want.Deed AskedPrompts.noThing with
                            Person = AskedPrompts.nobody } ] do
                  let outcome, requests = play reply 0.9 [ talk ]
                  Expect.equal requests.Length 1 "the person is not asked"
                  Expect.isNone outcome.Answer "no answer"
          }

          test "nobody to ask: no call at all" {
              let attack = { talk with Kind = Attack(tamId, None) }

              let outcome, requests = play knifeAsked 0.9 [ attack ]
              Expect.isEmpty requests "the dice settle it"
              Expect.isEmpty outcome.Calls "no calls recorded"
          }

          test "the person's question: who they are, what they hold, owe and saw, never their coin" {
              let _, requests = play knifeAsked 0.9 [ talk ]
              let question = requests[1]

              for part in
                  [ "You are Old Tam. an old fisherman. He mends nets."
                    "Friendly"
                    "You have with you: Club, Fishing Knife."
                    "You promised the party 20 gp for carrying his nets"
                    "- They met Old Tam."
                    "What you saw last:\nThe tide turns behind him."
                    "(their side only): May I have the knife?"
                    "They want this from you: Fishing Knife." ] do
                  Expect.stringContains question part part

              Expect.isFalse (question.Contains "They talked of the tide.") "the newest page is told, not summed up"
              Expect.isFalse (question.Contains " cp") "no purse"
          }

          test "the Resolver's note: a fact about what was asked, and nothing without an answer" {
              Expect.equal (AskedPrompts.resolverNote world None) "" "no answer, the request as before"

              let note favour yes =
                  AskedPrompts.resolverNote
                      world
                      (Some
                          { Ask =
                              { Person = tamId
                                Favour = favour
                                Open = true }
                            Yes = yes })

              let thing = Asked.Favour.Thing knife.Id
              Expect.stringContains (note thing false) "Old Tam refuses. The Fishing Knife stays with them." "no"
              Expect.stringContains (note thing true) "Old Tam agrees to let the party have the Fishing Knife" "yes"
              Expect.stringContains (note Asked.Favour.Deed true) "agrees to do what the party asks" "a deed"
              Expect.stringContains (note Asked.Favour.Reward false) "refuses to offer a reward" "a reward"
          } ]
