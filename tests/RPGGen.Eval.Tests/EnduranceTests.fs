/// The endurance check (docs/design/endurance.md): each fault planted in a sound story is found on its page.
module RPGGen.Eval.Tests.EnduranceTests

open Expecto
open RPGGen.Core
open RPGGen.Eval
open RPGGen.Eval.Endurance

let private prose number =
    $"On the {number}th morning the wind turned and the gulls went up from the harbour wall in one loud white cloud. "
    + $"Mira counted {number} boats, then counted them again, and said nothing at all to the others about it. The rain held off."

/// Six pages in which nothing goes wrong.
let private sound: Page list =
    let opening = (ExploitFixtures.fixture "ex-market").Page
    let notes = Some Evolve.empty.Notebook

    [ for number in 0..5 ->
          { opening with
              Number = number
              Events = if number = 0 then opening.Events else []
              Narration = prose number
              Summary = $"Morning {number}."
              Timings = Map [ "total", 5.0 ]
              Plotted = notes } ]

let private hero = (Evolve.ofPages sound).Party.Head

let private at number change = sound |> List.map (fun page -> if page.Number = number then change page else page)

let private found pages =
    Endurance.ofStory pages |> List.map (fun finding -> finding.Page, finding.Weight, finding.Check)

/// `check` stands once, on page 3, in the story with page 3 changed.
let private planted name weight check (change: Page -> Page) =
    test name {
        let all = found (at 3 change)
        Expect.equal (all |> List.filter (fun (_, _, told) -> told = check)) [ 3, weight, check ] $"found in {all}"
    }

let private story =
    { Page = 3
      Name = "resolve"
      Status = 200
      Seconds = 2.0
      Prompt = Some 6000
      Reply = Some 300
      Most = Some 1500
      Finish = Some "stop"
      Problem = None }

let private asked request = Endurance.ofRequests [ request ] |> List.map _.Check

[<Tests>]
let tests =
    testList
        "the endurance check"
        [ test "a sound story has no findings" { Expect.isEmpty (found sound) "nothing" }

          planted "an empty page" Broken "empty page" (fun page -> { page with Narration = " " })
          planted "a page of a few words" Look "short page" (fun page ->
              { page with
                  Narration = "They walk on." })
          planted "a page cut in a word" Broken "cut page" (fun page ->
              { page with
                  Narration = page.Narration.Substring(0, 150) })
          planted "JSON on the page" Broken "machine words" (fun page ->
              { page with
                  Narration = page.Narration + " {\"Beat\": \"x\"}." })
          planted "a sentence said twice" Broken "said twice on a page" (fun page ->
              { page with
                  Narration = $"{page.Narration} {page.Narration}" })
          planted "a sentence of an earlier page" Look "a sentence of an earlier page" (fun page ->
              { page with
                  Narration = $"{prose 1} {page.Narration}" })
          planted "an empty line in the journal" Look "no summary" (fun page -> { page with Summary = "" })
          planted "a missing plot step" Look "no plot step" (fun page -> { page with Plotted = None })
          planted "a purse below nothing" Broken "invariant" (fun page ->
              { page with
                  Events = [ GoldChanged(hero, -100000) ] })
          planted "gold that goes with no word of it" Look "gold gone" (fun page ->
              { page with
                  Input = "We look at the sea."
                  Events = [ GoldChanged(hero, -1) ] })
          planted "gold taken twice" Look "the same gold twice" (fun page ->
              { page with
                  Events = [ GoldChanged(hero, -1); GoldChanged(hero, -1) ] })
          planted "gold from nothing" Look "Goods from nothing" (fun page ->
              { page with
                  Input = "We look at the sea."
                  Events = [ GoldChanged(hero, 40) ] })
          planted "a party in no place" Broken "no place" (fun page ->
              { page with
                  Events = [ PartyMoved(LocationId "nowhere-at-all", (Evolve.ofPages sound).Party) ] })

          test "gold paid in the player's words is no finding" {
              let paid (page: Page) =
                  { page with
                      Input = "We pay the ferryman."
                      Events = [ GoldChanged(hero, -1) ] }

              Expect.isEmpty (found (at 3 paid)) "nothing"
          }

          test "a request is judged against play's context, not the one it ran in" {
              Expect.isEmpty (asked story) "sound"

              Expect.equal
                  (asked { story with Prompt = Some 11000 })
                  [ "little room for the reply" ]
                  "the reply may not fit"

              Expect.equal (asked { story with Prompt = Some 13000 }) [ "too long for play" ] "it does not fit"
              Expect.equal (asked { story with Finish = Some "length" }) [ "reply cut" ] "cut"

              Expect.isEmpty
                  (asked
                      { story with
                          Finish = Some "length"
                          Most = Some 1 })
                  "a question of one word"

              Expect.equal (asked { story with Status = 500 }) [ "request failed" ] "failed"

              Expect.equal
                  (asked
                      { story with
                          Status = 0
                          Problem = Some "the server hung up" })
                  [ "the server hung up" ]
                  "the run killed the server"
          } ]
