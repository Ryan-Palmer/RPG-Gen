/// A thing of the story's plan that lies here unseen (evening 5, docs/design/there-to-find.md): an act that is won may come upon it, which a closed
/// question says; a lost look tells of no such thing. The calls are stubbed.
module RPGGen.Engine.Tests.ThereToFindTests

open System.Net.Http
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private miraId = CharacterId "mira"
let private bramId = CharacterId "bram"
let private setup = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")
let private opened = Evolve.fold Evolve.empty setup

let private stone: Item =
    { Id = ItemId "the-resonance-stone"
      Name = "The Resonance Stone"
      Kind = Gear
      Description = "A stone that hums."
      Holder = InLocation opened.PartyLocation
      Quantity = 1
      Tags = Set.empty }

let private arc: Arc =
    { Throughline = ""
      Ending = "Can the bell be cast?"
      Opening =
        { Place = CastKey "k1"
          Situation = ""
          Present = [] }
      Acts =
        [ { Number = 1
            Question = ""
            Front =
              { Name = ""
                Owner = None
                Wants = ""
                Steps = [] }
            Began = Some 0
            Ended = None
            Detailed = true
            Before = None
            Land = None } ]
      Beats = []
      Cast =
        [ { Key = CastKey "k2"
            Kind = CastThing
            Name = stone.Name
            Role = "what the bell is cast from"
            Wants = None
            Bound = None
            Safe = false
            Hub = None
            Pronouns = None } ]
      Closed = None
      Truth = None }

let private page number events narration : Page =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "The rain falls."
        Narration = narration }

/// The arc made the thing, and no page has named it.
let private pages =
    [ { page 0 setup "The rain falls on the shingle." with
          Arced = Some [ ArcDrafted arc; ItemCreated stone; CastBound(CastKey "k2", Item stone.Id, 0) ] } ]

let private world = Evolve.ofPages pages

let private rolled who check success =
    Checked(
        who,
        check,
        10,
        { Faces = [ 10 ]
          Kept = 10
          Modifier = 0
          Total = 10
          Advantage = Normal },
        success
    )

let private digs who kind : PlannedAction =
    { Actor = who
      Intent = "dig in the shingle"
      Kind = kind }

/// An act with the roll it made.
let private act who check success =
    digs who (Check("it is buried", check, Medium, Normal, None)), [ rolled who check success ]

/// A page on which Mira searches. The dice are fixed by the story and the page, so the page decides what comes of it. `act`: what kind of act the question
/// calls it. `solid`: whether the thing is one that a search can turn up.
let private play (act, solid) input isWon beat narration =
    task {
        let search =
            digs miraId (Check("it is buried", SkillCheck Investigation, (if isWon then Easy else Hard), Normal, None))

        let answer: Resolution =
            { ReplyTests.resolutionWith None with
                Beat = beat
                Summary = "Mira digs." }

        let quiet = [ for number in 1 .. (if isWon then 1 else 0) -> page number [] "The rain falls." ]

        let odds =
            new ReplyTests.Spoken([ "What does Mira do?", act; "Could somebody who searches there", solid ])

        let! (page: Page), streamed, resolving, narrating =
            ReplyTests.playOn input odds (pages @ quiet) search answer answer narration

        let results =
            page.Rolls
            |> List.choose (function
                | Checked(_, _, _, _, success) -> Some success
                | _ -> None)

        Expect.equal results [ isWon ] "the roll"
        Expect.equal streamed page.Narration "what streamed is the page"
        return page, List.head resolving, List.head narrating, (odds.Asked: string list)
    }

let private told = "The party finds what lies there: the Resonance Stone."
let private buried = "We dig in the shingle for buried treasure."

