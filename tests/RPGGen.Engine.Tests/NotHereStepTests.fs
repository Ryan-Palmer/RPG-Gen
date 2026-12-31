/// Somebody who has left and whom the words name (#622), and a spell on somebody at another place (#624), docs/design/not-here.md. The
/// model's calls are stubbed.
module RPGGen.Engine.Tests.NotHereStepTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private mira = CharacterId "mira"
let private tam = CharacterId "tam"

let private opening = Setup.opening Samples.compass |> Result.defaultWith (failwithf "opening: %A")

let private setup, away, further =
    let world = Evolve.fold Evolve.empty opening

    let place name =
        { world.Locations[world.PartyLocation] with
            Id = LocationId name
            Name = name }

    opening @ [ LocationCreated(place "Home"); LocationCreated(place "Mill") ], LocationId "Home", LocationId "Mill"

let private start = Evolve.fold Evolve.empty setup
let private here = start.PartyLocation

let private page number events narration =
    { NotebookPromptTests.blank number with
        Events = events
        Summary = "They went on."
        Narration = narration }

let private tamOf =
    { start.Characters[mira] with
        Id = tam
        Name = "Tam"
        Kind = NonPlayer
        Concept = "a fisherman"
        Attitude = Friendly }

let private met = page 0 (setup @ [ CharacterCreated tamOf ]) "Tam mends a net."
let private joined = page 1 [ CompanionJoined tamOf ] "Tam comes along."

let private left =
    page 2 [ CompanionLeft(tam, Friendly, []); CharacterMoved(tam, away) ] "Tam goes home."

let private goneOn pages input = NotHere.named (Evolve.ofPages pages) input |> NotHere.gone pages |> List.map _.Name

let private does intent : PlannedAction =
    { Actor = mira
      Intent = intent
      Kind = NoRoll "talking" }

/// The page and what the Resolver and the storyteller were sent.
let private play pages input ops =
    ReplyTests.playOn
        input
        (new Cassette.Handler(Cassette.Replay "no-such-folder"))
        pages
        (does input)
        { ReplyTests.resolutionWith None with
            Ops = ops }
        { ReplyTests.resolutionWith None with
            Ops = ops }
        "They look about."

let private isTold (requests: string list) =
    requests |> List.exists _.Contains("NOT HERE: Tam is gone and at another place")

[<Tests>]
let tests =
    testList
        "somebody who is not here (#622, #624)"
        [ test "gone: who left the party or ran, until they are with it again" {
              let asks = "Mira asks Tam for the locket."
              let walks = page 3 [ PartyMoved(further, start.Party) ] "They walk on."

              let table =
                  [ "sent home", [ met; joined; left ], [ "Tam" ]
                    "and the party walked on", [ met; joined; left; walks ], [ "Tam" ]
                    "sent home from a place further on",
                    [ met
                      joined
                      page 2 [ PartyMoved(further, start.Party @ [ tam ]) ] "They walk on."
                      page 3 [ CompanionLeft(tam, Friendly, []); CharacterMoved(tam, away) ] "Tam goes home." ],
                    [ "Tam" ]
                    "ran from a fight",
                    [ met; page 1 [ CombatantLeft(tam, LeftHow.Fled); CharacterMoved(tam, away) ] "He runs." ],
                    [ "Tam" ]
                    "left and still here", [ met; joined; page 2 [ CompanionLeft(tam, Friendly, []) ] "Tam stays." ], []
                    "came back", [ met; joined; left; page 3 [ CharacterMoved(tam, here) ] "Tam is back." ], []
                    "came back and was then left behind",
                    [ met
                      joined
                      left
                      page 3 [ CharacterMoved(tam, here) ] "Tam is back."
                      page 4 [ PartyMoved(further, start.Party) ] "They walk on." ],
                    []
                    "the party walked away from him",
                    [ met; page 1 [ PartyMoved(away, start.Party) ] "They walk on." ],
                    []
                    "an answer moved him", [ met; page 1 [ CharacterMoved(tam, away) ] "Tam goes." ], [] ]

              for name, pages, expected in table do
                  Expect.equal (goneOn pages asks) expected name
          }

          test "only by name, in the words themselves, and while he lives" {
              let pages = [ met; joined; left ]

              for input in [ "Mira looks at the sea."; "Mira says: \"Tam has the locket.\"" ] do
                  Expect.equal (goneOn pages input) [] input

              let dead = page 3 [ LifeChanged(tam, Dead) ] "Word comes."
              Expect.equal (goneOn (pages @ [ dead ]) "Mira thinks of Tam.") [] "dead"
              let hidden = page 3 [ TagSet(EntityRef.Character tam, "hidden") ] "He hides."
              Expect.equal (goneOn (pages @ [ hidden ]) "Mira asks Tam.") [] "hidden"
          }

          test "what is asked of one who has gone, and of nobody else, gets no roll and says so" {
              let asked pages input intent kind =
                  let world = Evolve.ofPages pages
                  let view = Interpret.view world pages
                  let result = Interpret.answerChecks world view input [ { does intent with Kind = kind } ]
                  result |> List.map _.Kind

              let persuade = Check("he hides it", SkillCheck Persuasion, Easy, Normal, None)
              let refused = [ NoRoll "Tam is not here" ]
              let left = [ met; joined; left ]
              let asks = "Mira asks Tam for the locket."

              for name, pages, input, intent, kind, expected in
                  [ "asked", left, asks, "Mira persuades Tam", persuade, refused
                    "told",
                    left,
                    "Mira asks Tam to watch the door.",
                    "Mira has Tam watch the door",
                    NoRoll "talking",
                    refused
                    "still here", [ met; joined ], asks, "Mira persuades Tam", persuade, [ persuade ]
                    "of somebody else",
                    left,
                    "Mira asks Bram where Tam went.",
                    "Mira asks where Tam went",
                    persuade,
                    [ persuade ]
                    "of a man with no name",
                    left,
                    "Mira asks the miller where Tam went.",
                    "Mira asks the miller where Tam went",
                    persuade,
                    [ persuade ]
                    "gone after",
                    left,
                    "Mira runs after Tam.",
                    "Mira runs after Tam",
                    NoRoll "running",
                    [ NoRoll "running" ]
                    "another act on the page", left, asks, "Mira looks about", NoRoll "looking", [ NoRoll "looking" ] ] do
                  Expect.equal (asked pages input intent kind) expected name
          }

          testTask "whole pages: both writers are told before they write" {
              let asks = "Mira asks Tam for the locket."
              let! _, _, resolving, narrating = play [ met; joined; left ] asks []
              Expect.isTrue (isTold resolving) "the answer"
              Expect.isTrue (isTold narrating) "the page"

              for name, pages, input in
                  [ "not named", [ met; joined; left ], "Mira looks at the sea."
                    "still along", [ met; joined ], asks ] do
                  let! _, _, resolving, narrating = play pages input []
                  Expect.isFalse (isTold resolving || isTold narrating) name
          }

          testTask "called back, he is on the page" {
              let! _, _, resolving, narrating =
                  play [ met; joined; left ] "Mira calls Tam back." [ MoveCharacter(tam, Place "here") ]

              Expect.isTrue (isTold resolving) "the answer is told how they may meet"
              Expect.isFalse (isTold narrating) "the page is not told that he is away"
          } ]
