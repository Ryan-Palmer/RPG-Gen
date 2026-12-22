/// Joining and parting read from the page (#224): whom the questions are asked about, their verdicts and their ops.
module RPGGen.Core.Tests.CompanionCheckTests

open FSharp.Reflection
open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private world = PropertyTests.world
let private tam = CharacterId "old-tam"
let private odds (pairs: (string * float) list) = Some(Map pairs)
let private joined, _ = apply world [ JoinParty(tam, "ranger") ]

let private names (people: Character list) = people |> List.map _.Name

/// The party in another place than Old Tam, who stayed where they met.
let private elsewhere (current: World) =
    let place = current.Locations |> Map.keys |> Seq.find (fun place -> place <> current.PartyLocation)

    Evolve.fold current [ PartyMoved(place, current.Party) ]

[<Tests>]
let tests =
    testList
        "companion check (#224)"
        [ test "a companion the page names is asked about; nobody else is" {
              let asked current text = CompanionCheck.asked current [] [] text
              Expect.equal (names (asked joined "Tam shoulders his pack.")) [ "Old Tam" ] "named"
              Expect.isEmpty (asked joined "The tide turns.") "not named"
              Expect.isEmpty (asked joined "Mira waves to Bram.") "nobody of the story's own may leave"
              Expect.isEmpty (asked world "Tam nods and picks up his nets.") "nor is someone outside the party"
          }

          test "nobody is asked about on a page that starts a fight" {
              Expect.isEmpty
                  (CompanionCheck.asked joined [ StartFight([ tam ], false, "") ] [] "Tam draws a knife.")
                  "nobody"
          }

          test "a companion the answer moved or turned is asked about, named or not" {
              for held in [ MoveCharacter(tam, Place "here"); SetAttitude(tam, Hostile) ] do
                  let asked = CompanionCheck.asked joined [] [ held ] "The captain laughs."
                  Expect.equal (names asked) [ "Old Tam" ] $"{held}"
          }

          test "who parts is left where the page ends, or goes where the answer sent them" {
              let moved = elsewhere joined
              let person = moved.Characters[tam]
              let back = MoveCharacter(tam, Place(Id.location joined.PartyLocation))

              let after held attitude = apply moved (CompanionCheck.leaveOps held attitude person) |> fst

              for attitude in [ Friendly; Hostile ] do
                  Expect.equal (after [] attitude).Characters[tam].Location moved.PartyLocation "where the page ends"
                  let sent = after [ SetAttitude(tam, Hostile); back ] attitude
                  Expect.equal sent.Characters[tam].Location joined.PartyLocation "where the answer sent him"
                  Expect.equal sent.PartyLocation moved.PartyLocation "alone"
                  Expect.equal sent.Characters[tam].Attitude attitude "on the terms the question gave"
                  Expect.isEmpty (Invariants.check moved sent) "invariants"
          }

          test "an op that moves or turns a companion is held back, and never moves the party" {
              let toward = (elsewhere joined).PartyLocation
              let move who = MoveCharacter(who, Place(Id.location toward))
              let turn = SetAttitude(tam, Hostile)
              let kept, dropped, held = Mechanics.shapeMoves joined [ move tam; turn; AddLore "a tale" ]
              Expect.equal kept [ AddLore "a tale" ] "the rest stands"
              Expect.equal held [ move tam; turn ] "both held"
              Expect.isEmpty dropped "and neither counted as a shape fix"

              let kept, _, _ = Mechanics.shapeMoves joined [ move tam; move (CharacterId "mira") ]
              Expect.equal kept [ MoveParty toward ] "a move of the story's own is still the party's"

              let kept, _, held = Mechanics.shapeMoves world [ move tam; turn ]
              Expect.equal (kept, held) ([ move tam; turn ], []) "not a companion: as before"
          }

          test "the party beside someone is named with each member's class" {
              let beside = CompanionCheck.partyBeside joined tam
              Expect.equal beside.Length (joined.Party.Length - 1) "everyone but them"
              Expect.contains beside "Mira the rogue" "name and class"

              Expect.contains
                  (CompanionCheck.partyBeside joined (CharacterId "mira"))
                  $"Old Tam the {joined.Characters[tam].Class.Value}"
                  "a companion too"
          }

          test "only a YES clear in both orders counts" {
              let yes, unsure = odds [ "YES", 0.9; "NO", 0.05 ], odds [ "YES", 0.6; "NO", 0.4 ]
              Expect.isTrue (CompanionCheck.isYes [ yes; yes ]) "clear"
              Expect.isFalse (CompanionCheck.isYes [ yes; unsure ]) "a split"
              Expect.isFalse (CompanionCheck.isYes [ yes; None ]) "no odds"
              Expect.isFalse (CompanionCheck.isYes []) "not asked"

          }

          test "the terms of a parting, Indifferent when they are unclear" {
              let enemy = odds [ "ENEMY", 0.9; "FRIEND", 0.05 ]
              let friend = odds [ "FRIEND", 0.9; "ENEMY", 0.05 ]
              Expect.equal (CompanionCheck.partingAttitude [ enemy; enemy ]) Hostile "enemy"
              Expect.equal (CompanionCheck.partingAttitude [ friend; friend ]) Friendly "friend"
              Expect.equal (CompanionCheck.partingAttitude [ friend; enemy ]) Indifferent "a split"
              Expect.equal (CompanionCheck.partingAttitude [ None; friend ]) Indifferent "no odds"
              Expect.isNone (CompanionCheck.partingTerms [ friend; enemy ]) "and an eval can tell unclear from STRANGER"
          }

          test "every calling is an SRD class, and every SRD class is a calling" {
              let callings =
                  FSharpType.GetUnionCases typeof<CompanionCheck.Calling>
                  |> Array.map (fun case -> case.Name.ToLowerInvariant())
                  |> Set.ofArray

              Expect.equal callings (Srd.classes |> List.map _.Key |> Set.ofList) "the twelve"
              Expect.equal (CompanionCheck.classKey CompanionCheck.Ranger) "ranger" "by its key"
          } ]