[<Tests>]
let tests =
    testList
        "there to find (evening 5)"
        [ test "asked of the acts that were won, each by its own roll" {
              let acts played = ThereToFind.asked pages world played |> Option.map (snd >> List.map _.Actor)
              let search = SkillCheck Investigation
              Expect.equal (acts [ act miraId search true ]) (Some [ miraId ]) "a search"
              Expect.isNone (acts [ act miraId search false ]) "lost"

              Expect.equal
                  (acts [ act miraId search false; act bramId (SkillCheck Athletics) true ])
                  (Some [ bramId ])
                  "Bram's lever was won, Mira's search was not"

              Expect.isNone (acts [ act miraId (SkillCheck Persuasion) true ]) "talk"
              Expect.isNone (acts [ act (CharacterId "silas") search true ]) "nobody of the party"
          }

          test "only an unseen thing of the plan, lying here, and only one" {
              let isAsked pages world =
                  (ThereToFind.asked pages world [ act miraId (SkillCheck Investigation) true ]).IsSome

              Expect.isTrue (isAsked pages world) "it lies here"

              let seen = pages @ [ page 1 [] "The Resonance Stone lay in the kelp." ]
              Expect.isFalse (isAsked seen (Evolve.ofPages seen)) "a page has shown it"

              let held = Evolve.fold world [ ItemTransferred(stone.Id, HeldBy miraId) ]
              Expect.isFalse (isAsked pages held) "Mira has it"

              let plain =
                  [ { pages.Head with
                        Arced = None
                        Events = setup @ [ ItemCreated stone ] } ]

              Expect.isFalse (isAsked plain (Evolve.ofPages plain)) "no thing of the plan"
          }

          test "code's words are left out where a sentence tells of it, and not where one denies it" {
              let isTold = ThereToFind.isTold stone
              Expect.isTrue (isTold "Grit flies. Mira lifts the Resonance Stone out.") "told"
              Expect.isFalse (isTold "They find no trace of the Resonance Stone.") "denied"
              Expect.isFalse (isTold "Mira lifts a stone.") "some stone"
          }

          test "nothing is added once the answer has moved the thing or the party" {
              let isStill events = ThereToFind.isStillThere world (Evolve.fold world events) stone
              Expect.isTrue (isStill []) "as it was"
              Expect.isFalse (isStill [ ItemTransferred(stone.Id, HeldBy miraId) ]) "Mira took it"

              Expect.isFalse
                  (ThereToFind.isStillThere
                      world
                      { world with
                          PartyLocation = LocationId "crypt" }
                      stone)
                  "they went on"
          }

          testTask "a whole page: the search is won, and beat, summary, page and both writers have the find" {
              let! (page: Page), resolving, narrating, _ =
                  play ("A", "YES") buried true "They find only grit." "They dig."

              Expect.stringContains page.Beat told "the beat"
              Expect.stringContains page.Summary told "the summary, which the recap is made from"
              Expect.stringContains page.Narration told "the page itself, below the storyteller's words"
              Expect.stringContains resolving told "the Resolver"
              Expect.stringContains narrating told "the storyteller"

              let after = pages @ [ { page with Number = 1 } ]

              Expect.isNone
                  (ThereToFind.asked after (Evolve.ofPages after) [ act miraId (SkillCheck Investigation) true ])
                  "found once"

              let lifts = "Mira lifts the Resonance Stone out of the grit."
              let! (page: Page), _, _, _ = play ("A", "YES") buried true lifts lifts
              Expect.isFalse (page.Beat.Contains told) "the answer told it"
              Expect.isFalse (page.Narration.Contains told) "the storyteller told it"
          }

          testTask "a whole page: the search is won, and the question says that it is for something else" {
              let! (page: Page), resolving, narrating, asked =
                  play ("C", "YES") "Mira searches the prisoner." true "He has a knife." "She searches."

              Expect.hasLength asked 1 "the first order is short, and settles it"
              Expect.equal page.Beat "He has a knife." "as written"

              for request in [ resolving; narrating ] do
                  Expect.isFalse ((request: string).Contains "FINDS THIS") "nobody is told of a find"
          }

          testTask "a whole page: a guild is no thing that a search turns up" {
              let! (page: Page), _, narrating, asked = play ("A", "NO") buried true "They find only grit." "They dig."
              Expect.hasLength asked 3 "the act in both orders, then the thing"
              Expect.equal page.Beat "They find only grit." "as written"
              Expect.isFalse ((narrating: string).Contains "FINDS THIS") "no find"
          }

          testTask "a whole page: the search is lost, and nobody is told of a find" {
              let! (page: Page), resolving, narrating, asked =
                  play ("A", "YES") buried false "They find only grit." "They dig."

              Expect.isEmpty asked "no question"
              Expect.equal page.Beat "They find only grit." "as written"

              for request in [ resolving; narrating ] do
                  Expect.stringContains request "no hint that there is something to find" "Ryan's rule stays"

              Expect.isFalse (narrating.Contains "Resonance") "the storyteller never hears its name"
          } ]
