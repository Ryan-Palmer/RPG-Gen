/// The music's mood (#47): the words that name one, and how it follows a story's pages.
module RPGGen.Core.Tests.MusicMoodsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.MusicMoods

let private page number mood events : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = mood |> Option.map (fun mood -> { Shot = ""; Mood = mood })
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Cast = None
      Setting = None
      Plotted = None
      Arced = None
      Interpreted = None }

let private moods pages = pages |> List.mapi (fun number (mood, events) -> page number mood events) |> ofPages

let private moved = PartyMoved(LocationId "ledge", [])

let private fight: Combat =
    { Round = 1
      Order = []
      Timers = []
      StartedOnPage = 1
      Fled = None
      Edges = None }

[<Tests>]
let tests =
    testList
        "Music moods (#47)"
        [ test "words: the first that names a mood; tense only when no other does" {
              Expect.equal (ofWords "Tense, damp, and claustrophobic.") (Some Tension) "tense alone"
              Expect.equal (ofWords "Tense, damp, and mysterious.") (Some Mystery) "tense gives way"
              Expect.equal (ofWords "Melancholy and desperate") (Some Sorrow) "the first"
              Expect.equal (ofWords "Panic-stricken") (Some Peril) "a word's start"
              Expect.equal (ofWords "damp, vertical") None "no mood"
          }

          test "the opening with no mood is calm, and a page that names none keeps the last" {
              Expect.equal
                  (moods [ None, []; Some "eerie", [ moved ]; Some "damp", []; None, [ moved ] ])
                  [ Calm; Mystery; Mystery; Mystery ]
                  "moods"
          }

          test "words change the music on a move, or when two pages running agree" {
              Expect.equal
                  (moods [ Some "cozy", []; Some "eerie", []; Some "grim", []; Some "grim", []; Some "cozy", [ moved ] ])
                  [ Calm; Calm; Calm; Sorrow; Calm ]
                  "moods"
          }

          test "a fight, its win and a long rest decide at once; words may follow them at once" {
              Expect.equal
                  (moods
                      [ Some "cozy", []
                        Some "eerie", [ FightBegan fight ]
                        Some "grim", [ RoundBegan 2 ]
                        Some "grim", [ FightEnded FightEnd.Won ]
                        Some "grim", []
                        Some "grim", [ LongRestEnded(GameTime 600) ] ])
                  [ Calm; Battle; Battle; Triumph; Sorrow; Calm ]
                  "moods"
          }

          test "a journey's page names no mood: the next page's words are heard at once, and foes ahead are tension" {
              let stopped: Event =
                  RoadStopped
                      { Kind = RoadKind.Threat
                        Place = LocationId "spot"
                        From = LocationId "ledge"
                        Next = LocationId "town"
                        Goal = LocationId "town"
                        Row = None
                        At = GameTime 0 }

              Expect.equal
                  (moods
                      [ Some "eerie", [ moved ]
                        Some "", [ moved ]
                        Some "cozy", []
                        Some "", [ LongRestEnded(GameTime 600); stopped ] ])
                  [ Mystery; Mystery; Calm; Tension ]
                  "moods"
          }

          test "the next book opens in the mood of its own words, not of the last book's roads and rests (#479)" {
              let carried: Event list =
                  [ SecretsCarried []
                    RoadStopped
                        { Kind = RoadKind.Threat
                          Place = LocationId "spot"
                          From = LocationId "ledge"
                          Next = LocationId "town"
                          Goal = LocationId "town"
                          Row = None
                          At = GameTime 0 }
                    LongRestEnded(GameTime 600) ]

              Expect.equal (moods [ Some "eerie", carried ]) [ Mystery ] "eerie"
          }

          test "a death in a fight is mourned once the fight is over" {
              let died = LifeChanged(CharacterId "bram", Dead)

              Expect.equal
                  (moods
                      [ None, Fixture.openingEvents
                        None, [ FightBegan fight; died ]
                        None, [ RoundBegan 2 ]
                        None, [ FightEnded FightEnd.Won ]
                        None, [ FightBegan fight ]
                        None, [ FightEnded FightEnd.Won ] ])
                  [ Calm; Battle; Battle; Sorrow; Battle; Triumph ]
                  "moods"
          } ]
