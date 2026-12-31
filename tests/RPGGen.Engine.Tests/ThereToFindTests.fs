/// A thing of the story's plan that lies here unseen (evening 5, docs/design/there-to-find.md): a won search finds it, a lost one does not, and the
/// page is told not to say that nothing is there. The calls are stubbed.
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

let private won = rolled miraId (SkillCheck Investigation) true
let private lost = rolled miraId (SkillCheck Investigation) false
let private lever = rolled bramId (SkillCheck Athletics) true

/// A page on which Mira searches. The dice are fixed by the story and the page, so the page decides what comes of it.
let private play input isWon beat narration =
    task {
        let search: PlannedAction =
            { Actor = miraId
              Intent = "search the shingle"
              Kind = Check("it is buried", SkillCheck Investigation, (if isWon then Easy else Hard), Normal, None) }

        let answer: Resolution =
            { ReplyTests.resolutionWith None with
                Beat = beat
                Summary = "Mira digs." }

        let quiet = [ for number in 1 .. (if isWon then 1 else 0) -> page number [] "The rain falls." ]
        let odds = new Cassette.Handler(Cassette.Replay "no-such-folder")

        let! (page: Page), _, resolving, narrating =
            ReplyTests.playOn input odds (pages @ quiet) search answer answer narration

        let results =
            page.Rolls
            |> List.choose (function
                | Checked(_, _, _, _, success) -> Some success
                | _ -> None)

        Expect.equal results [ isWon ] "the roll"
        return page, List.head resolving, List.head narrating
    }

[<Tests>]
let tests =
    testList
        "there to find (evening 5)"
        [ test "a won search of the place, or a dig, finds the thing that lies there unseen" {
              let found rolls input = ThereToFind.found pages world rolls input |> Option.map _.Name
              let theStone = Some stone.Name

              for input in
                  [ "We dig in the shingle for buried treasure."
                    "Mira searches the shingle."
                    "Mira searches the wreck for anything left behind."
                    "Mira reaches under the kelp to see if anything is hidden there." ] do
                  Expect.equal (found [ won ] input) theStone input
                  Expect.isNone (found [ lost ] input) $"lost: {input}"

              Expect.equal
                  (found
                      [ lost; lever ]
                      "Dorrin uses his spear as a lever on the wreck, and we dig all afternoon, stone by stone.")
                  theStone
                  "strength won, and it is dug for"

              Expect.isNone (found [ lost; lever ] "We search the shingle.") "strength finds nothing that is looked for"

              let look = rolled bramId (SkillCheck Perception) true
              Expect.isNone (found [ lost; look ] "We dig in the shingle.") "Bram looked at something else"

              for input in
                  [ "Mira examines the scarf."
                    "Mira searches for a handhold."
                    "We search his pockets."
                    "We search their boat."
                    "Mira digs in her pack."
                    "We go down to the cave and search it."
                    "We do not dig here."
                    "\"Did you dig here?\" Mira asks." ] do
                  Expect.isNone (found [ won ] input) input
          }

          test "only an unseen thing of the plan, lying here, and only one" {
              let dig = "We dig in the shingle."
              let found pages world = (ThereToFind.found pages world [ won ] dig).IsSome
              Expect.isTrue (found pages world) "it lies here"

              let seen = pages @ [ page 1 [] "The Resonance Stone lay in the kelp." ]
              Expect.isFalse (found seen (Evolve.ofPages seen)) "a page has shown it"

              let held = Evolve.fold world [ ItemTransferred(stone.Id, HeldBy miraId) ]
              Expect.isFalse (found pages held) "Mira has it"

              let plain =
                  [ { pages.Head with
                        Arced = None
                        Events = setup @ [ ItemCreated stone ] } ]

              Expect.isFalse (found plain (Evolve.ofPages plain)) "no thing of the plan"
          }

          testTask "a whole page: the search is won, and beat, summary and both writers have the find" {
              let! (page: Page), resolving, narrating =
                  play "We dig in the shingle for buried treasure." true "They find only grit." "They dig."

              let told = "The party finds what lies there: the Resonance Stone."
              Expect.stringContains page.Beat told "the beat"
              Expect.stringContains page.Summary told "the summary, which the recap is made from"
              Expect.stringContains resolving told "the Resolver"
              Expect.stringContains narrating told "the storyteller"

              let! (page: Page), _, _ =
                  play "We dig in the shingle." true "Mira lifts the Resonance Stone out of the grit." "They dig."

              Expect.isFalse (page.Beat.Contains told) "the answer told it"
          }

          testTask "a whole page: the search is lost, and nobody is told of the thing, nor that nothing is there" {
              let! (page: Page), resolving, narrating =
                  play "We dig in the shingle for buried treasure." false "They find only grit." "They dig."

              Expect.equal page.Beat "They find only grit." "as written"

              for request in [ resolving; narrating ] do
                  Expect.stringContains request "never that there is nothing to find" "told"
                  Expect.stringContains request "no hint that there is something to find" "Ryan's rule stays"

              Expect.isFalse (narrating.Contains "Resonance") "the storyteller never hears its name"
          } ]
