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
        [ test "someone who may join is asked about only when the page names them" {
              let asked text = CompanionCheck.asked world world [] [] text
              Expect.equal (names (asked "Tam nods and picks up his nets.").Joining) [ "Old Tam" ] "named"
              Expect.isEmpty (asked "The tide turns.").Joining "not named"
              Expect.isEmpty (asked "Tam waves to Mira and Bram.").Parting "nobody of the story's own may leave"
          }

          test "a companion is asked about parting, never about joining" {
              let asked = CompanionCheck.asked joined joined [] [] "Tam shoulders his pack."
              Expect.isEmpty asked.Joining "in already"
              Expect.equal (names asked.Parting) [ "Old Tam" ] "may leave"
          }

          test "nobody is asked about on a page that starts a fight" {
              let asked = CompanionCheck.asked world world [ StartFight([ tam ], false, "") ] [] "Tam draws a knife."
              Expect.isEmpty asked.Joining "nobody"
          }

          test "someone the party has just left behind can still come along, and is brought after it" {
              let moved = elsewhere world
              let asked = CompanionCheck.asked world moved [] [] "Tam falls in beside them."
              Expect.equal (names asked.Joining) [ "Old Tam" ] "asked about"
              let after, _ = apply moved (CompanionCheck.joinOps moved "ranger" asked.Joining.Head)
              Expect.equal after.Characters[tam].Location moved.PartyLocation "with the party"
              Expect.contains after.Party tam "in it"
              Expect.isEmpty (Invariants.check moved after) "invariants"
          }

          test "someone who was elsewhere all along is not asked about" {
              let away = elsewhere world
              Expect.isEmpty (CompanionCheck.asked away away [] [] "They speak of Tam.").Joining "not here"
          }

          test "a companion the answer moved or turned is asked about, named or not" {
              for held in [ MoveCharacter(tam, Place "here"); SetAttitude(tam, Hostile) ] do
                  let asked = CompanionCheck.asked joined joined [] [ held ] "The captain laughs."
                  Expect.equal (names asked.Parting) [ "Old Tam" ] $"{held}"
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
              Expect.isTrue (CompanionCheck.isYes CompanionCheck.yesNo [ yes; yes ]) "clear"
              Expect.isFalse (CompanionCheck.isYes CompanionCheck.yesNo [ yes; unsure ]) "a split"
              Expect.isFalse (CompanionCheck.isYes CompanionCheck.yesNo [ yes; None ]) "no odds"
              Expect.isFalse (CompanionCheck.isYes CompanionCheck.yesNo []) "not asked"

              // A claim takes its share from YES.
              let told = odds [ "YES", 0.6; "CLAIM", 0.4; "NO", 0.0 ]
              Expect.isFalse (CompanionCheck.isYes CompanionCheck.joinWords [ told; told ]) "others only say so"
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
