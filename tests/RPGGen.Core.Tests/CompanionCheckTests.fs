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
              let asked text = CompanionCheck.asked world world [] text
              Expect.equal (names (asked "Tam nods and picks up his nets.").Joining) [ "Old Tam" ] "named"
              Expect.isEmpty (asked "The tide turns.").Joining "not named"
              Expect.isEmpty (asked "Tam waves to Mira and Bram.").Parting "nobody of the story's own may leave"
          }

          test "a companion is asked about parting, never about joining" {
              let asked = CompanionCheck.asked joined joined [] "Tam shoulders his pack."
              Expect.isEmpty asked.Joining "in already"
              Expect.equal (names asked.Parting) [ "Old Tam" ] "may leave"
          }

          test "nobody is asked about on a page that starts a fight" {
              let asked = CompanionCheck.asked world world [ StartFight([ tam ], false, "") ] "Tam draws a knife."
              Expect.isEmpty asked.Joining "nobody"
          }

          test "someone the party has just left behind can still come along, and is brought after it" {
              let moved = elsewhere world
              let asked = CompanionCheck.asked world moved [] "Tam falls in beside them."
              Expect.equal (names asked.Joining) [ "Old Tam" ] "asked about"
              let after, _ = apply moved (CompanionCheck.joinOps moved "ranger" asked.Joining.Head)
              Expect.equal after.Characters[tam].Location moved.PartyLocation "with the party"
              Expect.contains after.Party tam "in it"
              Expect.isEmpty (Invariants.check moved after) "invariants"
          }

          test "someone who was elsewhere all along is not asked about" {
              let away = elsewhere world
              Expect.isEmpty (CompanionCheck.asked away away [] "They speak of Tam.").Joining "not here"
          }

          test "who parts as the party moves on stays behind; who turns on it is where it is" {
              let moved = elsewhere joined
              let person = moved.Characters[tam]
              let after attitude = apply moved (CompanionCheck.leaveOps joined moved attitude person) |> fst
              let friend, enemy = after Friendly, after Hostile
              Expect.equal friend.Characters[tam].Location joined.PartyLocation "stayed"
              Expect.equal enemy.Characters[tam].Location moved.PartyLocation "here"
              Expect.equal enemy.Characters[tam].Attitude Hostile "a foe"
              Expect.isEmpty (Invariants.check moved friend) "invariants"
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
          }

          test "every calling is an SRD class, and every SRD class is a calling" {
              let callings =
                  FSharpType.GetUnionCases typeof<CompanionCheck.Calling>
                  |> Array.map (fun case -> case.Name.ToLowerInvariant())
                  |> Set.ofArray

              Expect.equal callings (Srd.classes |> List.map _.Key |> Set.ofList) "the twelve"
              Expect.equal (CompanionCheck.classKey CompanionCheck.Ranger) "ranger" "by its key"
          } ]
